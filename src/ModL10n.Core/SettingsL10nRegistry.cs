using System;
using System.Collections.Generic;
using CellMenu;
using HarmonyLib;

namespace ModL10n.Core;

// Shared registry for localizing GTFO native CM_PageSettings rows added by any mod.
// Installs the 3 game-level Harmony patches once regardless of how many mod adapters are active.
public sealed class SettingsL10nRegistry
{
    private readonly Dictionary<int, Func<string>> _titles = new();
    private readonly Dictionary<int, Func<string>> _tooltips = new();
    private readonly HashSet<eSettingsSubMenuId> _subMenus = new();
    private bool _patched;

    private static SettingsL10nRegistry _instance;

    public void EnsurePatched(Harmony harmony)
    {
        if (_patched || harmony == null) return;
        _instance = this;
        _patched = true;

        var titleMethod = AccessTools.Method(typeof(CellSettingGlobals), nameof(CellSettingGlobals.GetLocalizedSettingTitle));
        if (titleMethod != null)
            harmony.Patch(titleMethod, postfix: new HarmonyMethod(typeof(SettingsL10nRegistry), nameof(TitlePostfix)));

        var tipMethod = AccessTools.Method(typeof(CellSettingGlobals), nameof(CellSettingGlobals.TryGetLocalizedSettingsTooltip));
        if (tipMethod != null)
            harmony.Patch(tipMethod, postfix: new HarmonyMethod(typeof(SettingsL10nRegistry), nameof(TooltipPostfix)));

        var submenuMethod = AccessTools.Method(typeof(CM_PageSettings), nameof(CM_PageSettings.CreateSubmenu));
        if (submenuMethod != null)
            harmony.Patch(submenuMethod, prefix: new HarmonyMethod(typeof(SettingsL10nRegistry), nameof(CreateSubmenuPrefix)) { priority = Priority.Last });
    }

    public void RegisterTitle(int settingId, Func<string> provider, eSettingsSubMenuId? subMenu = null)
    {
        _titles[settingId] = provider;
        if (subMenu.HasValue) _subMenus.Add(subMenu.Value);
    }

    public void RegisterTooltip(int settingId, Func<string> provider)
    {
        _tooltips[settingId] = provider;
    }

    private static void TitlePostfix(eCellSettingID id, ref string __result)
    {
        if (_instance == null) return;
        if (_instance._titles.TryGetValue((int)id, out var provider))
        {
            string val = provider?.Invoke();
            if (!string.IsNullOrEmpty(val)) __result = val;
        }
    }

    private static void TooltipPostfix(eCellSettingID id, ref string tooltip, ref bool __result)
    {
        if (_instance == null) return;
        if (_instance._tooltips.TryGetValue((int)id, out var provider))
        {
            string val = provider?.Invoke();
            if (!string.IsNullOrEmpty(val))
            {
                tooltip = val;
                __result = true;
            }
        }
    }

    private static void CreateSubmenuPrefix(eSettingsSubMenuId subMenuId, Il2CppSystem.Collections.Generic.List<iSettingsFieldData> settingsData)
    {
        if (_instance == null || settingsData == null) return;
        if (_instance._subMenus.Count > 0 && !_instance._subMenus.Contains(subMenuId)) return;
        try
        {
            for (int i = 0; i < settingsData.Count; i++)
            {
                var item = settingsData[i];
                if (item == null || !_instance._titles.TryGetValue((int)item.Id, out var provider)) continue;
                string val = provider?.Invoke();
                if (string.IsNullOrEmpty(val)) continue;
                var data = item.TryCast<SettingsFieldData>();
                if (data != null) data.Title = val;
            }
        }
        catch { }
    }
}
