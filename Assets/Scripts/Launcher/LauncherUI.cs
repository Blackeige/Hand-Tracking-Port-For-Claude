using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// In-game launcher. Builds its whole uGUI at runtime, edits the AppConfig, persists it
/// (ConfigStore) and applies it BEFORE the gameplay scene loads. Touch friendly, dark theme.
/// </summary>
public sealed class LauncherUI : MonoBehaviour
{
    const string GameScene = "Main";
    static readonly string[] PageNames = { "Accueil", "Performances", "Graphismes", "VR", "Hand Tracking", "Avancé", "Monitoring", "Informations" };

    AppConfig cfg;
    UiKit ui;
    GameObject canvasRoot;
    RectTransform host;
    readonly List<RectTransform> pages = new List<RectTransform>();
    readonly List<Image> navImgs = new List<Image>();
    int current;
    bool dirty; float dirtyAt;
    Text monitorText;
    Text homeSummary;
    Text statusText;

    void Awake()
    {
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        cfg = ConfigStore.Load();
        ui = new UiKit(Resources.GetBuiltinResource<Font>("Arial.ttf"));
        if (FindObjectOfType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        Build();
    }

    void Update()
    {
        if (dirty && Time.unscaledTime - dirtyAt > 0.6f) { ConfigStore.Save(cfg); dirty = false; }
        if (current == 6 && monitorText != null)
        {
            var m = PerformanceMonitor.Ensure(); PerformanceMonitor.IntervalSeconds = 0.5f;
            monitorText.text = string.IsNullOrEmpty(m.Text) ? "Mesure en cours…" : m.Text;
        }
    }

    void OnApplicationPause(bool paused) { if (paused && dirty) { ConfigStore.Save(cfg); dirty = false; } }
    void OnApplicationQuit() { if (dirty) ConfigStore.Save(cfg); }

    void Touch() { cfg.profile = "Personnalisé"; MarkDirty(); }
    void MarkDirty() { dirty = true; dirtyAt = Time.unscaledTime; RefreshSummary(); }

    // =============================================================== layout
    void Build()
    {
        if (canvasRoot != null) Destroy(canvasRoot);
        pages.Clear(); navImgs.Clear();

        canvasRoot = new GameObject("LauncherCanvas", typeof(RectTransform));
        var canvas = canvasRoot.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1200); scaler.matchWidthOrHeight = 0.5f;
        canvasRoot.AddComponent<GraphicRaycaster>();
        var rootRt = (RectTransform)canvasRoot.transform;
        UiKit.Img(UiKit.NewRect("Bg", rootRt), UiKit.Bg, false); UiKit.Stretch((RectTransform)rootRt.Find("Bg"));

        var nav = UiKit.NewRect("Nav", rootRt);
        nav.anchorMin = Vector2.zero; nav.anchorMax = new Vector2(0, 1); nav.pivot = new Vector2(0, 0.5f); nav.sizeDelta = new Vector2(400, 0);
        UiKit.Img(nav, new Color(0.085f, 0.095f, 0.12f));
        var v = nav.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(20, 20, 30, 20); v.spacing = 12; v.childControlWidth = v.childControlHeight = true; v.childForceExpandHeight = false; v.childForceExpandWidth = true;
        var title = ui.Label(nav, "HANDTRACKING\nPHYSICS VR", 40, TextAnchor.MiddleLeft, UiKit.TextCol); UiKit.Le(title.rectTransform, 130);
        for (int i = 0; i < PageNames.Length; i++)
        {
            int idx = i;
            var b = ui.Button(nav, PageNames[i], 36, UiKit.Panel, () => Show(idx), 100);
            navImgs.Add(b.GetComponent<Image>());
        }

        host = UiKit.NewRect("Host", rootRt);
        host.anchorMin = Vector2.zero; host.anchorMax = Vector2.one; host.offsetMin = new Vector2(400, 0); host.offsetMax = Vector2.zero;

        BuildHome(NewPage()); BuildPerf(NewPage()); BuildGraphics(NewPage()); BuildVr(NewPage());
        BuildTracking(NewPage()); BuildAdvanced(NewPage()); BuildMonitor(NewPage()); BuildInfo(NewPage());
        Show(current);
    }

