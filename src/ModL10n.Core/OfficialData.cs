using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using GameData;
using Localization;

namespace ModL10n.Core;

// Reusable helpers for reading official GTFO GameData and TextDataBlock strings across all 12 game languages.
public static class OfficialData
{
    public static class TextIds
    {
        public const uint Settings = 22;           // "SETTINGS" / "设置" / "設定" / ...
        public const uint Infinite = 165;          // "Infinite" / "无限" / "無限" / ...
        public const uint PlayerBoosters = 484;    // "{0}'s Boosters" / "{0}的强化剂" / ...
        public const uint DropBooster = 495;       // "Drop Booster" / "丢弃强化剂" / ...
        public const uint UsesLeft = 501;          // "[{0} uses left]" / "[还剩{0}次用量]" / ...
        public const uint Boosters = 571;          // "BOOSTERS" / "强化剂" / "強化劑" / ...
        public const uint All = 1206498859;        // "ALL" / "所有" / "全部" / "全て" / "전체" / ...
    }

    // Official vanilla TextDataBlock persistentIDs extracted from GTFO GameData.
    // Used as an instant zero-fail path via Localization.Text.Get(id) across all 12 official languages,
    // while GetBlockSafe<T> handles any custom or newly added GameData blocks dynamically.
    private static readonly Dictionary<uint, (uint Name, uint Pos, uint Neg)> VanillaEffectTextIds = new()
    {
        [5]  = (507, 508, 509),  // Regeneration Cap
        [6]  = (511, 512, 513),  // Regeneration Speed
        [7]  = (515, 516, 517),  // Heal Support
        [8]  = (519, 520, 521),  // Revive Speed
        [9]  = (523, 524, 525),  // Revive Start Health
        [10] = (527, 528, 529),  // Melee Resistance
        [11] = (531, 532, 533),  // Projectile Resistance
        [12] = (535, 536, 537),  // Infection Resistance
        [13] = (539, 0,   0),    // Pistol Damage
        [14] = (541, 0,   0),    // SMG Damage
        [15] = (543, 0,   0),    // DMR Damage
        [16] = (545, 0,   0),    // Assault Rifle Damage
        [17] = (547, 0,   0),    // Carbine Damage
        [18] = (549, 0,   0),    // Auto Pistol Damage
        [19] = (551, 0,   0),    // HEL Damage
        [20] = (553, 0,   0),    // Heavy Assault Damage
        [21] = (555, 0,   0),    // Shotgun Damage
        [22] = (557, 0,   0),    // Revolver Damage
        [23] = (559, 0,   0),    // Sniper Damage
        [24] = (561, 0,   0),    // Burst Cannon Damage
        [25] = (563, 0,   0),    // Machine Gun Damage
        [26] = (585, 586, 587),  // Glue Strength (C-foam efficiency)
        [27] = (589, 590, 591),  // Glue Efficiency (C-foam portion)
        [28] = (593, 594, 595),  // Sentry Gun Speed
        [29] = (601, 602, 603),  // Sentry Gun Damage
        [30] = (597, 598, 599),  // Sentry Gun Long Range Damage
        [31] = (605, 606, 607),  // Sentry Gun Short Range Damage
        [32] = (617, 618, 619),  // Trip Mine Damage
        [33] = (621, 622, 623),  // Scanner Recharge Speed
        [34] = (625, 626, 627),  // Hacking Proficiency
        [35] = (629, 630, 631),  // Computer Processing Speed
        [36] = (633, 634, 635),  // Initial Ammo Standard
        [37] = (637, 638, 639),  // Initial Ammo Special
        [38] = (641, 642, 643),  // Initial Tool Ammo
        [39] = (645, 646, 647),  // Fog Repeller Effect
        [40] = (649, 650, 651),  // Glowstick Effect
        [41] = (653, 654, 655),  // Bioscan Speed
        [42] = (565, 0,   0),    // Machine Pistol Damage
        [43] = (567, 0,   0),    // Rifle Damage
        [44] = (569, 0,   0),    // Burst Rifle Damage
        [45] = (573, 0,   0),    // DoubleTap Rifle Damage
        [46] = (575, 0,   0),    // Bullpup Rifle Damage
        [47] = (579, 0,   0),    // Combat Shotgun Damage
        [48] = (577, 0,   0),    // Choke Mod Shotgun Damage
        [49] = (581, 582, 583),  // Melee Weapon Damage
        [50] = (657, 658, 659),  // Ammo Support (Supply efficiency)
        [52] = (609, 610, 611),  // Standard Weapon Damage
        [53] = (613, 614, 615),  // Special Weapon Damage
        [54] = (581, 582, 583),  // Melee Weapon Damage (alt)
    };

