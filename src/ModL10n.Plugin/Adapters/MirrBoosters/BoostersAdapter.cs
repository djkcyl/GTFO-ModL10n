using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using CellMenu;
using HarmonyLib;
using InControl;
using Localization;
using ModL10n.Core;
using TMPro;

namespace ModL10n.Plugin.Adapters.MirrBoosters;

// Localization adapter for mirr-Boosters (supports both Thunderstore v0.6.x and upstream v0.7.x).
public sealed class BoostersAdapter : IModLocalization
{
    public string Id => "mirr.Boosters";
    public string DisplayName => "mirr-Boosters";
    public string TargetAssemblyName => "Boosters";

    private static ModL10nContext _ctx;
    private static Assembly _asm;
    private static TranslationCatalog _cat;

    // v0.6.x reflection handles
    private static FieldInfo _v06OrgHead, _v06OrgFor, _v06OrgPad, _v06OrgCat;
    private static FieldInfo _v06SomeoneName, _v06RowArtDropText;
    private static MethodInfo _v06OrgFace;

    // v0.7.x reflection handles
    private static FieldInfo _v07PartKind, _v07PartValue, _v07PartName, _v07PartRich, _v07PartPlain, _v07PartAbout;
    private static FieldInfo _v07ToldCurrent, _v07ShelfUnlocked;
    private static FieldInfo _v07TabsPage, _v07HeadingText, _v07RowDropText, _v07OrgCategory, _v07OrgBoosters;
    private static PropertyInfo _v07LabelTextProp, _v07ControlsPad, _v07SettingsAllOn;
    private static MethodInfo _v07ControlsFace;
    private static Language _v07LastLang;

    // Shared reflection handles
    private static FieldInfo _modsTabPage;
    private static MethodInfo _modsTabWindow;

    private static readonly Regex PageRegex = new(@"PAGE\s+(\d+)/(\d+)", RegexOptions.Compiled);
    private static readonly Regex UsesRegex = new(@"(\d+)\s+uses?\b", RegexOptions.Compiled);
    private static bool _v06SampleLogged;

    public bool IsAlreadyLocalized(Assembly targetAssembly)
    {
        var nativeL10n = targetAssembly.GetType("Boosters.L10n");
        return nativeL10n?.GetField("NativeLocalization", AccessTools.all)?.GetValue(null) is true;
    }

    public int Apply(ModL10nContext context)
    {
        _ctx = context;
        _asm = context.TargetAssembly;
        _cat = context.Catalog;
        _cat.LoadEmbeddedJson(typeof(BoostersAdapter).Assembly, "mirr.Boosters.locales.json");

        bool isV07 = _asm.GetType("Boosters.Tabs") != null;
        int n = 0;

        RegisterSettings();
        n += PatchCommon();
        n += isV07 ? PatchV07() : PatchV06();

        LanguageResolver.OnLanguageChanged += _ => InvalidateV07Shelf();
        return n;
    }

    // ---- Helpers reading Official GTFO GameData + TranslationCatalog ----

    private static bool Active => _cat != null && _cat.IsActive;
    private static string Header => _cat.Get("Header", OfficialData.GameText(OfficialData.TextIds.Boosters, "BOOSTERS"));
    private static string AllLabel => _cat.Get("All", OfficialData.GameText(OfficialData.TextIds.All, "ALL"));

    private static string HeaderFor(string name)
    {
        if (!Active) return $"BOOSTERS: {name.ToUpperInvariant()}";
        string fmt = OfficialData.GameText(OfficialData.TextIds.PlayerBoosters);
        if (!string.IsNullOrWhiteSpace(fmt) && fmt.Contains("{0}"))
        {
            try { return string.Format(fmt, name); }
            catch { }
        }
        return $"{Header}: {name}";
    }

    private static string EffectName(uint id)
    {
        if (_cat.GetIdOverride("Effect", id) is { } custom) return custom;
        return _cat.UseOfficialGameData ? OfficialData.BoosterEffectName(id) : null;
    }

    private static string EffectAbout(uint id, bool drawback) =>
        _cat.UseOfficialGameData ? OfficialData.BoosterEffectDescription(id, drawback) : null;

