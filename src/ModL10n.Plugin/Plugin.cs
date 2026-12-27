using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using ModL10n.Core;
using ModL10n.Plugin.Adapters.MirrBoosters;

namespace ModL10n.Plugin;

[BepInPlugin(Guid, Name, Version)]
// Soft-depend on supported mods so BepInEx loads them before ModL10n when present,
// while still loading cleanly when any of them are absent.
[BepInDependency("mirr.Boosters", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BasePlugin
{
    public const string Guid = "A60.GTFO.ModL10n";
    public const string Name = "GTFO-ModL10n";
    public const string Version = "1.0.2";

    private GlobalConfig _config;
    private SettingsL10nRegistry _settings;
    private Harmony _coreHarmony;
    private string _overridesDir;
    private readonly HashSet<string> _activated = new(StringComparer.OrdinalIgnoreCase);

    public override void Load()
    {
        string configRoot = Path.Combine(Paths.ConfigPath, "ModL10n");
        _overridesDir = Path.Combine(configRoot, "overrides");
        _config = GlobalConfig.LoadOrCreate(Path.Combine(configRoot, "config.json"), Log);

        _coreHarmony = new Harmony(Guid + ".core");
        OfficialData.SetLogger(Log);
        LanguageResolver.Init(_config, _coreHarmony);
        _settings = new SettingsL10nRegistry();
        _settings.EnsurePatched(_coreHarmony);

        // Register built-in adapters and listen for external BepInEx plugins registering via ModL10nRegistry.
        var adapters = new List<IModLocalization>
        {
            new BoostersAdapter(),
        };
        foreach (var ext in ModL10nRegistry.Registered)
            adapters.Add(ext);

        int activeCount = 0;
        foreach (var adapter in adapters)
        {
            if (TryActivate(adapter)) activeCount++;
        }

        ModL10nRegistry.AdapterRegistered += adapter => TryActivate(adapter);

        Log.LogInfo($"{Name} {Version} loaded: {activeCount}/{adapters.Count} adapters active (language={_config.LanguageMode}).");
    }

    private bool TryActivate(IModLocalization adapter)
    {
        if (adapter == null || string.IsNullOrWhiteSpace(adapter.Id)) return false;

        if (_config.IsDisabled(adapter.Id))
        {
            Log.LogInfo($"Adapter [{adapter.Id}] disabled in config; skipped.");
            return false;
        }

        var targetAsm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a =>
            string.Equals(a.GetName().Name, adapter.TargetAssemblyName, StringComparison.OrdinalIgnoreCase));

        if (targetAsm == null) return false;
        if (!_activated.Add(adapter.Id)) return false;

        try
        {
            if (adapter.IsAlreadyLocalized(targetAsm))
            {
                Log.LogInfo($"[{adapter.DisplayName}] already includes built-in localization; adapter standing down.");
                return false;
            }

            string overridePath = Path.Combine(_overridesDir, $"{adapter.Id}.json");
            var catalog = new TranslationCatalog(adapter.Id, _config, overridePath, Log);
            var harmony = new Harmony($"{Guid}.{adapter.Id}");
            var ctx = new ModL10nContext(targetAsm, harmony, Log, _config, catalog, _settings);

            int patches = adapter.Apply(ctx);
            Log.LogInfo($"[{adapter.DisplayName}] localized ({patches} patches active).");
            return true;
        }
        catch (Exception e)
        {
            Log.LogError($"[{adapter.DisplayName}] adapter failed: {e}");
            return false;
        }
    }
}
