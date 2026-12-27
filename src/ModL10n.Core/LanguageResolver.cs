using System;
using HarmonyLib;
using Localization;

namespace ModL10n.Core;

public static class LanguageResolver
{
    private static GlobalConfig _config = new();
    private static Language _lastObserved = Language.English;
    private static bool _hooked;

    public static event Action<Language> OnLanguageChanged;

    public static void Init(GlobalConfig config, Harmony harmony)
    {
        _config = config ?? new GlobalConfig();
        _lastObserved = Current;
        if (_hooked || harmony == null) return;
        var m = AccessTools.Method(typeof(Text), nameof(Text.UpdateAllTexts));
        if (m != null)
        {
            harmony.Patch(m, postfix: new HarmonyMethod(typeof(LanguageResolver), nameof(AfterUpdateAllTexts)));
            _hooked = true;
        }
    }

    private static void AfterUpdateAllTexts()
    {
        var cur = Current;
        if (cur == _lastObserved) return;
        _lastObserved = cur;
        try { OnLanguageChanged?.Invoke(cur); }
        catch { }
    }

    public static Language? Parse(string mode)
    {
        if (string.IsNullOrWhiteSpace(mode) || string.Equals(mode, "Auto", StringComparison.OrdinalIgnoreCase))
            return null;
        if (Enum.TryParse<Language>(mode, ignoreCase: true, out var parsed) && Enum.IsDefined(typeof(Language), parsed))
            return parsed;
        return mode.Trim().ToLowerInvariant() switch
        {
            "en" or "en-us" or "en-gb" => Language.English,
            "fr" or "fr-fr" => Language.French,
            "it" or "it-it" => Language.Italian,
            "de" or "de-de" => Language.German,
            "es" or "es-es" => Language.Spanish,
            "ru" or "ru-ru" => Language.Russian,
            "pt" or "pt-br" or "pt_br" => Language.Portuguese_Brazil,
            "pl" or "pl-pl" => Language.Polish,
            "ja" or "jp" or "ja-jp" => Language.Japanese,
            "ko" or "kr" or "ko-kr" => Language.Korean,
            "tw" or "zh-tw" or "zh_tw" or "zh-hant" => Language.Chinese_Traditional,
            "cn" or "zh-cn" or "zh_cn" or "zh-hans" => Language.Chinese_Simplified,
            _ => null,
        };
    }

    public static Language Current => Resolve(null);

    public static Language Resolve(string perModLanguageMode)
    {
        if (Parse(perModLanguageMode) is { } modForced) return modForced;
        if (Parse(_config.LanguageMode) is { } globalForced) return globalForced;
        try { return Text.TextLocalizationService?.CurrentLanguage ?? Language.English; }
        catch { return Language.English; }
    }

    public static bool IsEnglish => Current == Language.English;
    public static bool IsActive => !IsEnglish;
}