    private static string ConditionName(uint id)
    {
        if (_cat.GetIdOverride("Condition", id) is { } custom) return custom;
        return _cat.UseOfficialGameData ? OfficialData.BoosterConditionName(id) : null;
    }

    private static string ConditionAbout(uint id) =>
        _cat.UseOfficialGameData ? OfficialData.BoosterConditionDescription(id) : null;

    private static string EffectNote(uint id) => id switch
    {
        30 => _cat.Get("Note30"),
        31 => _cat.Get("Note31"),
        _ => null,
    };

    private static string UsesUnit(int uses) => _cat.Get(uses == 1 ? "UseSingular" : "UsePlural");

    private static string EmptyText(string kind, string category, string whiteHex, string softHex)
    {
        string catWord = _cat.IsEnglish ? category.ToLowerInvariant() : category;
        switch (kind)
        {
            case "nofavs":
                return $"<color={whiteHex}>{_cat.Format("NothingNoFavs1", catWord)}</color>\n" +
                       $"<color={softHex}>{_cat.Format("NothingNoFavs2", AllLabel)}</color>";
            case "unlocked":
                return $"<color={whiteHex}>{_cat.Format("NothingEmptyUnlocked", catWord)}</color>";
            default:
                string tabName = _cat.GetOption("ModsTabName", "MIRR'S MODS");
                string settingsWord = _cat.IsEnglish ? "Settings" : OfficialData.GameText(OfficialData.TextIds.Settings, "Settings");
                return $"<color={whiteHex}>{_cat.Format("NothingEmptyOwn1", catWord)}</color>\n" +
                       $"<color={softHex}>{_cat.Format("NothingEmptyOwn2", settingsWord, tabName, Header)}</color>";
        }
    }

    // ---- Shared: Settings registry, vanilla lists, ModsTab ----

    private static void RegisterSettings()
    {
        const eSettingsSubMenuId mirrTab = (eSettingsSubMenuId)98000;
        _ctx.Settings.RegisterTitle(98601, () => Active ? Header : null, mirrTab);
        _ctx.Settings.RegisterTitle(98602, () => Active ? _cat.Get("SwInfiniteTitle") : null, mirrTab);
        _ctx.Settings.RegisterTitle(98603, () => Active ? _cat.Get("SwPerfectTitle") : null, mirrTab);
        _ctx.Settings.RegisterTitle(98604, () => Active ? _cat.Get("SwAllTitle") : null, mirrTab);

        _ctx.Settings.RegisterTooltip(98602, () => Active ? _cat.Get("SwInfiniteHelp") : null);
        _ctx.Settings.RegisterTooltip(98603, () => Active ? _cat.Get("SwPerfectHelp") : null);
        _ctx.Settings.RegisterTooltip(98604, () => Active ? _cat.Get("SwAllHelp") : null);
    }

    private static int PatchCommon()
    {
        int n = 0;
        n += _ctx.TryPatch(AccessTools.Method(typeof(CM_BoosterImplantSlotItem), nameof(CM_BoosterImplantSlotItem.LoadData), new[] { typeof(BoosterImplant), typeof(bool) }),
            typeof(BoostersAdapter), postfixName: nameof(ListsEntryPostfix), priority: Priority.Last);
        n += _ctx.TryPatch(AccessTools.Method(typeof(CM_PlayerLobbyBar), nameof(CM_PlayerLobbyBar.RefreshBoosterImplantInfo)),
            typeof(BoostersAdapter), postfixName: nameof(ListsDetailsPostfix), priority: Priority.Last);

        var listsType = _asm.GetType("Boosters.Lists");
        if (listsType != null)
        {
            var btnType = listsType.GetNestedType("Button", AccessTools.all) ?? listsType.GetNestedType("SecondButton", AccessTools.all);
            n += _ctx.TryPatch(btnType?.GetMethod("Prefix", AccessTools.all), typeof(BoostersAdapter), postfixName: nameof(ListsButtonPostfix));
        }

        var modsTabType = _asm.GetType("MirrMods.ModsTab");
        if (modsTabType != null)
        {
            _modsTabPage = modsTabType.GetField("_page", AccessTools.all);
            _modsTabWindow = modsTabType.GetMethod("Window", AccessTools.all);
            n += _ctx.TryPatch(modsTabType.GetMethod("Named", AccessTools.all), typeof(BoostersAdapter), postfixName: nameof(ModsTabNamedPostfix));
        }

        return n;
    }