    private static readonly Dictionary<uint, (uint Name, uint Desc)> VanillaConditionTextIds = new()
    {
        [1]  = (674, 675),         // In bioscan
        [2]  = (676, 0),           // Outside bioscan
        [3]  = (677, 0),           // Full health
        [4]  = (678, 0),           // In fog repeller radius
        [5]  = (783, 784),         // Human proximity (near teammate)
        [6]  = (679, 680),         // Last man standing
        [7]  = (785, 786),         // Glowstick proximity
        [8]  = (787, 0),           // Flashlight off
        [9]  = (681, 0),           // Flashlight on
        [10] = (682, 2505919857),  // Close to enemy
        [11] = (683, 3952044459),  // Enemy distance (far from enemy)
        [12] = (684, 0),
        [13] = (685, 0),
        [17] = (685, 0),
        [18] = (686, 0),
        [19] = (687, 0),
        [20] = (689, 0),
        [21] = (690, 0),
        [22] = (688, 0),
        [23] = (691, 0),
        [24] = (692, 693),
        [25] = (694, 0),
        [26] = (695, 696),         // Resource pack equipped
        [27] = (697, 698),         // Hacking tool equipped
        [28] = (699, 700),         // Carry
        [29] = (701, 702),         // Health < 40%
        [30] = (703, 704),         // Health > 50%
    };

    private static ManualLogSource _log;
    private static readonly HashSet<string> _loggedOnce = new();

    public static void SetLogger(ManualLogSource log) => _log = log;

    private static void WarnOnce(string key, string msg)
    {
        if (_loggedOnce.Add(key)) _log?.LogWarning($"[OfficialData] {msg}");
    }

    // Safely invoke GameDataBlockBase<T>.GetBlock(id) in IL2CPP by ensuring T's static ctor runs first,
    // so Il2CppClassPointerStore<T>.NativeClassPtr is guaranteed to be initialized.
    public static T GetBlockSafe<T>(uint id) where T : GameDataBlockBase<T>
    {
        try
        {
            RuntimeHelpers.RunClassConstructor(typeof(T).TypeHandle);
            return GameDataBlockBase<T>.GetBlock(id);
        }
        catch (Exception e)
        {
            WarnOnce($"GetBlock:{typeof(T).Name}", $"GetBlock<{typeof(T).Name}>({id}) failed: {e.GetType().Name}: {e.Message}");
            return null;
        }
    }

    public static string GameText(uint id, string fallback = null)
    {
        if (id == 0) return fallback;
        try
        {
            string s = Text.Get(id);
            if (!string.IsNullOrWhiteSpace(s)) return s.Trim();
        }
        catch (Exception e)
        {
            WarnOnce($"TextGet:{id}", $"Text.Get({id}) failed: {e.Message}");
        }
        return fallback;
    }

