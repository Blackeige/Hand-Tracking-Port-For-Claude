using System;
using UnityEngine;
class MT {
    static int fails;
    static void Check(bool ok, string msg) { if (!ok) { fails++; Console.WriteLine("FAIL: " + msg); } else Console.WriteLine("ok:   " + msg); }
    static float Ang(Vector3 a, Vector3 b) { return (float)Math.Acos(Mathf.Clamp(Vector3.Dot(a.normalized, b.normalized), -1f, 1f)) * 57.29578f; }
    static readonly int[] BoneOfLm = { 0, 3, 4, 5, 19, 6, 7, 8, 20, 9, 10, 11, 21, 12, 13, 14, 22, 16, 17, 18, 23 };

    static void Lms(Vector3[] bonePos, Vector3[] lm) { for (int i = 0; i < 21; i++) lm[i] = bonePos[BoneOfLm[i]]; }

    static void Main() {
        var pos = new Vector3[24]; var rot = new Quaternion[24];
        // 1. ProceduralHand: every bone's +X axis points at its child
        ProceduralHand.Build(Handedness.Right, Vector3.zero, Quaternion.identity, 1f, 1f, 1f, pos, rot);
        int[,] chain = { {6,7},{7,8},{8,20},{9,10},{10,11},{11,21},{12,13},{13,14},{14,22},{16,17},{17,18},{18,23},{3,4},{4,5},{5,19} };
        float worst = 0f;
        for (int i = 0; i < chain.GetLength(0); i++) {
            Vector3 d = pos[chain[i,1]] - pos[chain[i,0]];
            float a = Ang(rot[chain[i,0]] * Vector3.right, d); if (a > worst) worst = a;
        }
        Check(worst < 0.5f, "procedural bones: +X points to child (worst " + worst.ToString("F3") + " deg)");

        // 2. fist vs open gesture analysis
        var g = new HandGesture();
        HandGestures.Analyze(pos, ref g);
        Check(g.isOpen && !g.isFist && g.pinchStrength < 0.2f, "open hand detected as open (openness " + g.openness.ToString("F2") + ")");
        var fist = new Vector3[24]; var fr = new Quaternion[24];
        ProceduralHand.Build(Handedness.Right, Vector3.zero, Quaternion.identity, 0f, 0f, 0f, fist, fr);
        var g2 = new HandGesture(); HandGestures.Analyze(fist, ref g2);
        Check(g2.isFist && !g2.isOpen, "closed hand detected as fist (openness " + g2.openness.ToString("F2") + ")");
        float dOpen = Vector3.Distance(pos[20], pos[0]), dFist = Vector3.Distance(fist[20], fist[0]);
        Check(dFist < dOpen * 0.7f, "fist pulls index tip toward wrist (" + dOpen.ToString("F3") + " -> " + dFist.ToString("F3") + " m)");

        // 3. mapper round trip for both hands, several curls and a rotated wrist
        foreach (var hand in new[] { Handedness.Right, Handedness.Left }) {
            foreach (float c in new[] { 1f, 0.6f, 0.2f, 0f }) {
                var p0 = new Vector3[24]; var r0 = new Quaternion[24];
                ProceduralHand.Build(hand, new Vector3(0.05f, -0.1f, 0.4f), Quaternion.AngleAxis(-25f, Vector3.right) * Quaternion.AngleAxis(15f, Vector3.up), c, c, c, p0, r0);
                var lm = new Vector3[21]; Lms(p0, lm);
                var p1 = new Vector3[24]; var r1 = new Quaternion[24];
                LandmarkMapper.ToBones(lm, hand, p1, r1);
                float posErr = 0f; foreach (int i in new[] {0,6,7,8,9,10,11,12,13,14,16,17,18}) posErr = Math.Max(posErr, Vector3.Distance(p0[i], p1[i]));
                float dirErr = 0f, rollErr = 0f;
                foreach (int i in new[] {6,7,9,10,12,13,16,17}) {
                    dirErr = Math.Max(dirErr, Ang(r0[i] * Vector3.right, r1[i] * Vector3.right));
                    rollErr = Math.Max(rollErr, Ang(r0[i] * Vector3.up, r1[i] * Vector3.up));
                }
                Check(posErr < 1e-4f && dirErr < 1f, hand + " curl " + c + ": positions exact, bone axis err " + dirErr.ToString("F2") + " deg");
                Check(rollErr < 12f, hand + " curl " + c + ": bone roll (back-of-hand side) err " + rollErr.ToString("F2") + " deg");
            }
        }

        // 4. camera placement: pinhole distance estimate on synthetic projection
        var intr = new LandmarkMapper.Intrinsics { hfovDeg = 70f, width = 640, height = 480 };
        foreach (float dist in new[] { 0.25f, 0.4f, 0.7f }) {
            var p0 = new Vector3[24]; var r0 = new Quaternion[24];
            Vector3 wrist = new Vector3(0.06f, 0.03f, dist);
            ProceduralHand.Build(Handedness.Right, wrist, Quaternion.AngleAxis(-70f, Vector3.right), 1f, 1f, 1f, p0, r0); // fingers tilted up toward the image
            var truth = new Vector3[21]; Lms(p0, truth);
            var img = new Vector3[21]; var world = new Vector3[21];
            for (int i = 0; i < 21; i++) {
                float u = intr.FocalPx * truth[i].x / truth[i].z + intr.width * 0.5f;
                float vimg = intr.height * 0.5f - intr.FocalPx * truth[i].y / truth[i].z;
                img[i] = new Vector3(u / intr.width, vimg / intr.height, 0f);
                Vector3 w = truth[i] - truth[0]; world[i] = new Vector3(w.x, -w.y, w.z);
            }
            var outLm = new Vector3[21]; float est;
            bool ok = LandmarkMapper.Place(img, world, intr, 1.5f, false, outLm, out est);
            float err = Math.Abs(est - truth[0].z) / truth[0].z;
            Check(ok && err < 0.01f, "distance " + dist + " m estimated " + est.ToString("F3") + " m (" + (err * 100).ToString("F1") + " % error)");
            Check(Vector3.Distance(outLm[8], truth[8]) < 0.006f, "fingertip placed within 6 mm at " + dist + " m (" + Vector3.Distance(outLm[8], truth[8]).ToString("F3") + ")");
        }
        // too-far hand is rejected (detection distance setting)
        var imgF = new Vector3[21]; var worldF = new Vector3[21];
        for (int i = 0; i < 21; i++) { imgF[i] = new Vector3(0.5f + i * 0.0005f, 0.5f + i * 0.0005f, 0); worldF[i] = new Vector3(i * 0.005f, i * 0.005f, 0); }
        float e2; var o2 = new Vector3[21];
        Check(!LandmarkMapper.Place(imgF, worldF, intr, 0.5f, false, o2, out e2), "tiny/far hand rejected by max distance (" + e2.ToString("F2") + " m)");
        Console.WriteLine(fails == 0 ? "ALL PASSED" : (fails + " FAILED"));
        Environment.Exit(fails == 0 ? 0 : 1);
    }
}