    private static void ListsEntryPostfix(CM_BoosterImplantSlotItem __instance)
    {
        if (!Active || __instance == null) return;
        var t = __instance.m_usesText;
        if (t != null && t.text == "[unlimited uses]") t.text = _cat.Get("Unlimited");
    }

    private static void ListsDetailsPostfix(CM_PlayerLobbyBar __instance)
    {
        if (!Active || __instance == null) return;
        var box = __instance.m_popupScrollWindow?.InfoBox?.TryCast<CM_ScrollWindowBoosterInfoBox>();
        var t = box?.m_useCountText;
        if (t != null && t.text != null && t.text.Contains("[unlimited uses]"))
            t.text = t.text.Replace("[unlimited uses]", _cat.Get("Unlimited"));
    }

    private static void ListsButtonPostfix(ref string __0)
    {
        if (!Active || string.IsNullOrEmpty(__0)) return;
        if (__0 == "Remove Favourite") __0 = _cat.Get("RemoveFavourite");
        else if (__0 == "Add to Favourites") __0 = _cat.Get("AddFavourite");
    }

    private static void ModsTabNamedPostfix()
    {
        string custom = _cat.GetOption("ModsTabName");
        if (string.IsNullOrEmpty(custom) || string.Equals(custom, "MIRR'S MODS", StringComparison.Ordinal)) return;
        try
        {
            var page = _modsTabPage?.GetValue(null) as CM_PageSettings;
            var window = _modsTabWindow?.Invoke(null, null) as CM_ScrollWindow;
            if (page == null || window == null) return;
            window.SetText(custom);
            foreach (var item in page.GetComponentsInChildren<CM_Item>(true))
            {
                if (item.gameObject.name == "MirrModsTab" && item.TryCast<CM_ScrollWindow>() == null)
                {
                    item.SetText(custom);
                    break;
                }
            }
        }
        catch { }
    }

    // =========================================================================
    // v0.6.x PATCHES (Thunderstore mirr-Boosters 0.6.5)
    // =========================================================================

    private static int PatchV06()
    {
        int n = 0;
        var words = _asm.GetType("Boosters.Words");
        var org = _asm.GetType("Boosters.Organizer");

        if (words != null)
        {
            n += _ctx.TryPatch(words.GetMethod("Effect", AccessTools.all), typeof(BoostersAdapter), prefixName: nameof(V06_WordsEffectPrefix));
            n += _ctx.TryPatch(words.GetMethod("Condition", AccessTools.all), typeof(BoostersAdapter), prefixName: nameof(V06_WordsConditionPrefix));
            n += _ctx.TryPatch(words.GetMethod("Parts", AccessTools.all), typeof(BoostersAdapter), postfixName: nameof(V06_WordsPartsPostfix));
            n += _ctx.TryPatch(words.GetMethod("AboutGame", AccessTools.all), typeof(BoostersAdapter), prefixName: nameof(V06_WordsAboutGamePrefix));
            n += _ctx.TryPatch(words.GetMethod("AboutCondition", AccessTools.all), typeof(BoostersAdapter), prefixName: nameof(V06_WordsAboutConditionPrefix));
            n += _ctx.TryPatch(words.GetMethod("AboutEffect", AccessTools.all), typeof(BoostersAdapter), prefixName: nameof(V06_WordsAboutEffectPrefix));
        }

        if (org != null)
        {
            _v06OrgHead = org.GetField("_head", AccessTools.all);
            _v06OrgFor = org.GetField("_for", AccessTools.all);
            _v06OrgPad = org.GetField("_pad", AccessTools.all);
            _v06OrgCat = org.GetField("_category", AccessTools.all);
            _v06OrgFace = org.GetMethod("Face", AccessTools.all);
            _v06SomeoneName = org.GetNestedType("Someone", AccessTools.all)?.GetField("Name", AccessTools.all);
            _v06RowArtDropText = org.GetNestedType("RowArt", AccessTools.all)?.GetField("DropText", AccessTools.all);

            n += _ctx.TryPatch(org.GetMethod("Open", AccessTools.all), typeof(BoostersAdapter), postfixName: nameof(V06_OrgOpenPostfix));
            n += _ctx.TryPatch(org.GetMethod("Tab", AccessTools.all), typeof(BoostersAdapter), prefixName: nameof(V06_OrgTabPrefix));
            n += _ctx.TryPatch(org.GetMethod("Text", AccessTools.all), typeof(BoostersAdapter), prefixName: nameof(V06_OrgTextPrefix));
            n += _ctx.TryPatch(org.GetMethod("Measure", AccessTools.all), typeof(BoostersAdapter), prefixName: nameof(V06_OrgMeasurePrefix));
            n += _ctx.TryPatch(org.GetMethod("KeysText", AccessTools.all), typeof(BoostersAdapter), postfixName: nameof(V06_OrgKeysTextPostfix));
            n += _ctx.TryPatch(org.GetMethod("Paint", AccessTools.all), typeof(BoostersAdapter), postfixName: nameof(V06_OrgPaintPostfix));
        }

        return n;
    }