    public static string Said(LocalizedText text)
    {
        if (text == null) return null;
        string s = null;
        try
        {
            uint id = text.Id;
            if (id != 0) s = Text.Get(id);
        }
        catch { }
        if (string.IsNullOrWhiteSpace(s))
        {
            try { s = (string)text; }
            catch { s = null; }
        }
        if (string.IsNullOrWhiteSpace(s))
        {
            try { s = text.UntranslatedText; }
            catch { s = null; }
        }
        if (string.IsNullOrWhiteSpace(s))
        {
            try { s = text.ToString(); }
            catch { s = null; }
        }
        if (string.IsNullOrWhiteSpace(s) || s.StartsWith("Localization.", StringComparison.Ordinal)) return null;
        return s.Trim();
    }

    public static string BoosterCategoryName(int category)
    {
        try
        {
            string s = BoosterImplantTemplateDataBlock.GetImplantCategoryPublicName((BoosterImplantCategory)category, false);
            if (!string.IsNullOrWhiteSpace(s)) return s;
        }
        catch { }
        return ((BoosterImplantCategory)category).ToString();
    }

    public static string BoosterEffectName(uint id)
    {
        if (VanillaEffectTextIds.TryGetValue(id, out var tids) && tids.Name != 0)
        {
            string direct = GameText(tids.Name);
            if (direct != null) return direct;
        }
        var block = GetBlockSafe<BoosterImplantEffectDataBlock>(id);
        if (block == null) return null;
        try { return Said(block._PublicName_k__BackingField) ?? Said(block.PublicName); }
        catch (Exception e)
        {
            WarnOnce("EffectName", $"BoosterEffectName({id}) failed: {e.Message}");
            return null;
        }
    }

    public static string BoosterEffectDescription(uint id, bool drawback)
    {
        if (VanillaEffectTextIds.TryGetValue(id, out var tids))
        {
            uint tid = drawback ? (tids.Neg != 0 ? tids.Neg : tids.Pos) : tids.Pos;
            if (tid != 0)
            {
                string direct = GameText(tid);
                if (direct != null) return direct;
            }
        }
        var block = GetBlockSafe<BoosterImplantEffectDataBlock>(id);
        if (block == null) return null;
        try
        {
            if (drawback)
                return Said(block._DescriptionNegative_k__BackingField) ?? Said(block.DescriptionNegative)
                    ?? Said(block._Description_k__BackingField) ?? Said(block.Description);
            return Said(block._Description_k__BackingField) ?? Said(block.Description);
        }
        catch (Exception e)
        {
            WarnOnce("EffectDesc", $"BoosterEffectDescription({id}) failed: {e.Message}");
            return null;
        }
    }

    public static string BoosterConditionName(uint id)
    {
        if (VanillaConditionTextIds.TryGetValue(id, out var tids) && tids.Name != 0)
        {
            string direct = GameText(tids.Name);
            if (direct != null) return direct;
        }
        var block = GetBlockSafe<BoosterImplantConditionDataBlock>(id);
        if (block == null) return null;
        try { return Said(block._PublicName_k__BackingField) ?? Said(block.PublicName); }
        catch (Exception e)
        {
            WarnOnce("CondName", $"BoosterConditionName({id}) failed: {e.Message}");
            return null;
        }
    }

    public static string BoosterConditionDescription(uint id)
    {
        if (VanillaConditionTextIds.TryGetValue(id, out var tids) && tids.Desc != 0)
        {
            string direct = GameText(tids.Desc);
            if (direct != null) return direct;
        }
        var block = GetBlockSafe<BoosterImplantConditionDataBlock>(id);
        if (block == null) return null;
        try { return Said(block._Description_k__BackingField) ?? Said(block.Description); }
        catch (Exception e)
        {
            WarnOnce("CondDesc", $"BoosterConditionDescription({id}) failed: {e.Message}");
            return null;
        }
    }

    public static string ItemPublicName(uint itemId)
    {
        var block = GetBlockSafe<ItemDataBlock>(itemId);
        try { return block != null && !string.IsNullOrWhiteSpace(block.publicName) ? block.publicName.Trim() : null; }
        catch { return null; }
    }
}
