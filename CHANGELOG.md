# CHANGELOG

All notable changes will be documented in this file.


The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html)

## [1.1.0] - Unreleased

### Added
- Core: logging (with optional rotating log file), service locator, observable values, `Result<T>`, main-thread dispatcher, coroutine runner, clocks/timers, extensions, `AugustoLibConfig` and automatic startup.
- Save system: checksummed save files with optional GZip/AES, atomic writes with backup fallback, migrations, async API, `SaveableEntity`/`SaveRegistry`.
- Settings: typed persisted settings, snapshots/revert, per-category reset, built-in display (resolution, window mode, V-Sync, frame rate limit) and graphics quality settings.
- Options menu: `ConfigurationManager` screen with Apply / unsaved-changes prompt / Reset and display-change confirmation; setting widgets (slider, toggle, selector, dropdown); rebinding rows and auto-generated rebind list.
- Loading: scene loader, ref-counted loading screen, composable progress, bootstrapper with boot steps.
- UI: screen/popup stack with transitions, back handling and focus management; confirm dialog, toasts, tab groups, scroll-to-selection.
- Localization: JSON tables in StreamingAssets, live switching, plurals and named arguments, font map, CSV import/export, built-in English and Brazilian Portuguese strings for library UI.
- Input: device tracking, interactive rebinding persisted in settings, binding glyphs and prompts, gamepad virtual cursor, rumble, cursor lock management.
- Editor: Play From Boot Scene, Save Data window, Localization window, config asset menu, scene reference drawer, default prefab generator.
- Generated default prefabs and default input actions asset.
- EditMode and PlayMode tests.

### Changed
- **Breaking:** `Singleton<T>` now requires `T : Singleton<T>`; `ShouldPersist` was replaced by the overridable `PersistAcrossScenes` property. Derived classes overriding `Awake`/`OnDestroy` must call the base method.
- **Breaking:** scripts moved into `Runtime/Scripts/{Core,Audio,Options,...}` folders and namespaces (`AugustoLib.Save`, `AugustoLib.Settings`, ...). Script GUIDs are unchanged, so existing scenes and prefabs keep their references.
- `AudioManager` volumes are now persisted settings (`audio.master`, `audio.music`, `audio.sfx`, `audio.ambience`).
- `ConfigurationManager` is now the options menu screen (a `UIScreen`).
- Sample prefabs moved from `Runtime/Samples/Prefabs` to `Prefabs/`.
- Dependencies: added Input System and Newtonsoft JSON; removed Cinemachine.

## [1.0.0] - 2026/02/17

### Added
- simple AudioManager script
- simple FMODEvents script