    private static bool V06_WordsEffectPrefix(uint id, ref string __result)
    {
        if (!Active) return true;
        string official = EffectName(id);
        if (!_v06SampleLogged)
        {
            _v06SampleLogged = true;
            _ctx?.Log?.LogInfo($"[mirr-Boosters] effect sample id={id} -> {official ?? "<null>"} (lang={_cat.CurrentLanguage})");
        }
        if (official == null) return true;
        __result = official;
        return false;
    }

    private static bool V06_WordsConditionPrefix(uint id, ref string __result)
    {
        if (!Active) return true;
        string official = ConditionName(id);
        if (official == null) return true;
        __result = official;
        return false;
    }

    private static void V06_WordsPartsPostfix(object __result)
    {
        if (!Active || __result is not IList list || list.Count == 0) return;
        try
        {
            Type tupleType = list[0]?.GetType();
            if (tupleType == null) return;
            var f1 = tupleType.GetField("Item1");
            var f2 = tupleType.GetField("Item2");
            var f3 = tupleType.GetField("Item3");
            if (f1 == null || f2 == null || f3 == null) return;

            const string note30En = "Never counts: the game takes a sentry's bullets as 0 m away (the shotgun sentry's pellets as their real distance), and the far range is 999 m.";
            const string note31En = "Counts at any distance for the burst, HEL auto and sniper sentries: the game takes their bullets as 0 m away, within the near range of 0 m. Not for the shotgun sentry: its pellets count their real distance.";

            for (int i = 0; i < list.Count; i++)
            {
                object item = list[i];
                if (item == null) continue;
                int kind = Convert.ToInt32(f2.GetValue(item));
                string rich = f1.GetValue(item) as string;
                string about = f3.GetValue(item) as string;
                bool changed = false;

                if (kind == 2 && rich != null && rich.Contains(">when "))
                {
                    rich = rich.Replace(">when ", ">");
                    changed = true;
                }
                if (about != null)
                {
                    if (about.Contains(note30En) && EffectNote(30) is { } n30) { about = about.Replace(note30En, n30); changed = true; }
                    else if (about.Contains(note31En) && EffectNote(31) is { } n31) { about = about.Replace(note31En, n31); changed = true; }
                }
                if (changed) list[i] = Activator.CreateInstance(tupleType, rich, f2.GetValue(item), about);
            }
        }
        catch { }
    }

    private static bool V06_WordsAboutGamePrefix(uint id, bool drawback, ref string __result)
    {
        if (!Active) return true;
        string official = EffectAbout(id, drawback);
        if (official == null) return true;
        __result = official;
        return false;
    }

    private static bool V06_WordsAboutConditionPrefix(uint id, ref string __result)
    {
        if (!Active) return true;
        string official = ConditionAbout(id);
        if (official == null) return true;
        __result = official;
        return false;
    }