    RectTransform NewPage()
    {
        var page = UiKit.NewRect("Page" + pages.Count, host); UiKit.Stretch(page);
        UiKit.Img(page, Color.clear);
        var sr = page.gameObject.AddComponent<ScrollRect>();
        var vp = UiKit.NewRect("Viewport", page); UiKit.Stretch(vp); vp.gameObject.AddComponent<RectMask2D>();
        var content = UiKit.NewRect("Content", vp);
        content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1); content.sizeDelta = Vector2.zero;
        var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 14; vlg.padding = new RectOffset(36, 36, 24, 60);
        vlg.childControlWidth = vlg.childControlHeight = true; vlg.childForceExpandHeight = false; vlg.childForceExpandWidth = true;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        sr.viewport = vp; sr.content = content; sr.horizontal = false; sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Elastic; sr.scrollSensitivity = 40; sr.inertia = true;
        pages.Add(page);
        return content;
    }

    void Show(int i)
    {
        current = i;
        for (int p = 0; p < pages.Count; p++) pages[p].gameObject.SetActive(p == i);
        for (int n = 0; n < navImgs.Count; n++) navImgs[n].color = n == i ? UiKit.Accent : UiKit.Panel;
        RefreshSummary();
    }

    // =============================================================== row builders
    RectTransform Row(RectTransform page, float h = 100)
    {
        var r = UiKit.NewRect("Row", page); UiKit.Img(r, UiKit.Panel, false); UiKit.Le(r, h);
        var hl = r.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.padding = new RectOffset(26, 26, 10, 10); hl.spacing = 24; hl.childAlignment = TextAnchor.MiddleLeft;
        hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
        return r;
    }

    void Header(RectTransform page, string text)
    { var t = ui.Label(page, text, 46, TextAnchor.LowerLeft, UiKit.TextCol); UiKit.Le(t.rectTransform, 90); }

    void Note(RectTransform page, string text)
    { var t = ui.Label(page, text, 28, TextAnchor.UpperLeft, UiKit.Muted); UiKit.Le(t.rectTransform, 40); }

    void Slider(RectTransform page, string label, float min, float max, bool whole, Func<float> get, Action<float> set, string fmt)
    {
        var row = Row(page);
        var l = ui.Label(row, label, 32, TextAnchor.MiddleLeft, UiKit.TextCol); UiKit.Le(l.rectTransform, flexW: 1, minW: 300);
        var val = ui.Label(row, "", 32, TextAnchor.MiddleRight, UiKit.Accent); UiKit.Le(val.rectTransform, prefW: 190);
        var s = ui.Slider(row, min, max, whole, Mathf.Clamp(get(), min, max)); UiKit.Le(s.GetComponent<RectTransform>(), prefW: 620);
        val.text = get().ToString(fmt);
        s.onValueChanged.AddListener(x => { set(x); val.text = x.ToString(fmt); Touch(); });
    }

    void Toggle(RectTransform page, string label, Func<bool> get, Action<bool> set)
    {
        var row = Row(page);
        var l = ui.Label(row, label, 32, TextAnchor.MiddleLeft, UiKit.TextCol); UiKit.Le(l.rectTransform, flexW: 1);
        Button btn = null; Text txt = null;
        Action paint = () => { btn.GetComponent<Image>().color = get() ? UiKit.Good : new Color(0.3f, 0.32f, 0.38f); txt.text = get() ? "ACTIVÉ" : "DÉSACTIVÉ"; };
        btn = ui.Button(row, "", 30, UiKit.Panel, () => { set(!get()); paint(); Touch(); }, 80);
        txt = btn.GetComponentInChildren<Text>(); UiKit.Le(btn.GetComponent<RectTransform>(), prefW: 260);
        paint();
    }

    void Choice(RectTransform page, string label, string[] options, Func<int> get, Action<int> set)
    {
        var row = Row(page);
        var l = ui.Label(row, label, 32, TextAnchor.MiddleLeft, UiKit.TextCol); UiKit.Le(l.rectTransform, flexW: 1);
        Button main = null;
        var list = UiKit.NewRect("Options", page); UiKit.Img(list, UiKit.PanelHi, false);
        var lv = list.gameObject.AddComponent<VerticalLayoutGroup>();
        lv.padding = new RectOffset(60, 60, 10, 10); lv.spacing = 8; lv.childControlWidth = lv.childControlHeight = true; lv.childForceExpandHeight = false;
        Func<string> cur = () => options[Mathf.Clamp(get(), 0, options.Length - 1)] + "   ▼";
        main = ui.Button(row, cur(), 30, UiKit.PanelHi, () =>
        {
            bool open = !list.gameObject.activeSelf; list.gameObject.SetActive(open);
            list.SetSiblingIndex(row.GetSiblingIndex() + 1);
        }, 80);
        UiKit.Le(main.GetComponent<RectTransform>(), prefW: 640);
        for (int i = 0; i < options.Length; i++)
        {
            int idx = i;
            ui.Button(list, options[i], 30, UiKit.Panel, () =>
            {
                set(idx); main.GetComponentInChildren<Text>().text = cur(); list.gameObject.SetActive(false); Touch();
            }, 84);
        }
        list.gameObject.SetActive(false);
    }

    // =============================================================== pages
    void BuildHome(RectTransform p)
    {
        Header(p, "Accueil");
        var play = ui.Button(p, "▶   PLAY", 64, UiKit.Good, StartGame, 200);
        Choice(p, "Profil", AppConfig.ProfileNames, () => Mathf.Max(0, Array.IndexOf(AppConfig.ProfileNames, cfg.profile)),
            i =>
            {
                string n = AppConfig.ProfileNames[i];
                if (AppConfig.IsPreset(n)) { cfg = ConfigStore.SelectProfile(n); MarkDirty(); Build(); }
                else { cfg.profile = "Personnalisé"; MarkDirty(); }
            });
        homeSummary = ui.Label(p, "", 30, TextAnchor.UpperLeft, UiKit.Muted); UiKit.Le(homeSummary.rectTransform, 210);

        var slotsHdr = ui.Label(p, "Profils personnels (3 emplacements)", 34, TextAnchor.LowerLeft, UiKit.TextCol); UiKit.Le(slotsHdr.rectTransform, 70);
        for (int s = 1; s <= 3; s++)
        {
            string slot = "Perso " + s;
            var row = Row(p, 100);
            var l = ui.Label(row, slot, 32, TextAnchor.MiddleLeft, UiKit.TextCol); UiKit.Le(l.rectTransform, flexW: 1);
            var save = ui.Button(row, "Enregistrer", 30, UiKit.Accent, () => { ConfigStore.SaveProfile(slot, cfg); SetStatus(slot + " enregistré"); }, 80); UiKit.Le(save.GetComponent<RectTransform>(), prefW: 300);
            var load = ui.Button(row, "Charger", 30, UiKit.PanelHi, () =>
            {
                var c = ConfigStore.LoadProfile(slot);
                if (c == null) SetStatus(slot + " est vide"); else { cfg = c; MarkDirty(); Build(); SetStatus(slot + " chargé"); }
            }, 80); UiKit.Le(load.GetComponent<RectTransform>(), prefW: 300);
        }
        var reset = ui.Button(p, "Restaurer les paramètres par défaut", 34, new Color(0.65f, 0.22f, 0.22f), () =>
        { cfg = ConfigStore.ResetToDefaults(); Build(); SetStatus("Paramètres restaurés (profil Équilibré)"); }, 100);
        statusText = ui.Label(p, "", 28, TextAnchor.MiddleLeft, UiKit.Good); UiKit.Le(statusText.rectTransform, 50);
    }

    void SetStatus(string s) { if (statusText != null) statusText.text = s; }

    void RefreshSummary()
    {
        if (homeSummary == null) return;
        int nw = Mathf.Max(Screen.currentResolution.width, Screen.currentResolution.height), nh = Mathf.Min(Screen.currentResolution.width, Screen.currentResolution.height);
        float s = GameSettingsApplier.ComputeFrameScale(cfg.graphics, nw, nh);
        int fps = cfg.performance.targetFps;
        homeSummary.text = "Profil : " + cfg.profile + "\n" +
            "Rendu : " + (cfg.vr.stereo ? "Cardboard SBS" : "écran classique") + " — " + Mathf.RoundToInt(nw * s) + "×" + Mathf.RoundToInt(nh * s) + " (" + Mathf.RoundToInt(s * 100) + " % de l'écran)\n" +
            "FPS cible : " + (fps == 0 ? "illimité" : fps.ToString()) + "   Physique : " + (1f / cfg.physics.fixedTimestep).ToString("F0") + " Hz, solveur " + cfg.physics.solverIterations + "/" + cfg.physics.solverVelocityIterations + "\n" +
            "Mains : " + (cfg.tracking.enabled ? SourceNames[cfg.tracking.source] : "tracking désactivé (tactile)");
    }

    static readonly string[] SourceNames = { "Automatique", "Simulation", "Tactile", "Caméra" };

    void BuildPerf(RectTransform p)
    {
        Header(p, "Performances");
        string[] fpsLabels = { "Illimité (taux de l'écran)", "20", "24", "30", "45", "60", "72 (si l'écran le permet)" };
        Choice(p, "FPS cible", fpsLabels, () => Mathf.Max(0, Array.IndexOf(AppConfig.FpsChoices, cfg.performance.targetFps)), i => cfg.performance.targetFps = AppConfig.FpsChoices[i]);
        Toggle(p, "VSync", () => cfg.performance.vSync, v => cfg.performance.vSync = v);
        Note(p, "Avec VSync, le FPS devient un diviseur du taux de l'écran. Sans VSync, le limiteur de FPS d'Unity est utilisé.");
        Header(p, "Physique des mains");
        Slider(p, "Pas de physique (Fixed Timestep)", 0.004f, 0.04f, false, () => cfg.physics.fixedTimestep, v => cfg.physics.fixedTimestep = v, "F4");
        Note(p, "Original : 0,005 s (200 Hz). 0,0166 s = 60 Hz. Plus grand = beaucoup moins de CPU, mains moins précises.");
        Slider(p, "Itérations du solveur", 1, 30, true, () => cfg.physics.solverIterations, v => cfg.physics.solverIterations = (int)v, "0");
        Slider(p, "Itérations de vitesse du solveur", 1, 30, true, () => cfg.physics.solverVelocityIterations, v => cfg.physics.solverVelocityIterations = (int)v, "0");
        Slider(p, "Delta time maximum (s)", 0.02f, 0.3f, false, () => cfg.physics.maxDeltaTime, v => cfg.physics.maxDeltaTime = v, "F3");
        Toggle(p, "Collisions continues sur les mains", () => cfg.physics.continuousHands, v => cfg.physics.continuousHands = v);
        Note(p, "Original : activé (ContinuousDynamic). Le désactiver économise du CPU mais les doigts peuvent traverser des objets rapides.");
    }

    void BuildGraphics(RectTransform p)
    {
        var g = cfg.graphics;
        Header(p, "Résolution");
        string[] res = { "Native (écran)", "320 × 240", "426 × 240", "480 × 270", "640 × 360", "800 × 450", "960 × 540", "1280 × 720", "Personnalisée" };
        Choice(p, "Résolution de rendu", res, () => cfg.graphics.resolutionPreset, i => cfg.graphics.resolutionPreset = i);
        Slider(p, "Personnalisée — largeur", 160, 3840, true, () => cfg.graphics.customWidth, v => cfg.graphics.customWidth = (int)v, "0");
        Slider(p, "Personnalisée — hauteur", 120, 2400, true, () => cfg.graphics.customHeight, v => cfg.graphics.customHeight = (int)v, "0");
        Slider(p, "Pourcentage de résolution", 25, 100, true, () => cfg.graphics.resolutionPercent, v => cfg.graphics.resolutionPercent = (int)v, "0");
        Note(p, "La résolution ne dépasse jamais celle de l'écran. Le préréglage fixe la hauteur ; la largeur suit le ratio de l'écran pour éviter toute déformation.");
        Toggle(p, "Résolution différente pour chaque œil", () => cfg.graphics.perEyeIndependent, v => cfg.graphics.perEyeIndependent = v);
        Slider(p, "Œil gauche (%)", 25, 100, true, () => cfg.graphics.leftEyePercent, v => cfg.graphics.leftEyePercent = (int)v, "0");
        Slider(p, "Œil droit (%)", 25, 100, true, () => cfg.graphics.rightEyePercent, v => cfg.graphics.rightEyePercent = (int)v, "0");
        Note(p, "Réglage par œil : mode Cardboard uniquement (chaque œil a sa propre texture de rendu).");

        Header(p, "Textures et filtrage");
        Choice(p, "Qualité des textures", new[] { "Pleine", "Moitié", "Quart", "Huitième" }, () => cfg.graphics.textureMipLimit, i => cfg.graphics.textureMipLimit = i);
        Choice(p, "Filtrage anisotrope", new[] { "Désactivé", "Par texture", "Forcé" }, () => cfg.graphics.anisotropic, i => cfg.graphics.anisotropic = i);
        Choice(p, "Anticrénelage (MSAA)", new[] { "Désactivé", "2x", "4x", "8x" }, () => Array.IndexOf(new[] { 1, 2, 4, 8 }, cfg.graphics.msaa), i => cfg.graphics.msaa = new[] { 1, 2, 4, 8 }[i]);

        Header(p, "Ombres et lumières");
        Choice(p, "Ombres", new[] { "Désactivées", "Dures", "Douces" }, () => cfg.graphics.shadows, i => cfg.graphics.shadows = i);
        Slider(p, "Distance des ombres (m)", 0, 100, true, () => cfg.graphics.shadowDistance, v => cfg.graphics.shadowDistance = (int)v, "0");
        Choice(p, "Résolution des ombres", new[] { "Basse", "Moyenne", "Haute", "Très haute" }, () => cfg.graphics.shadowResolution, i => cfg.graphics.shadowResolution = i);
        Choice(p, "Cascades d'ombres", new[] { "1", "2", "4" }, () => Array.IndexOf(new[] { 1, 2, 4 }, cfg.graphics.shadowCascades), i => cfg.graphics.shadowCascades = new[] { 1, 2, 4 }[i]);
        Slider(p, "Lumières par pixel", 0, 4, true, () => cfg.graphics.pixelLightCount, v => cfg.graphics.pixelLightCount = (int)v, "0");

        Header(p, "Géométrie et shaders");
        Slider(p, "Distance d'affichage (m)", 5, 500, true, () => cfg.graphics.drawDistance, v => cfg.graphics.drawDistance = (int)v, "0");
        Slider(p, "Biais de niveau de détail (LOD)", 0.1f, 4f, false, () => cfg.graphics.lodBias, v => cfg.graphics.lodBias = v, "F2");
        Slider(p, "LOD maximum", 0, 3, true, () => cfg.graphics.maxLodLevel, v => cfg.graphics.maxLodLevel = (int)v, "0");
        Choice(p, "Qualité des shaders", new[] { "Faible", "Moyenne", "Complète" }, () => cfg.graphics.shaderMaxLod <= 150 ? 0 : (cfg.graphics.shaderMaxLod <= 300 ? 1 : 2), i => cfg.graphics.shaderMaxLod = new[] { 150, 300, 600 }[i]);
        Choice(p, "Os par sommet (skinning)", new[] { "1", "2", "4" }, () => Array.IndexOf(new[] { 1, 2, 4 }, cfg.graphics.skinWeights), i => cfg.graphics.skinWeights = new[] { 1, 2, 4 }[i]);
        Note(p, "Non proposés car sans effet dans ce projet : post-traitement (aucun package), particules (aucun système), occlusion culling (aucune donnée précalculée).");
    }

    void BuildVr(RectTransform p)
    {
        Header(p, "Réalité virtuelle");
        Toggle(p, "Mode Cardboard (côte à côte)", () => cfg.vr.stereo, v => cfg.vr.stereo = v);
        Note(p, "Désactivé = mode écran classique (une seule caméra), utile pour le dépannage.");
        Slider(p, "IPD (mm)", 50, 80, false, () => cfg.vr.ipdMm, v => cfg.vr.ipdMm = v, "F1");
        Slider(p, "Champ de vision vertical (°)", 40, 120, true, () => cfg.vr.fovDeg, v => cfg.vr.fovDeg = v, "0");
        Slider(p, "Distorsion — k1", -0.1f, 0.6f, false, () => cfg.vr.lensK1, v => cfg.vr.lensK1 = v, "F3");
        Slider(p, "Distorsion — k2", -0.1f, 0.6f, false, () => cfg.vr.lensK2, v => cfg.vr.lensK2 = v, "F3");
        Slider(p, "Zoom de la distorsion", 0.5f, 1.5f, false, () => cfg.vr.distortionZoom, v => cfg.vr.distortionZoom = v, "F2");
        Slider(p, "Séparation des deux vues", -0.3f, 0.3f, false, () => cfg.vr.viewSeparation, v => cfg.vr.viewSeparation = v, "F2");
        Slider(p, "Sensibilité du gyroscope", 0.25f, 3f, false, () => cfg.vr.gyroSensitivity, v => cfg.vr.gyroSensitivity = v, "F2");
        Choice(p, "Rotation du capteur (si la vue est tournée)", new[] { "0°", "90°", "180°", "270°" }, () => Array.IndexOf(new[] { 0, 90, 180, 270 }, cfg.vr.gyroRollOffsetDeg), i => cfg.vr.gyroRollOffsetDeg = new[] { 0, 90, 180, 270 }[i]);
        Note(p, "Recentrage de la vue : en jeu, touchez l'écran avec 3 doigts.");
        Note(p, "Le gyroscope donne 3 degrés de liberté (rotation). Il n'y a pas de suivi de position de la tête sur un téléphone.");
    }

    void BuildTracking(RectTransform p)
    {
        var t = cfg.tracking;
        Header(p, "Hand Tracking");
        Toggle(p, "Tracking des mains", () => cfg.tracking.enabled, v => cfg.tracking.enabled = v);
        Choice(p, "Source", SourceNames, () => cfg.tracking.source, i => cfg.tracking.source = i);
        Note(p, TrackingBackends.MediaPipeCompiled ? "Caméra : backend MediaPipe présent."
            : "Caméra : le backend MediaPipe n'est PAS encore inclus dans cette version. Le mode Caméra utilise le tactile en attendant.");
        Choice(p, "Caméra", new[] { "Frontale", "Arrière" }, () => cfg.tracking.cameraFacing, i => cfg.tracking.cameraFacing = i);
        Choice(p, "Résolution caméra", new[] { "320 × 240", "640 × 480", "1280 × 720" }, () => Array.IndexOf(new[] { 320, 640, 1280 }, cfg.tracking.cameraWidth),
            i => { cfg.tracking.cameraWidth = new[] { 320, 640, 1280 }[i]; cfg.tracking.cameraHeight = new[] { 240, 480, 720 }[i]; });
        Slider(p, "Fréquence d'analyse caméra (Hz)", 5, 60, true, () => cfg.tracking.analysisHz, v => cfg.tracking.analysisHz = (int)v, "0");
        Slider(p, "Fréquence de mise à jour des mains (Hz)", 5, 120, true, () => cfg.tracking.pollHz, v => cfg.tracking.pollHz = (int)v, "0");
        Slider(p, "Seuil de confiance (sensibilité)", 0.1f, 0.95f, false, () => cfg.tracking.minConfidence, v => cfg.tracking.minConfidence = v, "F2");
        Toggle(p, "Lissage (réduction du tremblement)", () => cfg.tracking.smoothing, v => cfg.tracking.smoothing = v);
        Slider(p, "Lissage — fréquence de coupure min.", 0.05f, 10f, false, () => cfg.tracking.smoothingMinCutoff, v => cfg.tracking.smoothingMinCutoff = v, "F2");
        Slider(p, "Lissage — réactivité (bêta)", 0f, 5f, false, () => cfg.tracking.smoothingBeta, v => cfg.tracking.smoothingBeta = v, "F2");
        Slider(p, "Délai de perte du tracking (s)", 0f, 3f, false, () => cfg.tracking.lostTimeout, v => cfg.tracking.lostTimeout = v, "F2");
        Slider(p, "Distance de détection max (m)", 0.2f, 1.5f, false, () => cfg.tracking.maxDistanceM, v => cfg.tracking.maxDistanceM = v, "F2");
        Choice(p, "Qualité d'inférence MediaPipe", new[] { "Rapide (image d'entrée réduite à 320 px)", "Précise (résolution caméra complète)" }, () => cfg.tracking.modelComplexity, i => cfg.tracking.modelComplexity = i);
        Choice(p, "Calcul d'inférence", new[] { "CPU", "GPU" }, () => cfg.tracking.delegateType, i => cfg.tracking.delegateType = i);
        Slider(p, "Calibration : champ de vision caméra (° ; 0 = auto)", 0, 130, true, () => cfg.tracking.cameraFovOverrideDeg, v => cfg.tracking.cameraFovOverrideDeg = v < 40f ? 0f : v, "0");
        Note(p, "Si les mains semblent trop proches/loin de leur distance réelle, ajustez ce champ de vision (la valeur lue sur la caméra n'est qu'approximative).");
        Slider(p, "Nombre de mains max", 1, 2, true, () => cfg.tracking.maxHands, v => cfg.tracking.maxHands = (int)v, "0");
        Toggle(p, "Afficher les points de tracking", () => cfg.tracking.showLandmarks, v => cfg.tracking.showLandmarks = v);
        Toggle(p, "Afficher le squelette", () => cfg.tracking.showSkeleton, v => cfg.tracking.showSkeleton = v);
        Toggle(p, "Mode debug (journaux)", () => cfg.tracking.debug, v => cfg.tracking.debug = v);
        Note(p, "Les réglages caméra / MediaPipe sont enregistrés et appliqués dès que le backend caméra est présent. La profondeur depuis une caméra RGB est une estimation, pas une mesure.");
    }

    void BuildAdvanced(RectTransform p)
    {
        Header(p, "Avancé");
        Toggle(p, "Afficher la surcouche de monitoring en jeu", () => cfg.advanced.showMonitor, v => cfg.advanced.showMonitor = v);
        Slider(p, "Intervalle de mesure (ms)", 100, 5000, true, () => cfg.advanced.monitorIntervalMs, v => cfg.advanced.monitorIntervalMs = (int)v, "0");
        Note(p, "La surcouche utilise l'IMGUI et coûte un peu de CPU : à désactiver pour mesurer les performances finales.");
        Note(p, "Fichier de configuration :\n" + ConfigStore.ConfigPath);
        Note(p, "Un fichier invalide est renommé en .bad-… puis remplacé par le profil Équilibré. Toute valeur hors limites est corrigée au chargement.");
    }

    void BuildMonitor(RectTransform p)
    {
        Header(p, "Monitoring");
        monitorText = ui.Label(p, "", 36, TextAnchor.UpperLeft, UiKit.Good); UiKit.Le(monitorText.rectTransform, 620);
        Note(p, "Mesures du launcher lui-même. Pendant le jeu, activez la surcouche dans Avancé. « n/a » = non fourni par cet appareil. La température est celle de la batterie (les capteurs CPU/GPU ne sont pas exposés aux applications).");
    }

    void BuildInfo(RectTransform p)
    {
        Header(p, "Informations");
        var sb = new StringBuilder();
        sb.Append("Appareil : ").Append(SystemInfo.deviceModel).Append('\n');
        sb.Append("Système : ").Append(SystemInfo.operatingSystem).Append('\n');
        sb.Append("Processeur : ").Append(SystemInfo.processorType).Append(" ×").Append(SystemInfo.processorCount).Append('\n');
        sb.Append("GPU : ").Append(SystemInfo.graphicsDeviceName).Append(" (").Append(SystemInfo.graphicsDeviceType).Append(")\n");
        sb.Append("RAM : ").Append(SystemInfo.systemMemorySize).Append(" Mo\n");
        sb.Append("Écran : ").Append(Screen.currentResolution.width).Append('×').Append(Screen.currentResolution.height).Append(" @ ").Append(Screen.currentResolution.refreshRate).Append(" Hz\n");
        sb.Append("Gyroscope : ").Append(SystemInfo.supportsGyroscope ? "oui" : "NON").Append("   Accéléromètre : ").Append(SystemInfo.supportsAccelerometer ? "oui" : "non").Append('\n');
        var cams = WebCamTexture.devices;
        sb.Append("Caméras : ");
        if (cams.Length == 0) sb.Append("aucune détectée (ou permission non accordée)");
        for (int i = 0; i < cams.Length; i++) sb.Append(cams[i].name).Append(cams[i].isFrontFacing ? " [frontale]" : " [arrière]").Append(i < cams.Length - 1 ? ", " : "");
        sb.Append("\nUnity ").Append(Application.unityVersion).Append(" — version ").Append(Application.version).Append(" — ").Append(Application.identifier);
        var info = ui.Label(p, sb.ToString(), 30, TextAnchor.UpperLeft, UiKit.TextCol); UiKit.Le(info.rectTransform, 430);
        Header(p, "Limites connues");
        Note(p, "• Une caméra RGB ne donne pas un suivi 3D métrique : la profondeur des mains est estimée.\n• Dans un Cardboard standard la caméra arrière est souvent masquée : utilisez un casque à rabat/miroir à 45° ou le mode tactile.\n• Le gyroscope donne uniquement la rotation de la tête (3DoF).\n• La distorsion des lentilles est réglable mais n'est pas calibrée sur votre casque.\n• Les orientations du gyroscope et des os de la main doivent être validées sur l'appareil (voir docs/KNOWN_ISSUES.md).");
    }

    // =============================================================== actions
    void StartGame()
    {
        ConfigStore.Save(cfg); dirty = false;
        GameSettingsApplier.ApplyGlobal(cfg, applyResolution: true);
        SceneManager.LoadScene(GameScene);
    }
}
