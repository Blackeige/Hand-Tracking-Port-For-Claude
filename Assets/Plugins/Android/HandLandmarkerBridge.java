package com.handphysics.bridge;

import android.app.Activity;
import android.content.Context;
import android.graphics.Bitmap;
import android.graphics.ImageFormat;
import android.hardware.camera2.CameraAccessException;
import android.hardware.camera2.CameraCaptureSession;
import android.hardware.camera2.CameraCharacteristics;
import android.hardware.camera2.CameraDevice;
import android.hardware.camera2.CameraManager;
import android.hardware.camera2.CaptureRequest;
import android.hardware.camera2.params.StreamConfigurationMap;
import android.media.Image;
import android.media.ImageReader;
import android.os.Handler;
import android.os.HandlerThread;
import android.os.SystemClock;
import android.util.Log;
import android.util.Size;
import android.view.Surface;
import android.view.WindowManager;

import com.google.mediapipe.framework.image.BitmapImageBuilder;
import com.google.mediapipe.framework.image.MPImage;
import com.google.mediapipe.tasks.components.containers.Category;
import com.google.mediapipe.tasks.components.containers.Landmark;
import com.google.mediapipe.tasks.components.containers.NormalizedLandmark;
import com.google.mediapipe.tasks.core.BaseOptions;
import com.google.mediapipe.tasks.core.Delegate;
import com.google.mediapipe.tasks.vision.core.RunningMode;
import com.google.mediapipe.tasks.vision.handlandmarker.HandLandmarker;
import com.google.mediapipe.tasks.vision.handlandmarker.HandLandmarkerResult;

import java.util.Collections;
import java.util.List;

/**
 * Camera2 capture + MediaPipe HandLandmarker (LIVE_STREAM) in one object, so camera frames never
 * pass through Unity (no extra GPU->CPU copy). Unity polls poll() through JNI.
 *
 * Result layout (float[]): [0]=sequence, [1]=latencyMs, [2]=handCount,
 * then per hand 129 floats: [0]=label (0 Left, 1 Right, as reported by MediaPipe for the image it received),
 * [1]=score, [2..64]=21 normalised image landmarks (x,y,z), [65..127]=21 world landmarks (x,y,z, metres),
 * [128]=reserved.
 */
public final class HandLandmarkerBridge {
    private static final String TAG = "HandBridge";
    private static final String MODEL_ASSET = "MediaPipe/hand_landmarker.task";
    private static final int PER_HAND = 129;

    private final Activity activity;
    private final boolean front;
    private final int reqW, reqH, maxInputW, minIntervalMs;
    private final int numHands;
    private final boolean gpu;
    private final float minConf;

    private HandlerThread thread;
    private Handler handler;
    private CameraDevice camera;
    private CameraCaptureSession session;
    private ImageReader reader;
    private HandLandmarker landmarker;
    private int sensorOrientation;
    private float hfovDeg = 65f;
    private volatile String error = "";
    private volatile boolean running;

    private long lastFrameMs;
    private int[] argb;
    private Bitmap bitmap;
    private final Object lock = new Object();
    private float[] latest = new float[3];
    private int seq, lastPolledSeq = -1;
    private volatile long lastCaptureMs;

    public HandLandmarkerBridge(Activity activity, boolean frontFacing, int width, int height, int maxHands,
                                boolean useGpu, int analysisHz, float minConfidence, int maxInputWidth) {
        this.activity = activity; this.front = frontFacing; this.reqW = width; this.reqH = height;
        this.numHands = Math.max(1, Math.min(2, maxHands)); this.gpu = useGpu;
        this.minIntervalMs = analysisHz <= 0 ? 0 : 1000 / analysisHz;
        this.minConf = minConfidence; this.maxInputW = maxInputWidth <= 0 ? 4096 : maxInputWidth;
    }

    public String getError() { return error; }
    public float getHFovDeg() { return hfovDeg; }

    public boolean start() {
        try {
            thread = new HandlerThread("HandBridge"); thread.start(); handler = new Handler(thread.getLooper());
            createLandmarker();
            openCamera();
            running = true;
            return true;
        } catch (Throwable t) {
            error = t.toString(); Log.e(TAG, "start failed", t); stop(); return false;
        }
    }

    public void stop() {
        running = false;
        try { if (session != null) session.close(); } catch (Throwable ignored) {}
        try { if (camera != null) camera.close(); } catch (Throwable ignored) {}
        try { if (reader != null) reader.close(); } catch (Throwable ignored) {}
        try { if (landmarker != null) landmarker.close(); } catch (Throwable ignored) {}
        session = null; camera = null; reader = null; landmarker = null;
        if (thread != null) { thread.quitSafely(); thread = null; }
    }

