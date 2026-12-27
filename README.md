# GTFO-ModL10n

Universal multi-mod localization framework for **GTFO** (BepInEx 6 IL2CPP) — automatically adapts supported mods to all **12 official languages in GTFO**, prioritizing official in-game `GameData` / `TextDataBlock` translations.

面向 **GTFO** 的通用多 Mod 全语言本地化框架——自动跟随游戏内全部 **12 种官方语言**，优先直读游戏原版 `GameData` / `TextDataBlock` 官方译文，无需修改原版 Mod 文件。

---

## Features / 核心特性

- **All 12 official GTFO languages / 支持全部 12 种官方语言**:
  English, Simplified Chinese (简体中文), Traditional Chinese (繁體中文), Japanese (日本語), Korean (한국어), Russian (Русский), French (Français), German (Deutsch), Spanish (Español), Italian (Italiano), Brazilian Portuguese (Português do Brasil), Polish (Polski).
- **Official translations first / 优先官方译文**: Reads official `TextDataBlock` and `GameData` entries at runtime (including booster effects, conditions, descriptions, headers, and categories) so terminology matches vanilla GTFO.
- **Non-invasive & modular / 非侵入式模块化设计**: Soft-depends on supported mods; unused adapters are skipped with zero overhead, and adapters automatically stand down if a mod already ships native localization.
- **Hot-reloadable overrides / 支持外部 JSON 热重载覆盖**: Customize any UI text, per-ID term, or per-mod language in `BepInEx/config/ModL10n/` without recompiling.
- **Extensible adapter architecture / 易于扩展新 Mod**: Supports both built-in adapters (`src/ModL10n.Plugin/Adapters/`) and standalone BepInEx adapter plugins via `ModL10nRegistry.Register(...)`.

---

## Supported Mods / 已支持 Mod

| Mod | Versions | Notes |
| :--- | :--- | :--- |
| **mirr-Boosters** (`mirr.Boosters`) | `v0.6.x` & `v0.7.x` | Custom booster page, official effect & condition names/descriptions, sentry range notes, vanilla list fallback, and `MIRR'S MODS` settings rows. Auto-yields if native localization is present. |

More mods will be added as adapters over time. Contributions and adapter PRs are welcome!

---

## Configuration / 配置文件

Generated automatically on first launch under `BepInEx/config/ModL10n/`:

- `config.json`:
  - `LanguageMode`: `"Auto"` (default — follows GTFO's active language) or force any of the 12 languages (`"Chinese_Simplified"`, `"zh-CN"`, `"Japanese"`, `"ja"`, etc.).
  - `UseOfficialGameData`: `true` (default — prefer official GTFO `TextDataBlock` / `GameData` strings).
  - `GenerateOverrideTemplates`: `true` (creates minimal per-mod override files under `overrides/`).
  - `DisabledAdapters`: list of adapter IDs (e.g. `["mirr.Boosters"]`) to skip.
- `overrides/<ModId>.json`:
  - Optional per-mod overrides for `LanguageMode`, `Options` (e.g. `ModsTabName`), `Strings` (per-language UI text), and `IdOverrides` (per-ID effect/condition overrides). Edits hot-reload in-game.

---

## Adding a New Mod Adapter / 接入新 Mod 指南

1. *(Optional)* Inspect GTFO's official 12-language `TextDataBlock` / `GameData` entries from your local game install:
   ```powershell
   python src/tools/extract_gtfo_texts.py --search "sentry"
   python src/tools/extract_gtfo_texts.py --ids 22 571 1206498859
   python src/tools/extract_gtfo_texts.py --block BoosterImplantEffectDataBlock
   ```
2. Create `src/ModL10n.Plugin/Adapters/<ModName>/` containing:
   - `<ModGuid>.locales.json`: embedded 12-language dictionary (`Language -> Key -> Text`).
   - `<ModName>Adapter.cs`: implements `IModLocalization` using shared `ctx.Catalog`, `ctx.Settings`, `OfficialData`, and `ctx.TryPatch(...)`.
3. Register the adapter in `src/ModL10n.Plugin/Plugin.cs`, add `[BepInDependency("<ModGuid>", BepInDependency.DependencyFlags.SoftDependency)]`, build, and package.

*(External standalone BepInEx plugins can also reference `ModL10n.Core`, declare `[BepInDependency("A60.GTFO.ModL10n")]` and `[BepInDependency("<ModGuid>")]`, and call `ModL10nRegistry.Register(new YourAdapter())` inside `Load()`.)*

---

## Building & Packaging / 构建与打包

Requires **.NET 6+ SDK** and an existing **r2modman / BepInEx 6 IL2CPP** GTFO profile (for `core/` and `interop/` assemblies):

```powershell
dotnet build GTFO-ModL10n.sln -c Release
python src/tools/package_r2modman.py
```

The Thunderstore / r2modman package is output to `dist/PlanA_Universal/A60-GTFO_ModL10n-<version>.zip`.

---

## Source & License

- Repository: https://github.com/djkcyl/GTFO-ModL10n
- License: MIT
- Development note: Created with AI assistance (Google Gemini) for coding, localization tooling, and documentation, and tested in-game on GTFO.
