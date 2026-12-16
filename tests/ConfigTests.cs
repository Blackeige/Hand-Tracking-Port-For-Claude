using System;
class T {
    static int fails;
    static void Check(bool ok, string msg) { if (!ok) { fails++; Console.WriteLine("FAIL: " + msg); } else Console.WriteLine("ok:   " + msg); }
    static void Main() {
        // every preset must validate with zero corrections
        foreach (var n in new[] { "Ultra Performance", "Performance", "Équilibré", "Qualité" }) {
            var c = AppConfig.CreateProfile(n);
            Check(c.Validate().Count == 0, "preset '" + n + "' needs no correction");
        }
        // original physics preserved by the Quality profile
        var q = AppConfig.CreateProfile("Qualité");
        Check(Math.Abs(q.physics.fixedTimestep - 0.005f) < 1e-6f && q.physics.solverIterations == 10 && q.physics.solverVelocityIterations == 30, "Quality profile = original physics (0.005s, 10/30)");
        // ultra performance is strictly cheaper than quality
        var u = AppConfig.CreateProfile("Ultra Performance");
        Check(u.physics.fixedTimestep > q.physics.fixedTimestep && u.graphics.shadows == 0 && u.performance.targetFps < q.performance.targetFps, "Ultra Performance cheaper than Quality");
        // hostile values get clamped / snapped
        var bad = new AppConfig();
        bad.graphics.resolutionPercent = 5000; bad.graphics.msaa = 3; bad.performance.targetFps = 71;
        bad.physics.fixedTimestep = float.NaN; bad.physics.solverIterations = -4; bad.vr.ipdMm = 500f;
        bad.tracking.cameraWidth = 999; bad.vr.gyroRollOffsetDeg = 100; bad.graphics = bad.graphics;
        var log = bad.Validate();
        Check(bad.graphics.resolutionPercent == 100, "percent clamped to 100");
        Check(bad.graphics.msaa == 2 || bad.graphics.msaa == 4, "msaa snapped to allowed value (" + bad.graphics.msaa + ")");
        Check(bad.performance.targetFps == 72, "fps 71 snapped to 72");
        Check(bad.physics.fixedTimestep >= 0.004f && !float.IsNaN(bad.physics.fixedTimestep), "NaN timestep repaired");
        Check(bad.physics.solverIterations == 1, "negative iterations clamped");
        Check(bad.vr.ipdMm == 80f, "ipd clamped");
        Check(bad.tracking.cameraWidth == 1280 && bad.tracking.cameraHeight == 720, "camera size snapped to a valid pair");
        Check(bad.vr.gyroRollOffsetDeg == 90, "gyro roll snapped");
        Check(log.Count >= 8, "corrections reported (" + log.Count + ")");
        // null sections (corrupt json) are rebuilt
        var nul = new AppConfig(); nul.graphics = null; nul.tracking = null; nul.profile = "";
        nul.Validate();
        Check(nul.graphics != null && nul.tracking != null && nul.profile == "Personnalisé", "null sections rebuilt");
        // maxDeltaTime never below fixed timestep
        var m = new AppConfig(); m.physics.fixedTimestep = 0.03f; m.physics.maxDeltaTime = 0.01f; m.Validate();
        Check(m.physics.maxDeltaTime >= m.physics.fixedTimestep, "maxDeltaTime >= fixedTimestep");
        Console.WriteLine(fails == 0 ? "ALL PASSED" : (fails + " FAILED"));
        Environment.Exit(fails == 0 ? 0 : 1);
    }
}