    /** Returns the newest result once, or null if nothing new since the last call. */
    public float[] poll() {
        synchronized (lock) {
            if (seq == lastPolledSeq) return null;
            lastPolledSeq = seq;
            return latest;
        }
    }

    // ------------------------------------------------------------------ MediaPipe
    private void createLandmarker() {
        BaseOptions base = BaseOptions.builder().setModelAssetPath(MODEL_ASSET)
                .setDelegate(gpu ? Delegate.GPU : Delegate.CPU).build();
        HandLandmarker.HandLandmarkerOptions opts = HandLandmarker.HandLandmarkerOptions.builder()
                .setBaseOptions(base).setRunningMode(RunningMode.LIVE_STREAM).setNumHands(numHands)
                .setMinHandDetectionConfidence(minConf).setMinHandPresenceConfidence(minConf).setMinTrackingConfidence(minConf)
                .setResultListener(this::onResult)
                .setErrorListener(e -> { error = e.toString(); Log.e(TAG, "mediapipe error", e); })
                .build();
        landmarker = HandLandmarker.createFromOptions(activity, opts);
    }

    private void onResult(HandLandmarkerResult res, MPImage img) {
        List<List<NormalizedLandmark>> lms = res.landmarks();
        List<List<Landmark>> wl = res.worldLandmarks();
        List<List<Category>> hd = res.handedness();
        int n = Math.min(Math.min(lms.size(), wl.size()), Math.min(hd.size(), 2));
        float[] out = new float[3 + n * PER_HAND];
        out[1] = SystemClock.uptimeMillis() - lastCaptureMs;
        out[2] = n;
        for (int h = 0; h < n; h++) {
            int o = 3 + h * PER_HAND;
            Category c = hd.get(h).get(0);
            out[o] = "Right".equalsIgnoreCase(c.categoryName()) ? 1f : 0f;
            out[o + 1] = c.score();
            List<NormalizedLandmark> a = lms.get(h); List<Landmark> w = wl.get(h);
            for (int i = 0; i < 21; i++) {
                out[o + 2 + i * 3] = a.get(i).x(); out[o + 3 + i * 3] = a.get(i).y(); out[o + 4 + i * 3] = a.get(i).z();
                out[o + 65 + i * 3] = w.get(i).x(); out[o + 66 + i * 3] = w.get(i).y(); out[o + 67 + i * 3] = w.get(i).z();
            }
        }
        synchronized (lock) { out[0] = ++seq; latest = out; }
    }

    // ------------------------------------------------------------------ Camera2
    private void openCamera() throws CameraAccessException, SecurityException {
        CameraManager mgr = (CameraManager) activity.getSystemService(Context.CAMERA_SERVICE);
        String id = null; CameraCharacteristics cc = null;
        for (String cid : mgr.getCameraIdList()) {
            CameraCharacteristics c = mgr.getCameraCharacteristics(cid);
            Integer facing = c.get(CameraCharacteristics.LENS_FACING);
            if (facing != null && facing == (front ? CameraCharacteristics.LENS_FACING_FRONT : CameraCharacteristics.LENS_FACING_BACK)) { id = cid; cc = c; break; }
        }
        if (id == null) throw new CameraAccessException(CameraAccessException.CAMERA_DISCONNECTED, "no camera with requested facing");
        Integer so = cc.get(CameraCharacteristics.SENSOR_ORIENTATION); sensorOrientation = so == null ? 0 : so;

        StreamConfigurationMap map = cc.get(CameraCharacteristics.SCALER_STREAM_CONFIGURATION_MAP);
        Size best = null;
        for (Size s : map.getOutputSizes(ImageFormat.YUV_420_888)) {
            if (best == null || Math.abs(s.getWidth() * s.getHeight() - reqW * reqH) < Math.abs(best.getWidth() * best.getHeight() - reqW * reqH)) best = s;
        }
        computeFov(cc, best);
        reader = ImageReader.newInstance(best.getWidth(), best.getHeight(), ImageFormat.YUV_420_888, 2);
        reader.setOnImageAvailableListener(this::onImage, handler);

        mgr.openCamera(id, new CameraDevice.StateCallback() {
            @Override public void onOpened(CameraDevice d) { camera = d; startSession(); }
            @Override public void onDisconnected(CameraDevice d) { d.close(); error = "camera disconnected"; }
            @Override public void onError(CameraDevice d, int e) { d.close(); error = "camera error " + e; }
        }, handler);
    }

