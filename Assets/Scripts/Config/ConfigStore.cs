using System;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Persistent configuration: config.json + named profiles in persistentDataPath.
/// Never throws: a corrupt file is backed up (.bad) and replaced by the Balanced profile.
/// </summary>
public static class ConfigStore
{
    const string FileName = "config.json";
    const string ProfilesDir = "profiles";
    static AppConfig _current;

    public static string ConfigPath => Path.Combine(Application.persistentDataPath, FileName);
    static string ProfilesPath => Path.Combine(Application.persistentDataPath, ProfilesDir);

    public static AppConfig Current { get { if (_current == null) _current = Load(); return _current; } }

    public static AppConfig Load()
    {
        AppConfig cfg = null;
        try
        {
            if (File.Exists(ConfigPath))
            {
                string json = File.ReadAllText(ConfigPath, Encoding.UTF8);
                cfg = new AppConfig();
                JsonUtility.FromJsonOverwrite(json, cfg);
                if (cfg.version > AppConfig.CurrentVersion)
                    Debug.LogWarning("[Config] config written by a newer version (" + cfg.version + "), unknown fields ignored");
                cfg.version = AppConfig.CurrentVersion;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Config] invalid config.json, using defaults: " + e.Message);
            try { File.Move(ConfigPath, ConfigPath + ".bad-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss")); } catch { }
            cfg = null;
        }
        if (cfg == null) { cfg = AppConfig.CreateProfile("Équilibré"); _current = cfg; Save(); }
        var fixes = cfg.Validate();
        foreach (var f in fixes) Debug.LogWarning("[Config] corrected " + f);
        _current = cfg;
        return cfg;
    }

    public static bool Save(AppConfig cfg = null)
    {
        if (cfg != null) _current = cfg;
        if (_current == null) return false;
        try
        {
            _current.Validate();
            WriteAtomic(ConfigPath, JsonUtility.ToJson(_current, true));
            return true;
        }
        catch (Exception e) { Debug.LogError("[Config] save failed: " + e.Message); return false; }
    }

    /// <summary>Restore the default (Balanced) settings and persist them.</summary>
    public static AppConfig ResetToDefaults()
    {
        _current = AppConfig.CreateProfile("Équilibré");
        Save();
        return _current;
    }

    /// <summary>Replace the current settings with a built-in profile (Custom keeps the current values).</summary>
    public static AppConfig SelectProfile(string name)
    {
        if (!AppConfig.IsPreset(name)) { Current.profile = "Personnalisé"; return _current; }
        var p = AppConfig.CreateProfile(name);
        // keep UI-only preferences that are not part of a quality profile
        p.advanced = Current.advanced;
        p.tracking.source = Current.tracking.source;
        p.tracking.cameraFacing = Current.tracking.cameraFacing;
        p.vr = Current.vr;
        _current = p;
        return p;
    }

    // ---- user-named profiles ----
    public static string[] ListProfiles()
    {
        try
        {
            if (!Directory.Exists(ProfilesPath)) return new string[0];
            var files = Directory.GetFiles(ProfilesPath, "*.json");
            for (int i = 0; i < files.Length; i++) files[i] = Path.GetFileNameWithoutExtension(files[i]);
            Array.Sort(files);
            return files;
        }
        catch { return new string[0]; }
    }

    public static bool SaveProfile(string name, AppConfig cfg)
    {
        name = Sanitize(name); if (name.Length == 0) return false;
        try
        {
            Directory.CreateDirectory(ProfilesPath);
            var copy = JsonUtility.FromJson<AppConfig>(JsonUtility.ToJson(cfg));
            copy.profile = name; copy.Validate();
            WriteAtomic(Path.Combine(ProfilesPath, name + ".json"), JsonUtility.ToJson(copy, true));
            return true;
        }
        catch (Exception e) { Debug.LogError("[Config] profile save failed: " + e.Message); return false; }
    }

    public static AppConfig LoadProfile(string name)
    {
        try
        {
            string p = Path.Combine(ProfilesPath, Sanitize(name) + ".json");
            if (!File.Exists(p)) return null;
            var c = new AppConfig();
            JsonUtility.FromJsonOverwrite(File.ReadAllText(p, Encoding.UTF8), c);
            c.Validate(); c.profile = name; _current = c;
            return c;
        }
        catch (Exception e) { Debug.LogWarning("[Config] profile load failed: " + e.Message); return null; }
    }

    public static bool DeleteProfile(string name)
    {
        try { string p = Path.Combine(ProfilesPath, Sanitize(name) + ".json"); if (File.Exists(p)) { File.Delete(p); return true; } }
        catch { }
        return false;
    }

    static string Sanitize(string n)
    {
        if (string.IsNullOrEmpty(n)) return "";
        var sb = new StringBuilder();
        foreach (char c in n.Trim()) if (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_') sb.Append(c);
        return sb.ToString();
    }

    static void WriteAtomic(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, content, new UTF8Encoding(false));
        if (File.Exists(path)) File.Delete(path);
        File.Move(tmp, path);
    }
}