    private static bool V06_WordsAboutEffectPrefix(uint id, bool drawback, ref string __result)
    {
        if (!Active) return true;
        string about = EffectAbout(id, drawback);
        if (about == null) return true;
        string note = EffectNote(id);
        __result = note != null ? $"{about}\n<color=#E4E8EC>{note}</color>" : about;
        return false;
    }

    private static void V06_OrgOpenPostfix(bool __result)
    {
        if (!__result || !Active) return;
        try
        {
            var head = _v06OrgHead?.GetValue(null) as TextMeshPro;
            if (head == null) return;
            object who = _v06OrgFor?.GetValue(null);
            string name = who != null ? _v06SomeoneName?.GetValue(who) as string : null;
            head.text = string.IsNullOrWhiteSpace(name) ? Header : HeaderFor(name);
        }
        catch { }
    }

    private static void V06_OrgTabPrefix(ref Func<string> label, string name)
    {
        if (label == null) return;
        if (name == "favourites")
        {
            var orig = label;
            label = () => Active ? orig().Replace("FAVOURITES", _cat.Get("Favourites")) : orig();
        }
        else if (name == "all")
        {
            var orig = label;
            label = () => Active ? orig().Replace("ALL", AllLabel) : orig();
        }
    }

    private static string ReplaceTailTokens(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        if (s.Contains(">NEW<")) s = s.Replace(">NEW<", $">{_cat.Get("NewTag")}<");
        if (s.Contains(" use"))
            s = UsesRegex.Replace(s, m => $"{m.Groups[1].Value} {UsesUnit(int.Parse(m.Groups[1].Value))}");
        return s;
    }

    private static void V06_OrgMeasurePrefix(ref string rich)
    {
        if (!Active || string.IsNullOrEmpty(rich)) return;
        rich = ReplaceTailTokens(rich);
    }

