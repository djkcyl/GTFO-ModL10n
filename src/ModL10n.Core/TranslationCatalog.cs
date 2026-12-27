using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using BepInEx.Logging;
using Localization;

namespace ModL10n.Core;

public sealed class ModOverrideConfig
{
    // Optional per-mod language override ("Auto" = inherit global config).
    public string LanguageMode { get; set; } = "Auto";

    // Optional per-mod switch to prefer official GTFO GameData translations (null = inherit global config).
    public bool? UseOfficialGameData { get; set; } = null;

    // Arbitrary adapter-specific string options (e.g. "ModsTabName": "MIRR 模组").
    public Dictionary<string, string> Options { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // Optional per-language UI string overrides: { "Chinese_Simplified": { "Favourites": "收藏夹" }, "*": { ... } }
    public Dictionary<string, Dictionary<string, string>> Strings { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // Optional numeric ID overrides grouped by category (e.g. "Effect": { "11": "投射物抗性" }, "Condition": { "11": "远离敌人" })
    public Dictionary<string, Dictionary<uint, string>> IdOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class TranslationCatalog
{
    private readonly GlobalConfig _global;
    private readonly ManualLogSource _log;
    private readonly string _overridePath;
    private readonly Dictionary<string, Dictionary<string, string>> _builtin = new(StringComparer.OrdinalIgnoreCase);
    private ModOverrideConfig _override = new();
    private DateTime _lastWriteUtc;
    private float _nextReloadCheck;

    public string ModId { get; }

    public TranslationCatalog(string modId, GlobalConfig global, string overridePath, ManualLogSource log)
    {
        ModId = modId;
        _global = global ?? new GlobalConfig();
        _overridePath = overridePath;
        _log = log;
        LoadOverrides(createIfMissing: _global.GenerateOverrideTemplates);
    }

    public Language CurrentLanguage => LanguageResolver.Resolve(_override.LanguageMode);
    public bool IsEnglish => CurrentLanguage == Language.English;
    public bool IsActive => !IsEnglish;
    public bool UseOfficialGameData => _override.UseOfficialGameData ?? _global.UseOfficialGameData;

    public void LoadEmbeddedJson(Assembly assembly, string resourceSuffix)
    {
        if (assembly == null || string.IsNullOrEmpty(resourceSuffix)) return;
        string resName = null;
        foreach (var name in assembly.GetManifestResourceNames())
        {
            if (name.EndsWith(resourceSuffix, StringComparison.OrdinalIgnoreCase))
            {
                resName = name;
                break;
            }
        }
        if (resName == null)
        {
            _log?.LogWarning($"[{ModId}] embedded locale resource not found: {resourceSuffix}");
            return;
        }
        using var stream = assembly.GetManifestResourceStream(resName);
        if (stream == null) return;
        using var reader = new StreamReader(stream);
        LoadBuiltInJson(reader.ReadToEnd());
    }

    public void LoadBuiltInJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return;
        var data = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(json, GlobalConfig.JsonOptions);
        if (data == null) return;
        foreach (var (lang, map) in data)
        {
            if (map == null) continue;
            if (!_builtin.TryGetValue(lang, out var dest))
                _builtin[lang] = dest = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (k, v) in map) dest[k] = v;
        }
    }

    public void ReloadIfChanged()
    {
        if (string.IsNullOrEmpty(_overridePath)) return;
        float now = UnityEngine.Time.unscaledTime;
        if (now < _nextReloadCheck) return;
        _nextReloadCheck = now + 2f;
        try
        {
            if (!File.Exists(_overridePath)) return;
            var written = File.GetLastWriteTimeUtc(_overridePath);
            if (written != _lastWriteUtc) LoadOverrides(createIfMissing: false);
        }
        catch { }
    }

    private void LoadOverrides(bool createIfMissing)
    {
        if (string.IsNullOrEmpty(_overridePath)) return;
        try
        {
            if (File.Exists(_overridePath))
            {
                var loaded = JsonSerializer.Deserialize<ModOverrideConfig>(File.ReadAllText(_overridePath), GlobalConfig.JsonOptions);
                if (loaded != null) _override = Normalize(loaded);
                _lastWriteUtc = File.GetLastWriteTimeUtc(_overridePath);
            }
            else if (createIfMissing)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_overridePath)!);
                File.WriteAllText(_overridePath, JsonSerializer.Serialize(_override, GlobalConfig.JsonOptions));
                _lastWriteUtc = File.GetLastWriteTimeUtc(_overridePath);
            }
        }
        catch (Exception e)
        {
            _log?.LogWarning($"[{ModId}] override load failed ({_overridePath}): {e.Message}");
        }
    }

    private static ModOverrideConfig Normalize(ModOverrideConfig src)
    {
        src.Options = src.Options != null
            ? new Dictionary<string, string>(src.Options, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var normStrings = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        if (src.Strings != null)
        {
            foreach (var (lang, map) in src.Strings)
                if (map != null) normStrings[lang] = new Dictionary<string, string>(map, StringComparer.OrdinalIgnoreCase);
        }
        src.Strings = normStrings;
        src.IdOverrides = src.IdOverrides != null
            ? new Dictionary<string, Dictionary<uint, string>>(src.IdOverrides, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, Dictionary<uint, string>>(StringComparer.OrdinalIgnoreCase);
        return src;
    }

    public string GetOption(string key, string fallback = "")
    {
        ReloadIfChanged();
        return _override.Options.TryGetValue(key, out string v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : fallback;
    }

    public string GetIdOverride(string group, uint id)
    {
        ReloadIfChanged();
        if (_override.IdOverrides.TryGetValue(group, out var map) && map != null &&
            map.TryGetValue(id, out string val) && !string.IsNullOrWhiteSpace(val))
            return val;
        return null;
    }

    public string Get(string key, string fallback = null)
    {
        ReloadIfChanged();
        string langKey = CurrentLanguage.ToString();

        if (_override.Strings.TryGetValue(langKey, out var ovLang) && ovLang.TryGetValue(key, out string v1) && !string.IsNullOrEmpty(v1))
            return v1;
        if (_override.Strings.TryGetValue("*", out var ovAny) && ovAny.TryGetValue(key, out string v2) && !string.IsNullOrEmpty(v2))
            return v2;
        if (_builtin.TryGetValue(langKey, out var biLang) && biLang.TryGetValue(key, out string v3) && !string.IsNullOrEmpty(v3))
            return v3;
        if (_builtin.TryGetValue("English", out var biEn) && biEn.TryGetValue(key, out string v4) && !string.IsNullOrEmpty(v4))
            return v4;
        return fallback ?? key;
    }

    public string Format(string key, params object[] args)
    {
        string template = Get(key);
        try { return string.Format(template, args); }
        catch { return template; }
    }
}
