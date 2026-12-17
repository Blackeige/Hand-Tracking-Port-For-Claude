using UnityEngine;

/// <summary>
/// Converts MediaPipe's 21 hand landmarks into the 24-bone OVR layout used by PhysicsHand.
/// Pure math (no Android / MediaPipe types) so it is unit-tested outside Unity.
///
/// Camera depth is an ESTIMATE: distance = focal_px * real_size / image_size, using the
/// wrist -> middle-MCP segment. The hand SHAPE comes from MediaPipe's metric world landmarks.
/// </summary>
public static class LandmarkMapper
{
    // OVR bone id -> MediaPipe landmark index (-1 = derived)
    static readonly int[] Lm =
    {
        0, -1, -1, 1, 2, 3,          // wrist, forearm(derived), thumb0(derived), thumb1..3
        5, 6, 7, 9, 10, 11, 13, 14, 15,
        -1, 17, 18, 19,              // pinky0(derived), pinky1..3
        4, 8, 12, 16, 20             // tips
    };
    static readonly int[] BoneChild = BuildChildTable();
    static readonly int[] BoneParent = { -1, 0, 0, 2, 3, 4, 0, 6, 7, 0, 9, 10, 0, 12, 13, 0, 15, 16, 17, 5, 8, 11, 14, 18 };

    static int[] BuildChildTable()
    {
        var c = new int[24];
        for (int i = 0; i < 24; i++) c[i] = -1;
        c[0] = 9;  c[1] = 9;                // wrist/forearm point towards middle1
        c[2] = 3;  c[3] = 4;  c[4] = 5;  c[5] = 19;
        c[6] = 7;  c[7] = 8;  c[8] = 20;
        c[9] = 10; c[10] = 11; c[11] = 21;
        c[12] = 13; c[13] = 14; c[14] = 22;
        c[15] = 16; c[16] = 17; c[17] = 18; c[18] = 23;
        return c;
    }

    /// <param name="lm">21 landmark positions, metres, already in head-space axes (+X right, +Y up, +Z forward), wrist at lm[0].</param>
    public static void ToBones(Vector3[] lm, Handedness hand, Vector3[] pos, Quaternion[] rot)
    {
        Vector3 wrist = lm[0];
        for (int i = 0; i < 24; i++)
        {
            int k = Lm[i];
            if (k >= 0) pos[i] = lm[k];
        }
        pos[(int)HandBoneId.Hand_Thumb0] = Vector3.Lerp(wrist, lm[1], 0.55f);
        pos[(int)HandBoneId.Hand_Pinky0] = Vector3.Lerp(wrist, lm[17], 0.2f);
        Vector3 f = Norm(lm[9] - wrist, Vector3.forward);
        pos[(int)HandBoneId.Hand_ForearmStub] = wrist - f * 0.03f;

        // hand frame: fingers = f, flexion axis = across the knuckles, up = back of the hand
        Vector3 across = hand == Handedness.Right ? lm[17] - lm[5] : lm[5] - lm[17];
        across = Norm(across - f * Vector3.Dot(across, f), Vector3.right);
        Vector3 up = Norm(Vector3.Cross(f, across), Vector3.up);

        for (int i = 0; i < 24; i++)
        {
            int c = BoneChild[i];
            if (c < 0) { rot[i] = rot[BoneParent[i]]; continue; }   // tips inherit
            Vector3 dir = Norm(pos[c] - pos[i], f);
            Vector3 z = -across; z = Norm(z - dir * Vector3.Dot(z, dir), Vector3.Cross(dir, up));
            Vector3 y = Vector3.Cross(z, dir);
            rot[i] = Quaternion.LookRotation(z, y);   // local +X == dir
        }
    }

    static float Sq(float v) { return v * v; }

    static Vector3 Norm(Vector3 v, Vector3 fallback)
    { float m = v.magnitude; return m > 1e-6f ? v / m : fallback; }

    // ------------------------------------------------------------------ camera -> head space
    public struct Intrinsics
    {
        public float hfovDeg;      // horizontal field of view of the capture (after rotation/crop)
        public int width, height;
        public float FocalPx => 0.5f * width / Mathf.Tan(0.5f * hfovDeg * Mathf.Deg2Rad);
    }

    /// <summary>
    /// Places a hand in camera space. imageLm = MediaPipe normalised image landmarks (x,y in 0..1, y down),
    /// worldLm = MediaPipe world landmarks (metres, x right, y down, z away), both for the same hand.
    /// Returns false if the hand is outside maxDistance or degenerate.
    /// </summary>
    public static bool Place(Vector3[] imageLm, Vector3[] worldLm, Intrinsics k, float maxDistance, bool mirrored, Vector3[] outLm, out float distance)
    {
        distance = 0f;
        // Full perspective solve on the reference segment (wrist->middle MCP or index MCP->pinky MCP,
        // whichever is larger on screen). The metric 3D segment s comes from MediaPipe's world landmarks;
        // with image points A,B:  x_b = u_b*z_b/f, x_a = u_a*z_a/f, z_b = z_a + s_z  =>  closed form for z_a.
        float f = k.FocalPx, bestPx = 0f, za = 0f;
        for (int seg = 0; seg < 2; seg++)
        {
            int a = seg == 0 ? 0 : 5, b = seg == 0 ? 9 : 17;
            float ua = (imageLm[a].x - 0.5f) * k.width, va = (0.5f - imageLm[a].y) * k.height;
            float ub = (imageLm[b].x - 0.5f) * k.width, vb = (0.5f - imageLm[b].y) * k.height;
            float du = ub - ua, dv = vb - va;
            float px2 = du * du + dv * dv;
            if (px2 <= bestPx * bestPx || px2 < 16f) continue;
            float sx = worldLm[b].x - worldLm[a].x, sy = -(worldLm[b].y - worldLm[a].y), sz = worldLm[b].z - worldLm[a].z;
            float z = (du * (sx * f - ub * sz) + dv * (sy * f - vb * sz)) / px2;   // depth of point a
            if (z <= 0f) continue;
            bestPx = Mathf.Sqrt(px2);
            za = z - (worldLm[a].z - worldLm[0].z);                                   // back to the wrist
        }
        if (bestPx < 4f) return false;
        distance = za;                                                              // pinhole model, ESTIMATE
        if (distance > maxDistance || distance < 0.08f) return false;

        float u = (imageLm[0].x - 0.5f) * k.width, v = (0.5f - imageLm[0].y) * k.height;
        Vector3 wristCam = new Vector3(u / k.FocalPx * distance, v / k.FocalPx * distance, distance);
        if (mirrored) wristCam.x = -wristCam.x;                                // selfie preview is mirrored
        for (int i = 0; i < 21; i++)
        {
            Vector3 w = worldLm[i] - worldLm[0];
            Vector3 p = new Vector3(w.x, -w.y, w.z);                           // y down -> up; z stays "away"
            if (mirrored) p.x = -p.x;
            outLm[i] = wristCam + p;
        }
        return true;
    }
}
