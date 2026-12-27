using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;

namespace ModL10n.Core;

// Standard contract implemented by every mod localization adapter (built-in or registered via ModL10nRegistry).
public interface IModLocalization
{
    // Unique identifier matching the target BepInEx plugin GUID (e.g. "mirr.Boosters").
    string Id { get; }

    // Human-readable name shown in logs (e.g. "mirr-Boosters").
    string DisplayName { get; }

    // Target assembly simple name to detect in AppDomain (e.g. "Boosters").
    string TargetAssemblyName { get; }

    // Return true if the installed target mod already ships native localization (e.g. Plan B fork).
    bool IsAlreadyLocalized(Assembly targetAssembly);

    // Apply localization hooks/patches and return the number of active patches.
    int Apply(ModL10nContext context);
}

public sealed class ModL10nContext
{
    public Assembly TargetAssembly { get; }
    public Harmony Harmony { get; }
    public ManualLogSource Log { get; }
    public GlobalConfig GlobalConfig { get; }
    public TranslationCatalog Catalog { get; }
    public SettingsL10nRegistry Settings { get; }

    public ModL10nContext(
        Assembly targetAssembly,
        Harmony harmony,
        ManualLogSource log,
        GlobalConfig globalConfig,
        TranslationCatalog catalog,
        SettingsL10nRegistry settings)
    {
        TargetAssembly = targetAssembly;
        Harmony = harmony;
        Log = log;
        GlobalConfig = globalConfig;
        Catalog = catalog;
        Settings = settings;
    }

    public int TryPatch(MethodBase target, Type patchType, string prefixName = null, string postfixName = null, int priority = Priority.Normal)
    {
        if (target == null) return 0;
        try
        {
            var pre = prefixName != null ? new HarmonyMethod(patchType, prefixName) { priority = priority } : null;
            var post = postfixName != null ? new HarmonyMethod(patchType, postfixName) { priority = priority } : null;
            Harmony.Patch(target, prefix: pre, postfix: post);
            return 1;
        }
        catch (Exception e)
        {
            Log?.LogWarning($"[{Catalog.ModId}] patch {target.DeclaringType?.FullName}.{target.Name} failed: {e.Message}");
            return 0;
        }
    }
}

// Standard BepInEx-friendly registry for standalone external adapter plugins.
// External plugins depend on "A60.GTFO.ModL10n" and call ModL10nRegistry.Register(adapter)
// inside their own BasePlugin.Load().
public static class ModL10nRegistry
{
    private static readonly List<IModLocalization> _adapters = new();
    private static readonly HashSet<string> _ids = new(StringComparer.OrdinalIgnoreCase);

    public static event Action<IModLocalization> AdapterRegistered;

    public static IReadOnlyList<IModLocalization> Registered => _adapters;

    public static void Register(IModLocalization adapter)
    {
        if (adapter == null || string.IsNullOrWhiteSpace(adapter.Id)) return;
        if (!_ids.Add(adapter.Id)) return;
        _adapters.Add(adapter);
        AdapterRegistered?.Invoke(adapter);
    }
}
