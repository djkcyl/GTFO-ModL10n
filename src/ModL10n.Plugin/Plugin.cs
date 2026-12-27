using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using ModL10n.Core;

namespace ModL10n.Plugin;

[BepInPlugin(Guid, Name, Version)]
// Soft-depend on supported mods so BepInEx loads them before ModL10n when present,
// while still loading cleanly when any of them are absent.
[BepInDependency("mirr.Boosters", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BasePlugin
{
    public const string Guid = "A60.GTFO.ModL10n";
    public const string Name = "GTFO-ModL10n";
    public const string Version = "1.0.1";

    private GlobalConfig _config;
    private SettingsL10nRegistry _settings;
    private Harmony _coreHarmony;
    private string _overridesDir;
    private readonly Dictionary<string, List<IModLocalization>> _pendingByAssembly = new(StringComparer.OrdinalIgnoreCase);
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

        var adapters = DiscoverAdapters();
        var loadedAssemblies = AppDomain.CurrentDomain.GetAssemblies();

        int activeCount = 0;
        foreach (var adapter in adapters)
        {
            if (_config.IsDisabled(adapter.Id))
            {
                Log.LogInfo($"Adapter [{adapter.Id}] disabled in config; skipped.");
                continue;
            }

            var targetAsm = loadedAssemblies.FirstOrDefault(a =>
                string.Equals(a.GetName().Name, adapter.TargetAssemblyName, StringComparison.OrdinalIgnoreCase));

            if (targetAsm != null)
            {
                if (Activate(adapter, targetAsm)) activeCount++;
            }
            else
            {
                if (!_pendingByAssembly.TryGetValue(adapter.TargetAssemblyName, out var list))
                    _pendingByAssembly[adapter.TargetAssemblyName] = list = new List<IModLocalization>();
                list.Add(adapter);
            }
        }

        if (_pendingByAssembly.Count > 0)
            AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoaded;

        Log.LogInfo($"{Name} {Version} loaded: {activeCount}/{adapters.Count} adapters active (language={_config.LanguageMode}, pending={_pendingByAssembly.Values.Sum(l => l.Count)}).");
    }

    private void OnAssemblyLoaded(object sender, AssemblyLoadEventArgs args)
    {
        string name = args?.LoadedAssembly?.GetName()?.Name;
        if (string.IsNullOrEmpty(name)) return;
        if (!_pendingByAssembly.TryGetValue(name, out var list)) return;

        foreach (var adapter in list.ToList())
            Activate(adapter, args.LoadedAssembly);
    }

    private bool Activate(IModLocalization adapter, Assembly targetAsm)
    {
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

    private List<IModLocalization> DiscoverAdapters()
    {
        var result = new List<IModLocalization>();
        var assemblies = new List<Assembly> { typeof(Plugin).Assembly };

        // Also scan optional drop-in external adapter DLLs in <pluginDir>/adapters/*.dll
        try
        {
            string pluginDir = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
            string adaptersDir = !string.IsNullOrEmpty(pluginDir) ? Path.Combine(pluginDir, "adapters") : null;
            if (!string.IsNullOrEmpty(adaptersDir) && Directory.Exists(adaptersDir))
            {
                foreach (string dll in Directory.GetFiles(adaptersDir, "*.dll"))
                {
                    try { assemblies.Add(Assembly.LoadFrom(dll)); }
                    catch (Exception e) { Log.LogWarning($"Failed to load external adapter {Path.GetFileName(dll)}: {e.Message}"); }
                }
            }
        }
        catch (Exception e)
        {
            Log.LogWarning($"External adapter scan error: {e.Message}");
        }

        foreach (var asm in assemblies)
        {
            Type[] types;
            try { types = asm.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray(); }
            catch { continue; }

            foreach (var t in types)
            {
                if (t.IsAbstract || t.IsInterface || !typeof(IModLocalization).IsAssignableFrom(t)) continue;
                try
                {
                    if (Activator.CreateInstance(t) is IModLocalization inst) result.Add(inst);
                }
                catch (Exception e)
                {
                    Log.LogWarning($"Failed to instantiate adapter {t.FullName}: {e.Message}");
                }
            }
        }
        return result;
    }
}
