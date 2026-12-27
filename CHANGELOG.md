# Changelog

## 1.0.2 (2026-12-27)

- Removed dynamic `Assembly.LoadFrom` external DLL loading and `AppDomain.AssemblyLoad` hooks from `Plugin.cs`.
- Added `ModL10nRegistry.Register(...)` in `ModL10n.Core` so standalone external adapters can register cleanly as standard BepInEx plugins.
- Synced assembly version metadata to `1.0.2` and added AI-assisted development disclosure in README and assembly metadata.

## 1.0.1 (2026-12-27)

- Fixed an IL2CPP `GameDataBlockBase<T>.GetBlock` initialization issue where booster effect/condition names and descriptions fell back to English.
- Added direct official `TextDataBlock` ID lookup for all vanilla booster effects and conditions across all 12 official game languages, plus safe `RunClassConstructor` + backing-field fallback for custom blocks.

## 1.0.0 (2026-12-27)

- Initial release of **GTFO-ModL10n**, a universal multi-mod localization framework for GTFO.
- Automatic support for all **12 official GTFO languages** (`Localization.Language`), prioritizing GTFO's official `GameData` / `TextDataBlock` translations with live language switching.
- Built-in adapter for **mirr-Boosters** (compatible with both Thunderstore `v0.6.x` and upstream `v0.7.x`, auto-yields when native localization is present).
- Data-driven embedded 12-language locale catalogs + hot-reloadable external override files under `BepInEx/config/ModL10n/`.
- Supports external drop-in adapter DLLs under `adapters/`.
