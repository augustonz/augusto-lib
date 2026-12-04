# AugustoLib

Game-agnostic Unity library for desktop games (Unity 6). It covers the systems every game needs: saving, settings, a
full options menu, loading screens, UI navigation, localization, gamepad support and key rebinding.

Everything works with no setup (sensible defaults, generated prefabs, built-in English and Portuguese strings). Each
module can be configured or replaced through `Tools > AugustoLib > Config Asset`.

## Install

Add the package via the Package Manager (git URL or local folder). Dependencies: uGUI/TextMeshPro, Input System,
Newtonsoft JSON (installed automatically). FMOD is bundled for the audio module.

Set **Active Input Handling** to *Input System* or *Both*. If TextMeshPro asks for its Essential Resources, import them.

## Modules

| Module | Main types | What it does |
|---|---|---|
| Core | `Singleton<T>`, `Services`, `Log`, `FileLogger`, `ObservableValue<T>`, `Result<T>`, `MainThreadDispatcher`, `CoroutineRunner`, `GameClock` | Shared utilities. Singletons and statics reset correctly with domain reload disabled. |
| Save | `SaveSystem`, `ISaveStorage`, `SaveMigration`, `SaveableEntity` | JSON saves in a checksummed envelope with optional GZip/AES, atomic writes with a `.bak` fallback, versioned migrations, sync/async APIs. |
| Settings | `GameSettings`, `SettingsStore`, `FloatSetting`/`BoolSetting`/`OptionSetting`... | Typed, persisted settings with apply callbacks, snapshots (Apply/Revert) and reset per category. Display and graphics settings are built in. |
| Options | `ConfigurationManager`, `SettingSlider`/`Toggle`/`Selector`/`Dropdown`, `RebindRow`, `RebindList` | Options menu: widgets bind to a setting key; the screen handles Apply / unsaved-changes prompt / Reset, plus "keep display settings?" with auto-revert. |
| Loading | `SceneLoader`, `LoadingScreen`, `Bootstrapper`, `BootStep`, `ILoadProgress` | Scene loading behind a ref-counted loading screen with composable progress, and a boot scene that runs startup steps. |
| UI | `UIManager`, `UIScreen`, `UIPopup`, `ConfirmDialog`, `TabGroup`, transitions | Screen stack and popups with back/Esc/B handling, focus restore for keyboard/gamepad, `await Confirm(...)`, toasts. |
| Localization | `Localizer`, `LocalizedText`, `LocalizationFontMap` | JSON tables in StreamingAssets, live language switch, named/positional/plural formatting, per-language fonts, CSV import/export. |
| Input | `InputDeviceTracker`, `InputBindings`, `BindingDisplay`, `InputPromptText`, `GamepadCursor`, `Rumble`, `CursorManager` | Active-device tracking, interactive rebinding (composites, duplicates, per scheme) persisted in settings, glyphs, a virtual gamepad cursor. |
| Audio | `AudioManager`, `FMODEvents`, `VolumeSlider`, `UISound` | FMOD buses bound to persisted volume settings. |

## Quick start

```csharp
// Save / load
SaveSystem.Default.Save("slot1", progress);
if (SaveSystem.Default.TryLoad("slot1", out PlayerProgress loaded)) { ... }

// Settings
var fov = GameSettings.Register(new FloatSetting("gameplay.fov", 70f, 60f, 110f, 1f).WithApply(v => cam.fieldOfView = v));

// Options menu (generated prefab: Prefabs/UI/Options/Options Menu)
UIManager.Instance.Push(optionsMenuPrefab);

// Confirm dialog
if (await UIManager.Instance.Confirm("quit.title", "quit.message")) Application.Quit();

// Scene loading with loading screen
await SceneLoader.LoadAsync("Assets/Scenes/Level1.unity");

// Localization
label.text = Localizer.Get("hud.coins", coins);        // "{0} coins"
await Localizer.SetLanguageAsync("pt-BR");

// Rebinding
InputBindings.StartRebind(jumpAction, InputBindings.GetBindingIndex(jumpAction, InputScheme.Gamepad));
```

## Editor tools (`Tools > AugustoLib`)

- **Play From Boot Scene**: Play always starts from the boot scene, then returns to the scene being edited.
- **Config Asset**: creates or selects `Assets/Resources/AugustoLibConfig.asset`.
- **Save Data**: lists save slots and the settings file; view JSON, delete, open folder.
- **Localization**: overview and validation (missing keys, placeholder mismatches), CSV import/export, installs the library strings.
- **Generate Default Prefabs**: rebuilds the confirm dialog, toast, loading screen, options menu, setting rows and gamepad cursor from code.
- A `SceneReference` field shows a scene picker and warns when the scene is not in the build list.

## Defaults you can replace

| Default | Location | Override |
|---|---|---|
| Confirm dialog, toast, loading screen | `Runtime/Resources/AugustoLib/` | Config asset fields |
| Options menu and setting rows | `Prefabs/UI/Options/` | Duplicate and restyle; widgets only need a setting key |
| Gamepad cursor | `Prefabs/Input/GamepadCursor.prefab` | Any `VirtualMouseInput` + `GamepadCursor` |
| Default controls | `Prefabs/Input/AugustoLib Default Controls.inputactions` | Config `inputActions` (or project-wide actions) |

## Tests

EditMode and PlayMode tests live in `Tests/`. Add `"testables": ["com.augusto.augustolib"]` to the project manifest
to run them in the Test Runner.
