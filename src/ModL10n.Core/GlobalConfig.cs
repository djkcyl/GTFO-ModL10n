using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using BepInEx.Logging;

namespace ModL10n.Core;

public sealed class GlobalConfig
{
    // "Auto" (follow GTFO's active game language across all 12 official languages),
    // or any Localization.Language enum name / short alias (zh-CN, zh-TW, ja, ko, ru, fr, de, es, it, pt-BR, pl, en).
    public string LanguageMode { get; set; } = "Auto";

    // Prefer GTFO's official GameData / TextDataBlock translations whenever available.
    public bool UseOfficialGameData { get; set; } = true;

    // Auto-create minimal override JSON files under BepInEx/config/ModL10n/overrides/<ModId>.json for active adapters.
    public bool GenerateOverrideTemplates { get; set; } = true;

    // Adapter IDs listed here (e.g. "mirr.Boosters") will be skipped at startup.
    public List<string> DisabledAdapters { get; set; } = new();

    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static GlobalConfig LoadOrCreate(string path, ManualLogSource log)
    {
        var cfg = new GlobalConfig();
        try
        {
            if (File.Exists(path))
            {
                var loaded = JsonSerializer.Deserialize<GlobalConfig>(File.ReadAllText(path), JsonOptions);
                if (loaded != null) cfg = loaded;
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, JsonSerializer.Serialize(cfg, JsonOptions));
            }
        }
        catch (Exception e)
        {
            log?.LogWarning($"ModL10n config load failed ({path}): {e.Message}");
        }
        cfg.DisabledAdapters ??= new List<string>();
        return cfg;
    }

    public bool IsDisabled(string adapterId) =>
        DisabledAdapters.Exists(x => string.Equals(x, adapterId, StringComparison.OrdinalIgnoreCase));
}
