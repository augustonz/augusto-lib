using System;
using System.Collections.Generic;
using System.IO;
using AugustoLib.Input;
using AugustoLib.Loading;
using AugustoLib.Localization;
using AugustoLib.Options;
using AugustoLib.Settings;
using AugustoLib.UI;
using TMPro;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace AugustoLib.EditorTools
{
    /// <summary>
    /// Generates the library's default prefabs from code: confirm dialog, toast, loading screen, the full options menu
    /// (with reusable setting rows) and the gamepad cursor. Everything is plain uGUI + TextMeshPro, so the generated
    /// prefabs are a starting point to restyle or replace (assign replacements in <see cref="AugustoLibConfig"/>).
    /// <para>Output goes into the package when it is editable (local/embedded), otherwise into Assets/AugustoLib.</para>
    /// </summary>
    public static class DefaultPrefabBuilder
    {
        // ------------------------------------------------------------------ Paths

        sealed class OutputPaths
        {
            public string Resources;  // asset path of the Resources/AugustoLib folder
            public string Options;    // options menu + rows
            public string Input;      // gamepad cursor
        }

        static OutputPaths GetPaths()
        {
            var info = PackageInfo.FindForAssembly(typeof(DefaultPrefabBuilder).Assembly);
            var editable = info != null && (info.source == PackageSource.Local || info.source == PackageSource.Embedded);
            var root = editable ? info.assetPath : "Assets/AugustoLib";
            var paths = new OutputPaths
            {
                Resources = editable ? root + "/Runtime/Resources/AugustoLib" : root + "/Resources/AugustoLib",
                Options = root + "/Prefabs/UI/Options",
                Input = root + "/Prefabs/Input",
            };

            foreach (var folder in new[] { paths.Resources, paths.Options, paths.Input })
                EnsureFolder(folder);
            return paths;
        }

        static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            var parent = Path.GetDirectoryName(assetPath)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(assetPath));
        }

        // ------------------------------------------------------------------ Menu

        [MenuItem("Tools/AugustoLib/Generate Default Prefabs", priority = 60)]
        public static void GenerateAll()
        {
            var paths = GetPaths();
            UIFactory.LoadResources();
            try
            {
                AssetDatabase.StartAssetEditing();
                BuildConfirmDialog(paths.Resources + "/ConfirmDialog.prefab");
                BuildToast(paths.Resources + "/Toast.prefab");
                BuildLoadingScreen(paths.Resources + "/LoadingScreen.prefab");
                BuildGamepadCursor(paths.Input + "/GamepadCursor.prefab");
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            // Rows must exist as assets before the menu can nest them.
            var rows = BuildRows(paths.Options);
            BuildOptionsMenu(paths.Options + "/Options Menu.prefab", rows);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[AugustoLib] Default prefabs generated in {paths.Resources}, {paths.Options} and {paths.Input}.");
        }

        // ------------------------------------------------------------------ Dialog / toast / loading

        static void BuildConfirmDialog(string path)
        {
            var root = UIFactory.CreateRoot("ConfirmDialog");
            UIFactory.Stretch(root);
            var dialog = root.gameObject.AddComponent<ConfirmDialog>();

            var window = UIFactory.Panel("Window", root, Theme.Window);
            window.sizeDelta = new Vector2(760, 0);
            var layout = UIFactory.Vertical(window.gameObject, 40, 24);
            layout.childAlignment = TextAnchor.UpperCenter;
            window.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var title = UIFactory.Text("Title", window, "Title", 40, TextAlignmentOptions.Center, FontStyles.Bold);
            var message = UIFactory.Text("Message", window, "Message", 28, TextAlignmentOptions.Center);
            message.color = Theme.TextDim;
            var countdown = UIFactory.Text("Countdown", window, "15", 30, TextAlignmentOptions.Center, FontStyles.Bold);
            countdown.color = Theme.Accent;

            var buttons = UIFactory.Create("Buttons", window);
            UIFactory.Horizontal(buttons.gameObject, 0, 16).childAlignment = TextAnchor.MiddleCenter;
            UIFactory.Layout(buttons.gameObject, preferredHeight: 72);
            var cancel = UIFactory.Button("Cancel", buttons, "ui.cancel", out var cancelLabel, Theme.Button, localize: false);
            var confirm = UIFactory.Button("Confirm", buttons, "ui.confirm", out var confirmLabel, Theme.Accent, localize: false);
            UIFactory.Layout(cancel.gameObject, preferredWidth: 260, preferredHeight: 72);
            UIFactory.Layout(confirm.gameObject, preferredWidth: 260, preferredHeight: 72);

            AddPopupTransitions(root, window);

            UIFactory.Set(dialog, "titleText", title);
            UIFactory.Set(dialog, "messageText", message);
            UIFactory.Set(dialog, "confirmButton", confirm);
            UIFactory.Set(dialog, "confirmLabel", confirmLabel);
            UIFactory.Set(dialog, "cancelButton", cancel);
            UIFactory.Set(dialog, "cancelLabel", cancelLabel);
            UIFactory.Set(dialog, "countdownText", countdown);
            UIFactory.Set(dialog, "firstSelected", confirm);
            UIFactory.Set(dialog, "reuseInstance", true);

            UIFactory.Save(root.gameObject, path);
        }

        static void BuildToast(string path)
        {
            var root = UIFactory.CreateRoot("Toast");
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(0, 120);
            root.sizeDelta = new Vector2(640, 0);
            root.gameObject.AddComponent<CanvasGroup>();
            UIFactory.AddImage(root.gameObject, Theme.Toast, UIFactory.Sprites.Background, raycast: false);
            UIFactory.Horizontal(root.gameObject, 28, 0).childAlignment = TextAnchor.MiddleCenter;
            root.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var text = UIFactory.Text("Message", root, "Toast", 28, TextAlignmentOptions.Center);
            text.raycastTarget = false;

            var toast = root.gameObject.AddComponent<ToastView>();
            UIFactory.Set(toast, "messageText", text);
            UIFactory.Save(root.gameObject, path);
        }

        static void BuildLoadingScreen(string path)
        {
            var root = UIFactory.CreateCanvasRoot("LoadingScreen", 1000);
            root.gameObject.AddComponent<CanvasGroup>();
            var view = root.gameObject.AddComponent<LoadingScreenView>();

            var background = UIFactory.Panel("Background", root, Theme.LoadingBackground, sprite: null);
            UIFactory.Stretch(background);

            var bottom = UIFactory.Create("Bottom", root);
            bottom.anchorMin = new Vector2(0, 0);
            bottom.anchorMax = new Vector2(1, 0);
            bottom.pivot = new Vector2(0.5f, 0);
            bottom.sizeDelta = new Vector2(-160, 220);
            bottom.anchoredPosition = new Vector2(0, 60);
            UIFactory.Vertical(bottom.gameObject, 0, 16).childAlignment = TextAnchor.LowerCenter;

            var tip = UIFactory.Text("Tip", bottom, "", 26, TextAlignmentOptions.Center, FontStyles.Italic);
            tip.color = Theme.TextDim;
            var message = UIFactory.Text("Message", bottom, "Loading...", 30, TextAlignmentOptions.Left);
            var barRow = UIFactory.Create("Progress", bottom);
            UIFactory.Horizontal(barRow.gameObject, 0, 24).childAlignment = TextAnchor.MiddleCenter;
            UIFactory.Layout(barRow.gameObject, preferredHeight: 40);

            var bar = UIFactory.ProgressBar("Bar", barRow, out var fill);
            UIFactory.Layout(bar.gameObject, flexibleWidth: 1, preferredHeight: 14);
            var percent = UIFactory.Text("Percent", barRow, "0%", 28, TextAlignmentOptions.Right, FontStyles.Bold);
            UIFactory.Layout(percent.gameObject, preferredWidth: 110);

            var spinner = UIFactory.Create("Spinner", root);
            spinner.anchorMin = spinner.anchorMax = new Vector2(1, 1);
            spinner.pivot = new Vector2(0.5f, 0.5f);
            spinner.sizeDelta = new Vector2(64, 64);
            spinner.anchoredPosition = new Vector2(-90, -90);
            var arc = UIFactory.AddImage(spinner.gameObject, Theme.Accent, UIFactory.Sprites.Knob, raycast: false);
            arc.type = Image.Type.Filled;
            arc.fillMethod = Image.FillMethod.Radial360;
            arc.fillAmount = 0.75f;
            var hole = UIFactory.Create("Hole", spinner);
            hole.anchorMin = hole.anchorMax = new Vector2(0.5f, 0.5f);
            hole.sizeDelta = new Vector2(46, 46);
            UIFactory.AddImage(hole.gameObject, Theme.LoadingBackground, UIFactory.Sprites.Knob, raycast: false).type = Image.Type.Simple;

            UIFactory.Set(view, "progressBar", bar);
            UIFactory.Set(view, "progressFill", fill);
            UIFactory.Set(view, "percentText", percent);
            UIFactory.Set(view, "messageText", message);
            UIFactory.Set(view, "tipText", tip);
            UIFactory.Set(view, "spinner", spinner);

            UIFactory.Save(root.gameObject, path);
        }

        static void BuildGamepadCursor(string path)
        {
            var root = UIFactory.CreateCanvasRoot("GamepadCursor", 32000);
            Object.DestroyImmediate(root.GetComponent<GraphicRaycaster>());

            var cursor = UIFactory.Create("Cursor", root);
            cursor.anchorMin = cursor.anchorMax = Vector2.zero;
            cursor.pivot = new Vector2(0.5f, 0.5f);
            cursor.sizeDelta = new Vector2(28, 28);
            var image = UIFactory.AddImage(cursor.gameObject, Color.white, UIFactory.Sprites.Knob, raycast: false);
            var outline = cursor.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, 0.6f);
            outline.effectDistance = new Vector2(2, -2);

            var virtualMouse = root.gameObject.AddComponent<VirtualMouseInput>();
            virtualMouse.cursorMode = VirtualMouseInput.CursorMode.SoftwareCursor;
            virtualMouse.cursorGraphic = image;
            virtualMouse.cursorTransform = cursor;
            virtualMouse.enabled = false; // GamepadCursor enables it when needed
            root.gameObject.AddComponent<GamepadCursor>();

            UIFactory.Save(root.gameObject, path);
        }

        static void AddPopupTransitions(RectTransform root, RectTransform window)
        {
            var fade = root.gameObject.AddComponent<FadeTransition>();
            UIFactory.Set(fade, "target", root.GetComponent<CanvasGroup>());
            UIFactory.Set(fade, "duration", 0.15f);
            var scale = root.gameObject.AddComponent<ScaleTransition>();
            UIFactory.Set(scale, "target", window);
            UIFactory.Set(scale, "duration", 0.15f);
        }

        // ------------------------------------------------------------------ Setting rows

        sealed class RowPrefabs
        {
            public GameObject Slider, Toggle, Selector, Dropdown, Rebind, Header;
        }

        static RowPrefabs BuildRows(string folder)
        {
            UIFactory.LoadResources();
            return new RowPrefabs
            {
                Slider = UIFactory.Save(BuildSliderRow().gameObject, folder + "/Setting Slider Row.prefab"),
                Toggle = UIFactory.Save(BuildToggleRow().gameObject, folder + "/Setting Toggle Row.prefab"),
                Selector = UIFactory.Save(BuildSelectorRow().gameObject, folder + "/Setting Selector Row.prefab"),
                Dropdown = UIFactory.Save(BuildDropdownRow().gameObject, folder + "/Setting Dropdown Row.prefab"),
                Rebind = UIFactory.Save(BuildRebindRow().gameObject, folder + "/Rebind Row.prefab"),
                Header = UIFactory.Save(BuildHeaderRow().gameObject, folder + "/Section Header.prefab"),
            };
        }

        static RectTransform RowBase(string name, out TextMeshProUGUI label)
        {
            var row = UIFactory.CreateRoot(name);
            row.sizeDelta = new Vector2(1000, Theme.RowHeight);
            UIFactory.AddImage(row.gameObject, Theme.Row, UIFactory.Sprites.Background, raycast: false);
            var layout = UIFactory.Horizontal(row.gameObject, 0, 16);
            layout.padding = new RectOffset(28, 20, 8, 8);
            layout.childAlignment = TextAnchor.MiddleLeft;
            UIFactory.Layout(row.gameObject, preferredHeight: Theme.RowHeight);

            label = UIFactory.Text("Label", row, "Setting", 28, TextAlignmentOptions.Left);
            UIFactory.Layout(label.gameObject, flexibleWidth: 1);
            return row;
        }

        static RectTransform BuildSliderRow()
        {
            var row = RowBase("Setting Slider Row", out var label);
            var slider = UIFactory.Slider("Slider", row);
            UIFactory.Layout(slider.gameObject, preferredWidth: 380, preferredHeight: 28);
            var value = UIFactory.Text("Value", row, "100%", 26, TextAlignmentOptions.Right);
            value.color = Theme.TextDim;
            UIFactory.Layout(value.gameObject, preferredWidth: 100);

            var widget = row.gameObject.AddComponent<SettingSlider>();
            UIFactory.Set(widget, "label", label);
            UIFactory.Set(widget, "slider", slider);
            UIFactory.Set(widget, "valueText", value);
            return row;
        }

        static RectTransform BuildToggleRow()
        {
            var row = RowBase("Setting Toggle Row", out var label);
            var toggle = UIFactory.Toggle("Toggle", row);
            UIFactory.Layout(toggle.gameObject, preferredWidth: 44, preferredHeight: 44);
            var state = UIFactory.Text("State", row, "On", 26, TextAlignmentOptions.Right);
            state.color = Theme.TextDim;
            UIFactory.Layout(state.gameObject, preferredWidth: 196);

            var widget = row.gameObject.AddComponent<SettingToggle>();
            UIFactory.Set(widget, "label", label);
            UIFactory.Set(widget, "toggle", toggle);
            UIFactory.Set(widget, "stateText", state);
            return row;
        }

        static RectTransform BuildSelectorRow()
        {
            var row = RowBase("Setting Selector Row", out var label);

            // The row itself is the focus target: left/right change the value (SettingSelector.OnMove).
            var focus = row.gameObject.AddComponent<Button>();
            focus.targetGraphic = row.GetComponent<Image>();
            UIFactory.RowColors(focus, Theme.Row);
            row.GetComponent<Image>().raycastTarget = true;

            var previous = UIFactory.Button("Previous", row, "<", out _, Theme.Button, localize: false, fontSize: 30);
            var value = UIFactory.Text("Value", row, "Value", 28, TextAlignmentOptions.Center);
            var next = UIFactory.Button("Next", row, ">", out _, Theme.Button, localize: false, fontSize: 30);
            UIFactory.Layout(previous.gameObject, preferredWidth: 56, preferredHeight: 52);
            UIFactory.Layout(value.gameObject, preferredWidth: 300);
            UIFactory.Layout(next.gameObject, preferredWidth: 56, preferredHeight: 52);
            // Arrow buttons are mouse-only so gamepad focus stays on the row.
            previous.navigation = next.navigation = new Navigation { mode = Navigation.Mode.None };

            var widget = row.gameObject.AddComponent<SettingSelector>();
            UIFactory.Set(widget, "label", label);
            UIFactory.Set(widget, "valueText", value);
            UIFactory.Set(widget, "previousButton", previous);
            UIFactory.Set(widget, "nextButton", next);
            UIFactory.Set(widget, "focusTarget", focus);
            return row;
        }

        static RectTransform BuildDropdownRow()
        {
            var row = RowBase("Setting Dropdown Row", out var label);
            var dropdown = UIFactory.Dropdown("Dropdown", row);
            UIFactory.Layout(dropdown.gameObject, preferredWidth: 420, preferredHeight: 52);

            var widget = row.gameObject.AddComponent<SettingDropdown>();
            UIFactory.Set(widget, "label", label);
            UIFactory.Set(widget, "dropdown", dropdown);
            return row;
        }

        static RectTransform BuildRebindRow()
        {
            var row = RowBase("Rebind Row", out var label);
            var keyboard = UIFactory.Button("Keyboard", row, "—", out var keyboardText, Theme.Button, localize: false, fontSize: 26);
            var gamepad = UIFactory.Button("Gamepad", row, "—", out var gamepadText, Theme.Button, localize: false, fontSize: 26);
            var reset = UIFactory.Button("Reset", row, "ui.reset", out _, Theme.ButtonSubtle, localize: true, fontSize: 24);
            UIFactory.Layout(keyboard.gameObject, preferredWidth: Theme.BindingWidth, preferredHeight: 52);
            UIFactory.Layout(gamepad.gameObject, preferredWidth: Theme.BindingWidth, preferredHeight: 52);
            UIFactory.Layout(reset.gameObject, preferredWidth: Theme.ResetWidth, preferredHeight: 52);
            keyboardText.richText = gamepadText.richText = true;

            var widget = row.gameObject.AddComponent<RebindRow>();
            UIFactory.Set(widget, "actionLabel", label);
            UIFactory.Set(widget, "keyboardSlot.button", keyboard);
            UIFactory.Set(widget, "keyboardSlot.text", keyboardText);
            UIFactory.Set(widget, "keyboardSlot.scheme", (int)InputScheme.KeyboardMouse);
            UIFactory.Set(widget, "gamepadSlot.button", gamepad);
            UIFactory.Set(widget, "gamepadSlot.text", gamepadText);
            UIFactory.Set(widget, "gamepadSlot.scheme", (int)InputScheme.Gamepad);
            UIFactory.Set(widget, "resetButton", reset);
            return row;
        }

        static RectTransform BuildHeaderRow()
        {
            var row = UIFactory.CreateRoot("Section Header");
            row.sizeDelta = new Vector2(1000, 64);
            var layout = UIFactory.Horizontal(row.gameObject, 0, 16);
            layout.padding = new RectOffset(28, 20, 16, 4);
            layout.childAlignment = TextAnchor.LowerLeft;
            UIFactory.Layout(row.gameObject, preferredHeight: 64);
            var text = UIFactory.Text("Title", row, "Section", 24, TextAlignmentOptions.Left, FontStyles.Bold | FontStyles.UpperCase);
            text.color = Theme.Accent;
            UIFactory.Layout(text.gameObject, flexibleWidth: 1);
            return row;
        }

        // ------------------------------------------------------------------ Options menu

        sealed class TabSpec
        {
            public string Id;
            public Action<RectTransform> Fill;
        }

        static void BuildOptionsMenu(string path, RowPrefabs rows)
        {
            var root = UIFactory.CreateRoot("Options Menu");
            UIFactory.Stretch(root);
            UIFactory.AddImage(root.gameObject, Theme.Backdrop, null, raycast: true);
            var menu = root.gameObject.AddComponent<ConfigurationManager>();

            var window = UIFactory.Panel("Window", root, Theme.Window);
            window.sizeDelta = new Vector2(1280, 860);
            var layout = UIFactory.Vertical(window.gameObject, 36, 20);
            layout.childForceExpandHeight = false;

            var title = UIFactory.Text("Title", window, "settings.title", 44, TextAlignmentOptions.Left, FontStyles.Bold, localize: true);
            UIFactory.Layout(title.gameObject, preferredHeight: 56);

            // Tab bar
            var tabBar = UIFactory.Create("Tabs", window);
            var tabLayout = UIFactory.Horizontal(tabBar.gameObject, 0, 8);
            tabLayout.childForceExpandWidth = true;
            UIFactory.Layout(tabBar.gameObject, preferredHeight: 60);

            var pages = UIFactory.Create("Pages", window);
            UIFactory.Layout(pages.gameObject, flexibleHeight: 1);

            Selectable firstSelectable = null;

            GameObject AddRow(GameObject prefab, RectTransform parent, string key)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                instance.name = $"{prefab.name} ({key})";
                var widget = instance.GetComponent<SettingWidget>();
                if (widget) UIFactory.Set(widget, "settingKey", key);
                if (!firstSelectable) firstSelectable = instance.GetComponentInChildren<Selectable>();
                return instance;
            }

            void AddHeader(RectTransform parent, string key)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(rows.Header, parent);
                instance.name = $"Header ({key})";
                var text = instance.GetComponentInChildren<TextMeshProUGUI>();
                UIFactory.Localize(text, key);
            }

            var tabs = new List<TabSpec>
            {
                new()
                {
                    Id = "audio",
                    Fill = content =>
                    {
                        AddRow(rows.Slider, content, SettingKeys.MasterVolume);
                        AddRow(rows.Slider, content, SettingKeys.MusicVolume);
                        AddRow(rows.Slider, content, SettingKeys.SfxVolume);
                        AddRow(rows.Slider, content, SettingKeys.AmbienceVolume);
                    },
                },
                new()
                {
                    Id = "display",
                    Fill = content =>
                    {
                        AddRow(rows.Selector, content, SettingKeys.WindowMode);
                        AddRow(rows.Dropdown, content, SettingKeys.Resolution);
                        AddRow(rows.Toggle, content, SettingKeys.VSync);
                        AddRow(rows.Selector, content, SettingKeys.FrameRateLimit);
                    },
                },
                new()
                {
                    Id = "graphics",
                    Fill = content => AddRow(rows.Selector, content, SettingKeys.Quality),
                },
                new()
                {
                    Id = "language",
                    Fill = content => AddRow(rows.Dropdown, content, SettingKeys.Language),
                },
                new()
                {
                    Id = "controls",
                    Fill = content =>
                    {
                        AddRow(rows.Slider, content, SettingKeys.MouseSensitivity);
                        AddRow(rows.Slider, content, SettingKeys.GamepadSensitivity);
                        AddRow(rows.Toggle, content, SettingKeys.InvertY);
                        AddRow(rows.Toggle, content, SettingKeys.Vibration);
                        AddHeader(content, "settings.controls.bindings");
                        BuildBindingColumns(content);

                        var bindings = UIFactory.Create("Bindings", content);
                        var bindingLayout = UIFactory.Vertical(bindings.gameObject, 0, 6);
                        bindingLayout.childForceExpandHeight = false;
                        var rebindList = bindings.gameObject.AddComponent<RebindList>();
                        UIFactory.Set(rebindList, "rowPrefab", rows.Rebind.GetComponent<RebindRow>());
                        UIFactory.Set(rebindList, "container", bindings);
                    },
                },
            };

            var tabGroup = tabBar.gameObject.AddComponent<TabGroup>();
            var tabsProperty = new SerializedObject(tabGroup);
            var list = tabsProperty.FindProperty("tabs");
            list.arraySize = tabs.Count;

            for (var i = 0; i < tabs.Count; i++)
            {
                var spec = tabs[i];
                var button = UIFactory.Button($"Tab {spec.Id}", tabBar, $"settings.tab.{spec.Id}", out _, Theme.Tab, localize: true);
                UIFactory.Layout(button.gameObject, preferredHeight: 60);
                var indicator = UIFactory.Panel("Selected", (RectTransform)button.transform, Theme.Accent, sprite: null);
                indicator.anchorMin = new Vector2(0, 0);
                indicator.anchorMax = new Vector2(1, 0);
                indicator.pivot = new Vector2(0.5f, 0);
                indicator.sizeDelta = new Vector2(0, 5);
                indicator.anchoredPosition = Vector2.zero;
                indicator.GetComponent<Image>().raycastTarget = false;
                indicator.gameObject.SetActive(i == 0);

                var page = UIFactory.ScrollPage($"Page {spec.Id}", pages, out var content);
                firstSelectable = null;
                spec.Fill(content);
                page.gameObject.SetActive(i == 0);

                var element = list.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("button").objectReferenceValue = button;
                element.FindPropertyRelative("page").objectReferenceValue = page.gameObject;
                element.FindPropertyRelative("selectedIndicator").objectReferenceValue = indicator.gameObject;
                element.FindPropertyRelative("firstSelected").objectReferenceValue = firstSelectable;

                if (i == 0) UIFactory.Set(menu, "firstSelected", firstSelectable);
            }
            tabsProperty.ApplyModifiedPropertiesWithoutUndo();

            // Footer
            var footer = UIFactory.Create("Footer", window);
            var footerLayout = UIFactory.Horizontal(footer.gameObject, 0, 16);
            footerLayout.childAlignment = TextAnchor.MiddleRight;
            UIFactory.Layout(footer.gameObject, preferredHeight: 72);
            var reset = UIFactory.Button("Reset", footer, "ui.reset", out _, Theme.ButtonSubtle, localize: true);
            var spacer = UIFactory.Create("Spacer", footer);
            UIFactory.Layout(spacer.gameObject, flexibleWidth: 1);
            var back = UIFactory.Button("Back", footer, "ui.back", out _, Theme.Button, localize: true);
            var apply = UIFactory.Button("Apply", footer, "settings.apply", out _, Theme.Accent, localize: true);
            foreach (var button in new[] { reset, back, apply })
                UIFactory.Layout(button.gameObject, preferredWidth: 240, preferredHeight: 68);

            var fade = root.gameObject.AddComponent<FadeTransition>();
            UIFactory.Set(fade, "target", root.GetComponent<CanvasGroup>());
            var slide = root.gameObject.AddComponent<SlideTransition>();
            UIFactory.Set(slide, "target", window);

            UIFactory.Set(menu, "applyButton", apply);
            UIFactory.Set(menu, "backButton", back);
            UIFactory.Set(menu, "resetButton", reset);
            UIFactory.Set(menu, "tabs", tabGroup);
            UIFactory.SetStrings(menu, "tabCategories", tabs.ConvertAll(t => t.Id));
            UIFactory.Set(menu, "hideScreenBelow", false);

            UIFactory.Save(root.gameObject, path);
        }

        static void BuildBindingColumns(RectTransform parent)
        {
            var row = UIFactory.Create("Binding Columns", parent);
            var layout = UIFactory.Horizontal(row.gameObject, 0, 16);
            layout.padding = new RectOffset(28, 20, 0, 0);
            layout.childAlignment = TextAnchor.MiddleLeft;
            UIFactory.Layout(row.gameObject, preferredHeight: 40);

            var spacer = UIFactory.Create("Spacer", row);
            UIFactory.Layout(spacer.gameObject, flexibleWidth: 1);
            var keyboard = UIFactory.Text("Keyboard", row, "settings.controls.keyboard", 22, TextAlignmentOptions.Center, localize: true);
            var gamepad = UIFactory.Text("Gamepad", row, "settings.controls.gamepad", 22, TextAlignmentOptions.Center, localize: true);
            keyboard.color = gamepad.color = Theme.TextDim;
            UIFactory.Layout(keyboard.gameObject, preferredWidth: Theme.BindingWidth);
            UIFactory.Layout(gamepad.gameObject, preferredWidth: Theme.BindingWidth);
            var resetSpace = UIFactory.Create("Reset Space", row);
            UIFactory.Layout(resetSpace.gameObject, preferredWidth: Theme.ResetWidth);
        }
    }

    // ====================================================================== Theme

    static class Theme
    {
        public const float RowHeight = 72f;
        public const float BindingWidth = 260f;
        public const float ResetWidth = 140f;

        public static readonly Color Backdrop = new(0f, 0f, 0f, 0.6f);
        public static readonly Color Window = new(0.11f, 0.12f, 0.15f, 0.98f);
        public static readonly Color Row = new(1f, 1f, 1f, 0.04f);
        public static readonly Color Button = new(0.22f, 0.24f, 0.29f, 1f);
        public static readonly Color ButtonSubtle = new(0.17f, 0.18f, 0.22f, 1f);
        public static readonly Color Tab = new(0.15f, 0.16f, 0.2f, 1f);
        public static readonly Color Accent = new(0.27f, 0.58f, 1f, 1f);
        public static readonly Color Text = new(0.95f, 0.96f, 0.98f, 1f);
        public static readonly Color TextDim = new(0.68f, 0.71f, 0.77f, 1f);
        public static readonly Color Toast = new(0.08f, 0.09f, 0.11f, 0.92f);
        public static readonly Color LoadingBackground = new(0.04f, 0.045f, 0.055f, 1f);
        public static readonly Color Track = new(1f, 1f, 1f, 0.12f);
    }

    // ====================================================================== Factory

    static class UIFactory
    {
        const string DefaultFontGuid = "8f586378b4e144a9851e7b34d9b748ee"; // TMP Essentials "LiberationSans SDF"

        public static class Sprites
        {
            public static Sprite Sprite, Background, Knob, Checkmark, Arrow, Mask;
        }

        static TMP_FontAsset _font;
        static Dictionary<string, string> _english;

        public static void LoadResources()
        {
            Sprites.Sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            Sprites.Background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            Sprites.Knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            Sprites.Checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd");
            Sprites.Arrow = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd");
            Sprites.Mask = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UIMask.psd");

            // Only the TMP Essentials font is referenced: it has the same GUID in every project. Otherwise TMP falls
            // back to the project's default font at runtime.
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(DefaultFontGuid));
            _english = LibraryStrings.Tables["en"];
        }

        public static RectTransform CreateRoot(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            return (RectTransform)go.transform;
        }

        public static RectTransform CreateCanvasRoot(string name, int sortingOrder)
        {
            var root = CreateRoot(name);
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            root.gameObject.AddComponent<GraphicRaycaster>();
            return root;
        }

        public static RectTransform Create(string name, Transform parent)
        {
            var rect = CreateRoot(name);
            rect.SetParent(parent, false);
            return rect;
        }

        public static RectTransform Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static Image AddImage(GameObject go, Color color, Sprite sprite, bool raycast)
        {
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        public static RectTransform Panel(string name, RectTransform parent, Color color, Sprite sprite = null)
        {
            var rect = Create(name, parent);
            AddImage(rect.gameObject, color, sprite ? sprite : Sprites.Background, raycast: true);
            return rect;
        }

        public static VerticalLayoutGroup Vertical(GameObject go, int padding, float spacing)
        {
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.spacing = spacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        public static HorizontalLayoutGroup Horizontal(GameObject go, int padding, float spacing)
        {
            var layout = go.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.spacing = spacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return layout;
        }

        public static LayoutElement Layout(GameObject go, float preferredWidth = -1, float preferredHeight = -1, float flexibleWidth = -1, float flexibleHeight = -1)
        {
            var element = go.GetComponent<LayoutElement>();
            if (!element) element = go.AddComponent<LayoutElement>();
            element.preferredWidth = preferredWidth;
            element.preferredHeight = preferredHeight;
            element.flexibleWidth = flexibleWidth;
            element.flexibleHeight = flexibleHeight;
            return element;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, string textOrKey, float size, TextAlignmentOptions alignment,
            FontStyles style = FontStyles.Normal, bool localize = false)
        {
            var rect = Create(name, parent);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (_font) text.font = _font;
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = alignment;
            text.color = Theme.Text;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Truncate; // Ellipsis needs a glyph many fonts lack
            text.raycastTarget = false;
            text.text = textOrKey;
            if (localize) Localize(text, textOrKey);
            return text;
        }

        /// <summary>Adds <see cref="LocalizedText"/> and shows the English text in the editor.</summary>
        public static void Localize(TMP_Text text, string key)
        {
            var localized = text.gameObject.GetComponent<LocalizedText>();
            if (!localized) localized = text.gameObject.AddComponent<LocalizedText>();
            Set(localized, "key", key);
            text.text = _english != null && _english.TryGetValue(key, out var english) ? english : key;
        }

        public static Button Button(string name, Transform parent, string labelOrKey, out TextMeshProUGUI label, Color color,
            bool localize, float fontSize = 28)
        {
            var rect = Create(name, parent);
            var image = AddImage(rect.gameObject, color, Sprites.Sprite, raycast: true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ButtonColors(button);

            label = Text("Label", rect, labelOrKey, fontSize, TextAlignmentOptions.Center, FontStyles.Normal, localize);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            Stretch((RectTransform)label.transform);
            ((RectTransform)label.transform).offsetMin = new Vector2(12, 0);
            ((RectTransform)label.transform).offsetMax = new Vector2(-12, 0);
            return button;
        }

        static void ButtonColors(Selectable selectable)
        {
            var colors = selectable.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.3f, 1f);
            colors.selectedColor = new Color(1.35f, 1.4f, 1.55f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.85f, 1f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
            colors.colorMultiplier = 1.2f;
            colors.fadeDuration = 0.08f;
            selectable.colors = colors;
        }

        /// <summary>Selectable rows: transparent until hovered/selected.</summary>
        public static void RowColors(Selectable selectable, Color baseColor)
        {
            var image = (Image)selectable.targetGraphic;
            image.color = Color.white;
            var colors = selectable.colors;
            colors.normalColor = baseColor;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.09f);
            colors.selectedColor = new Color(Theme.Accent.r, Theme.Accent.g, Theme.Accent.b, 0.28f);
            colors.pressedColor = new Color(1f, 1f, 1f, 0.14f);
            colors.disabledColor = baseColor;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            selectable.colors = colors;
        }

        public static Slider Slider(string name, Transform parent)
        {
            var rect = Create(name, parent);
            var slider = rect.gameObject.AddComponent<Slider>();

            var track = Create("Background", rect);
            track.anchorMin = new Vector2(0, 0.5f);
            track.anchorMax = new Vector2(1, 0.5f);
            track.sizeDelta = new Vector2(0, 8);
            AddImage(track.gameObject, Theme.Track, Sprites.Background, raycast: true);

            var fillArea = Create("Fill Area", rect);
            fillArea.anchorMin = new Vector2(0, 0.5f);
            fillArea.anchorMax = new Vector2(1, 0.5f);
            fillArea.sizeDelta = new Vector2(-20, 8);
            var fill = Create("Fill", fillArea);
            fill.sizeDelta = new Vector2(10, 0);
            AddImage(fill.gameObject, Theme.Accent, Sprites.Background, raycast: false);

            var handleArea = Create("Handle Slide Area", rect);
            Stretch(handleArea);
            handleArea.offsetMin = new Vector2(10, 0);
            handleArea.offsetMax = new Vector2(-10, 0);
            var handle = Create("Handle", handleArea);
            handle.sizeDelta = new Vector2(28, 0);
            var handleImage = AddImage(handle.gameObject, Color.white, Sprites.Knob, raycast: true);
            handleImage.type = Image.Type.Simple;
            handleImage.preserveAspect = true;

            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            ButtonColors(slider);
            var colors = slider.colors;
            colors.selectedColor = Theme.Accent;
            colors.highlightedColor = new Color(0.85f, 0.92f, 1f);
            colors.colorMultiplier = 1f;
            slider.colors = colors;
            return slider;
        }

        public static Slider ProgressBar(string name, Transform parent, out Image fill)
        {
            var rect = Create(name, parent);
            AddImage(rect.gameObject, Theme.Track, Sprites.Background, raycast: false);
            var slider = rect.gameObject.AddComponent<Slider>();
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };

            var fillArea = Stretch(Create("Fill Area", rect));
            var fillRect = Create("Fill", fillArea);
            fillRect.sizeDelta = Vector2.zero;
            fill = AddImage(fillRect.gameObject, Theme.Accent, Sprites.Background, raycast: false);
            slider.fillRect = fillRect;
            return slider;
        }

        public static Toggle Toggle(string name, Transform parent)
        {
            var rect = Create(name, parent);
            var background = AddImage(rect.gameObject, Theme.Button, Sprites.Sprite, raycast: true);
            var toggle = rect.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = background;
            ButtonColors(toggle);

            var check = Stretch(Create("Checkmark", rect));
            check.offsetMin = new Vector2(6, 6);
            check.offsetMax = new Vector2(-6, -6);
            check.offsetMin = new Vector2(10, 10);
            check.offsetMax = new Vector2(-10, -10);
            var checkImage = AddImage(check.gameObject, Theme.Accent, Sprites.Sprite, raycast: false);
            toggle.graphic = checkImage;
            toggle.isOn = true;
            return toggle;
        }

        public static TMP_Dropdown Dropdown(string name, Transform parent)
        {
            var resources = new TMP_DefaultControls.Resources
            {
                standard = Sprites.Sprite,
                background = Sprites.Background,
                inputField = Sprites.Background,
                knob = Sprites.Knob,
                checkmark = Sprites.Checkmark,
                dropdown = Sprites.Arrow,
                mask = Sprites.Mask,
            };

            var go = TMP_DefaultControls.CreateDropdown(resources);
            go.name = name;
            go.transform.SetParent(parent, false);
            SetLayerRecursively(go, LayerMask.NameToLayer("UI"));

            var dropdown = go.GetComponent<TMP_Dropdown>();
            go.GetComponent<Image>().color = Theme.Button;
            ButtonColors(dropdown);

            foreach (var text in go.GetComponentsInChildren<TMP_Text>(true))
            {
                if (_font) text.font = _font;
                text.color = Theme.Text;
                text.fontSize = 26;
            }

            // Dark list.
            var template = dropdown.template;
            template.GetComponent<Image>().color = Theme.Window;
            template.sizeDelta = new Vector2(template.sizeDelta.x, 420);
            var item = template.GetComponentInChildren<Toggle>(true);
            if (item)
            {
                ((Image)item.targetGraphic).color = Theme.ButtonSubtle;
                ((RectTransform)item.transform).sizeDelta = new Vector2(0, 52);
                ButtonColors(item);
                var content = (RectTransform)item.transform.parent;
                content.sizeDelta = new Vector2(content.sizeDelta.x, 56);
            }

            dropdown.options.Clear();
            dropdown.options.Add(new TMP_Dropdown.OptionData("Option"));
            return dropdown;
        }

        public static RectTransform ScrollPage(string name, RectTransform parent, out RectTransform content)
        {
            var page = Stretch(Create(name, parent));
            var scroll = page.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            page.gameObject.AddComponent<ScrollToSelection>();

            var viewport = Stretch(Create("Viewport", page));
            viewport.offsetMax = new Vector2(-20, 0);
            AddImage(viewport.gameObject, Color.clear, null, raycast: true); // raycast target for wheel scrolling
            viewport.gameObject.AddComponent<RectMask2D>();

            content = Create("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;
            var layout = Vertical(content.gameObject, 0, 6);
            layout.padding = new RectOffset(0, 0, 4, 4);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scrollbarRect = Create("Scrollbar", page);
            scrollbarRect.anchorMin = new Vector2(1, 0);
            scrollbarRect.anchorMax = new Vector2(1, 1);
            scrollbarRect.pivot = new Vector2(1, 0.5f);
            scrollbarRect.sizeDelta = new Vector2(8, 0);
            AddImage(scrollbarRect.gameObject, Theme.Track, Sprites.Background, raycast: true);
            var scrollbar = scrollbarRect.gameObject.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            var slidingArea = Stretch(Create("Sliding Area", scrollbarRect));
            var handle = Stretch(Create("Handle", slidingArea));
            var handleImage = AddImage(handle.gameObject, new Color(1, 1, 1, 0.35f), Sprites.Background, raycast: true);
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;

            scroll.viewport = viewport;
            scroll.content = content;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            return page;
        }

        static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursively(child.gameObject, layer);
        }

        // ---------------------------------------------------------------- Serialized fields

        public static void Set(Object target, string propertyPath, object value)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(propertyPath);
            if (property == null)
            {
                Debug.LogError($"[PrefabBuilder] {target.GetType().Name} has no serialized field '{propertyPath}'.");
                return;
            }

            switch (value)
            {
                case Object obj: property.objectReferenceValue = obj; break;
                case null: property.objectReferenceValue = null; break;
                case string s: property.stringValue = s; break;
                case bool b: property.boolValue = b; break;
                case float f: property.floatValue = f; break;
                case int i when property.propertyType == SerializedPropertyType.Enum: property.enumValueIndex = i; break;
                case int i: property.intValue = i; break;
                default: throw new ArgumentException($"Unsupported value type {value.GetType()}");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetStrings(Object target, string propertyPath, IList<string> values)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(propertyPath);
            property.arraySize = values.Count;
            for (var i = 0; i < values.Count; i++)
                property.GetArrayElementAtIndex(i).stringValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static GameObject Save(GameObject root, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out var success);
            Object.DestroyImmediate(root);
            if (!success) Debug.LogError($"[PrefabBuilder] Could not save {path}.");
            return prefab;
        }
    }
}