    private static void V06_OrgTextPrefix(ref string text, string name)
    {
        if (!Active || string.IsNullOrEmpty(text)) return;
        switch (name)
        {
            case "page":
                text = PageRegex.Replace(text, m => _cat.Format("PageFormat", int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)));
                break;
            case "heading":
                if (text.Contains("  (more)")) text = text.Replace("  (more)", _cat.Get("More"));
                break;
            case "row tail":
                text = ReplaceTailTokens(text);
                break;
            case "keys":
                if (text.Contains("Click a booster:") || text.Contains("on a booster:"))
                    V06_OrgKeysTextPostfix(ref text);
                break;
            case "empty":
                int cat = _v06OrgCat != null ? Convert.ToInt32(_v06OrgCat.GetValue(null)) : 0;
                string catName = OfficialData.BoosterCategoryName(cat);
                if (text.Contains("No favourites among"))
                    text = EmptyText("nofavs", catName, "#FFFFFF", "#AEB5BD");
                else if (text.Contains("You have no "))
                    text = EmptyText("own", catName, "#FFFFFF", "#AEB5BD");
                else
                    text = EmptyText("unlocked", catName, "#FFFFFF", "#AEB5BD");
                break;
        }
    }

    private static void V06_OrgKeysTextPostfix(ref string __result)
    {
        if (!Active) return;
        try
        {
            bool pad = _v06OrgPad != null && (bool)_v06OrgPad.GetValue(null);
            if (!pad)
            {
                __result = $"<color=#8A9099>{_cat.Get("MouseKeys")}</color>";
                return;
            }
            string Face(InputControlType c, string fallback) =>
                _v06OrgFace?.Invoke(null, new object[] { c }) as string ?? fallback;
            __result = $"<color=#8A9099>{_cat.Format("PadKeysFormat", Face(InputControlType.Action1, "A"), Face(InputControlType.Action4, "Y"), Face(InputControlType.Action3, "X"), Face(InputControlType.Action2, "B"))}</color>";
        }
        catch { }
    }

    private static void V06_OrgPaintPostfix(object r)
    {
        if (!Active || r == null) return;
        try
        {
            var dropText = _v06RowArtDropText?.GetValue(r) as TextMeshPro;
            if (dropText == null || string.IsNullOrEmpty(dropText.text)) return;
            if (dropText.text.Contains(">CONFIRM<"))
                dropText.text = dropText.text.Replace(">CONFIRM<", $">{_cat.Get("Confirm")}<");
            else if (dropText.text.Contains(">DROP<"))
                dropText.text = dropText.text.Replace(">DROP<", $">{_cat.Get("Drop")}<");
        }
        catch { }
    }

    // =========================================================================
    // v0.7.x PATCHES (upstream mirr-Boosters 0.7.x)
    // =========================================================================

    private static int PatchV07()
    {
        int n = 0;
        var words = _asm.GetType("Boosters.Words");
        var shelf = _asm.GetType("Boosters.Shelf");
        var org = _asm.GetType("Boosters.Organizer");
        var tabs = _asm.GetType("Boosters.Tabs");
        var heading = _asm.GetType("Boosters.Heading");
        var row = _asm.GetType("Boosters.Row");
        var controls = _asm.GetType("Boosters.Controls");
        var settingsMenu = _asm.GetType("Boosters.SettingsMenu");
        var settings = _asm.GetType("Boosters.Settings");
        var labelType = _asm.GetType("Boosters.Label");

        var partType = _asm.GetType("Boosters.Part");
        if (partType != null)
        {
            _v07PartKind = partType.GetField("Kind", AccessTools.all);
            _v07PartValue = partType.GetField("Value", AccessTools.all);
            _v07PartName = partType.GetField("Name", AccessTools.all);
            _v07PartRich = partType.GetField("Rich", AccessTools.all);
            _v07PartPlain = partType.GetField("Plain", AccessTools.all);
            _v07PartAbout = partType.GetField("About", AccessTools.all);
        }

        _v07LabelTextProp = labelType?.GetProperty("Text", AccessTools.all);

        if (words != null)
        {
            n += _ctx.TryPatch(words.GetMethod("NameOf", AccessTools.all), typeof(BoostersAdapter), prefixName: nameof(V07_WordsNameOfPrefix));
            n += _ctx.TryPatch(words.GetMethod("About", AccessTools.all), typeof(BoostersAdapter), prefixName: nameof(V07_WordsAboutPrefix));
            n += _ctx.TryPatch(words.GetMethod("Condition", AccessTools.all), typeof(BoostersAdapter), postfixName: nameof(V07_WordsConditionPostfix));

            var toldIter = words.GetNestedTypes(AccessTools.all).FirstOrDefault(t => t.Name.StartsWith("<Told>d__", StringComparison.Ordinal));
            if (toldIter != null)
            {
                _v07ToldCurrent = toldIter.GetField("<>2__current", AccessTools.all);
                n += _ctx.TryPatch(toldIter.GetMethod("MoveNext", AccessTools.all), typeof(BoostersAdapter), postfixName: nameof(V07_WordsToldMoveNextPostfix));
            }
        }

        if (shelf != null)
        {
            _v07ShelfUnlocked = shelf.GetField("Unlocked", AccessTools.all);
            n += _ctx.TryPatch(shelf.GetMethod("Of", AccessTools.all), typeof(BoostersAdapter), prefixName: nameof(V07_ShelfOfPrefix));
        }

        if (org != null)
        {
            _v07OrgCategory = org.GetField("_category", AccessTools.all);
            _v07OrgBoosters = org.GetField("_boosters", AccessTools.all);
            n += _ctx.TryPatch(org.GetMethod("ShowPopup", AccessTools.all), typeof(BoostersAdapter), prefixName: nameof(V07_OrgShowPopupPrefix));
            n += _ctx.TryPatch(org.GetMethod("Nothing", AccessTools.all), typeof(BoostersAdapter), postfixName: nameof(V07_OrgNothingPostfix));
        }

        if (tabs != null)
        {
            _v07TabsPage = tabs.GetField("_page", AccessTools.all);
            var tabInner = tabs.GetNestedType("Tab", AccessTools.all);
            n += _ctx.TryPatch(tabInner?.GetMethod("Show", AccessTools.all), typeof(BoostersAdapter), prefixName: nameof(V07_TabShowPrefix));
            n += _ctx.TryPatch(tabs.GetMethod("Show", AccessTools.all), typeof(BoostersAdapter), postfixName: nameof(V07_TabsShowPostfix));
        }

        if (heading != null)
        {
            _v07HeadingText = heading.GetField("_text", AccessTools.all);
            n += _ctx.TryPatch(heading.GetMethod("Show", AccessTools.all), typeof(BoostersAdapter), postfixName: nameof(V07_HeadingShowPostfix));
        }

        if (row != null)
        {
            _v07RowDropText = row.GetField("_dropText", AccessTools.all);
            n += _ctx.TryPatch(row.GetMethod("Paint", AccessTools.all), typeof(BoostersAdapter), postfixName: nameof(V07_RowPaintPostfix));
        }

        if (controls != null)
        {
            _v07ControlsPad = controls.GetProperty("Pad", AccessTools.all);
            _v07ControlsFace = controls.GetMethod("Face", AccessTools.all);
            n += _ctx.TryPatch(controls.GetProperty("Keys", AccessTools.all)?.GetGetMethod(true), typeof(BoostersAdapter), postfixName: nameof(V07_ControlsKeysPostfix));
        }

        if (settingsMenu != null)
            n += _ctx.TryPatch(settingsMenu.GetMethod("Tip", AccessTools.all), typeof(BoostersAdapter), postfixName: nameof(V07_SettingsTipPostfix));

        if (settings != null)
            _v07SettingsAllOn = settings.GetField("All", AccessTools.all)?.FieldType.GetProperty("On", AccessTools.all);

        return n;
    }

    private static void InvalidateV07Shelf()
    {
        if (_v07ShelfUnlocked?.GetValue(null) is Array arr) Array.Clear(arr, 0, arr.Length);
    }

    private static bool V07_WordsNameOfPrefix(uint id, ref string __result)
    {
        if (!Active) return true;
        string official = EffectName(id);
        if (official == null) return true;
        __result = official;
        return false;
    }

    private static bool V07_WordsAboutPrefix(uint id, bool drawback, ref string __result)
    {
        if (!Active) return true;
        string about = EffectAbout(id, drawback);
        if (about == null) return true;
        string note = EffectNote(id);
        __result = note != null ? $"{about}\n<color=#B39D94>{note}</color>" : about;
        return false;
    }

    private static void V07_WordsConditionPostfix(uint id, object __result)
    {
        if (!Active || __result == null) return;
        try
        {
            string name = ConditionName(id);
            string about = ConditionAbout(id);
            if (name != null)
            {
                _v07PartName?.SetValue(__result, name);
                _v07PartRich?.SetValue(__result, $"<color=#9D5406>{name}</color>");
                _v07PartPlain?.SetValue(__result, name);
            }
            if (about != null) _v07PartAbout?.SetValue(__result, about);
        }
        catch { }
    }

    private static void V07_WordsToldMoveNextPostfix(object __instance, bool __result)
    {
        if (!__result || !Active || __instance == null || _v07ToldCurrent == null) return;
        try
        {
            object part = _v07ToldCurrent.GetValue(__instance);
            if (part == null) return;
            int kind = Convert.ToInt32(_v07PartKind.GetValue(part));
            if (kind == 3)
            {
                string val = _v07PartValue.GetValue(part) as string ?? "1";
                int.TryParse(val, out int uses);
                string unit = UsesUnit(uses);
                _v07PartName.SetValue(part, unit);
                _v07PartRich.SetValue(part, $"<color=#28292C>{val} {unit}</color>");
            }
            else if (kind == 4)
            {
                string tag = _cat.Get("NewTag");
                _v07PartName.SetValue(part, tag);
                _v07PartRich.SetValue(part, $"<color=#B99E0D>{tag}</color>");
            }
        }
        catch { }
    }

    private static void V07_ShelfOfPrefix()
    {
        var cur = _cat.CurrentLanguage;
        if (cur == _v07LastLang) return;
        _v07LastLang = cur;
        InvalidateV07Shelf();
    }

    private static void V07_OrgShowPopupPrefix(ref string header)
    {
        if (!Active || string.IsNullOrEmpty(header)) return;
        if (header == "BOOSTERS") header = Header;
        else if (header.StartsWith("BOOSTERS: ", StringComparison.Ordinal))
            header = HeaderFor(header["BOOSTERS: ".Length..]);
    }

    private static void V07_OrgNothingPostfix(object __instance, ref string __result)
    {
        if (!Active || __instance == null) return;
        try
        {
            int cat = Convert.ToInt32(_v07OrgCategory.GetValue(__instance));
            string catName = OfficialData.BoosterCategoryName(cat);
            var boosters = _v07OrgBoosters.GetValue(__instance) as Array;
            if (boosters != null && boosters.Length > 0)
            {
                __result = EmptyText("nofavs", catName, "#B39D94", "#504D50");
                return;
            }
            bool allOn = false;
            var settingsType = _asm.GetType("Boosters.Settings");
            object allSwitch = settingsType?.GetField("All", AccessTools.all)?.GetValue(null);
            if (allSwitch != null && _v07SettingsAllOn != null) allOn = (bool)_v07SettingsAllOn.GetValue(allSwitch);
            __result = EmptyText(allOn ? "unlocked" : "own", catName, "#B39D94", "#504D50");
        }
        catch { }
    }

    private static void V07_TabShowPrefix(ref string words)
    {
        if (!Active || string.IsNullOrEmpty(words)) return;
        if (words.StartsWith("FAVOURITES", StringComparison.Ordinal))
            words = _cat.Get("Favourites") + words["FAVOURITES".Length..];
        else if (words.StartsWith("ALL", StringComparison.Ordinal))
            words = AllLabel + words["ALL".Length..];
    }

    private static void V07_TabsShowPostfix(object __instance, int page, int pages)
    {
        if (!Active || __instance == null || pages <= 1) return;
        try
        {
            object pageLabel = _v07TabsPage?.GetValue(__instance);
            if (pageLabel != null)
                _v07LabelTextProp?.SetValue(pageLabel, $"<color=#504D50>{_cat.Format("PageFormat", page + 1, pages)}</color>");
        }
        catch { }
    }

    private static void V07_HeadingShowPostfix(object __instance)
    {
        if (!Active || __instance == null) return;
        try
        {
            object label = _v07HeadingText?.GetValue(__instance);
            string cur = label?.GetType().GetField("_words", AccessTools.all)?.GetValue(label) as string;
            if (cur != null && cur.Contains("  (more)"))
                _v07LabelTextProp?.SetValue(label, cur.Replace("  (more)", _cat.Get("More")));
        }
        catch { }
    }

    private static void V07_RowPaintPostfix(object __instance)
    {
        if (!Active || __instance == null) return;
        try
        {
            object label = _v07RowDropText?.GetValue(__instance);
            string cur = label?.GetType().GetField("_words", AccessTools.all)?.GetValue(label) as string;
            if (cur == null) return;
            if (cur.Contains(">CONFIRM<"))
                _v07LabelTextProp?.SetValue(label, cur.Replace(">CONFIRM<", $">{_cat.Get("Confirm")}<"));
            else if (cur.Contains(">DROP<"))
                _v07LabelTextProp?.SetValue(label, cur.Replace(">DROP<", $">{_cat.Get("Drop")}<"));
        }
        catch { }
    }

    private static void V07_ControlsKeysPostfix(ref string __result)
    {
        if (!Active) return;
        try
        {
            bool pad = _v07ControlsPad != null && (bool)_v07ControlsPad.GetValue(null);
            if (!pad)
            {
                __result = $"<color=#28292C>{_cat.Get("MouseKeys")}</color>";
                return;
            }
            string Face(InputControlType c, string fallback) =>
                _v07ControlsFace?.Invoke(null, new object[] { c }) as string ?? fallback;
            __result = $"<color=#28292C>{_cat.Format("PadKeysFormat", Face(InputControlType.Action1, "A"), Face(InputControlType.Action4, "Y"), Face(InputControlType.Action3, "X"), Face(InputControlType.Action2, "B"))}</color>";
        }
        catch { }
    }

    private static void V07_SettingsTipPostfix(eCellSettingID id, ref string __result)
    {
        if (!Active) return;
        string tip = (int)id switch
        {
            98602 => _cat.Get("SwInfiniteHelp"),
            98603 => _cat.Get("SwPerfectHelp"),
            98604 => _cat.Get("SwAllHelp"),
            _ => null,
        };
        if (!string.IsNullOrEmpty(tip)) __result = tip;
    }
}