    private void computeFov(CameraCharacteristics cc, Size s) {
        try {
            float[] fl = cc.get(CameraCharacteristics.LENS_INFO_AVAILABLE_FOCAL_LENGTHS);
            android.util.SizeF ps = cc.get(CameraCharacteristics.SENSOR_INFO_PHYSICAL_SIZE);
            if (fl != null && fl.length > 0 && ps != null) {
                boolean swap = rotation() % 180 != 0;
                float sensorW = swap ? ps.getHeight() : ps.getWidth();
                hfovDeg = (float) Math.toDegrees(2.0 * Math.atan(sensorW / (2.0 * fl[0])));
            }
        } catch (Throwable ignored) {}
    }

    private void startSession() {
        try {
            camera.createCaptureSession(Collections.singletonList(reader.getSurface()), new CameraCaptureSession.StateCallback() {
                @Override public void onConfigured(CameraCaptureSession s) {
                    session = s;
                    try {
                        CaptureRequest.Builder b = camera.createCaptureRequest(CameraDevice.TEMPLATE_PREVIEW);
                        b.addTarget(reader.getSurface());
                        b.set(CaptureRequest.CONTROL_AF_MODE, CaptureRequest.CONTROL_AF_MODE_CONTINUOUS_VIDEO);
                        s.setRepeatingRequest(b.build(), null, handler);
                    } catch (Throwable t) { error = t.toString(); }
                }
                @Override public void onConfigureFailed(CameraCaptureSession s) { error = "camera session configure failed"; }
            }, handler);
        } catch (Throwable t) { error = t.toString(); }
    }

    /** Clockwise rotation to apply to the sensor image so it is upright in the current display orientation. */
    private int rotation() {
        int rot = ((WindowManager) activity.getSystemService(Context.WINDOW_SERVICE)).getDefaultDisplay().getRotation();
        int deg = rot == Surface.ROTATION_90 ? 90 : rot == Surface.ROTATION_180 ? 180 : rot == Surface.ROTATION_270 ? 270 : 0;
        return front ? (sensorOrientation + deg) % 360 : (sensorOrientation - deg + 360) % 360;
    }

    private void onImage(ImageReader r) {
        Image img = null;
        try {
            img = r.acquireLatestImage();
            if (img == null || !running || landmarker == null) return;
            long now = SystemClock.uptimeMillis();
            if (now - lastFrameMs < minIntervalMs) return; // analysis rate limiter: drop the frame
            lastFrameMs = now;
            convert(img);
            lastCaptureMs = now;
            landmarker.detectAsync(new BitmapImageBuilder(bitmap).build(), now);
        } catch (Throwable t) { error = t.toString(); }
        finally { if (img != null) img.close(); }
    }

    /** YUV_420_888 -> ARGB bitmap, rotated and (optionally) downscaled by nearest sampling. */
    private void convert(Image img) {
        int sw = img.getWidth(), sh = img.getHeight(), rot = rotation();
        boolean swap = rot % 180 != 0;
        int fullW = swap ? sh : sw, fullH = swap ? sw : sh;
        int step = Math.max(1, (int) Math.ceil(fullW / (double) maxInputW));
        int ow = fullW / step, oh = fullH / step;
        if (bitmap == null || bitmap.getWidth() != ow || bitmap.getHeight() != oh) {
            bitmap = Bitmap.createBitmap(ow, oh, Bitmap.Config.ARGB_8888); argb = new int[ow * oh];
        }
        Image.Plane[] p = img.getPlanes();
        java.nio.ByteBuffer yb = p[0].getBuffer(), ub = p[1].getBuffer(), vb = p[2].getBuffer();
        int ys = p[0].getRowStride(), us = p[1].getRowStride(), uvp = p[1].getPixelStride();
        for (int y = 0; y < oh; y++) {
            for (int x = 0; x < ow; x++) {
                int fx = x * step, fy = y * step, sx, sy;
                switch (rot) {
                    case 90:  sx = fy;            sy = sh - 1 - fx; break;
                    case 180: sx = sw - 1 - fx;   sy = sh - 1 - fy; break;
                    case 270: sx = sw - 1 - fy;   sy = fx;          break;
                    default:  sx = fx;            sy = fy;          break;
                }
                int Y = yb.get(sy * ys + sx) & 0xFF;
                int ci = (sy >> 1) * us + (sx >> 1) * uvp;
                int U = (ub.get(ci) & 0xFF) - 128, V = (vb.get(ci) & 0xFF) - 128;
                int R = clamp(Y + (int) (1.402f * V)), G = clamp(Y - (int) (0.344f * U + 0.714f * V)), B = clamp(Y + (int) (1.772f * U));
                argb[y * ow + x] = 0xFF000000 | (R << 16) | (G << 8) | B;
            }
        }
        bitmap.setPixels(argb, 0, ow, 0, 0, ow, oh);
    }

    private static int clamp(int v) { return v < 0 ? 0 : (v > 255 ? 255 : v); }
}
