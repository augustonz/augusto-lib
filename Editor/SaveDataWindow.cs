using System;
using System.Collections.Generic;
using System.IO;
using AugustoLib.Save;
using AugustoLib.Settings;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace AugustoLib.EditorTools
{
    /// <summary>Lists save slots and the settings file; view their JSON, delete them or open their folder.</summary>
    public sealed class SaveDataWindow : EditorWindow
    {
        IReadOnlyList<SaveSlotInfo> _slots = Array.Empty<SaveSlotInfo>();
        string _selected;
        string _json;
        Vector2 _listScroll;
        Vector2 _jsonScroll;
        bool _isSettings;

        [MenuItem("Tools/AugustoLib/Save Data", priority = 21)]
        public static void Open() => GetWindow<SaveDataWindow>("Save Data").Show();

        static SaveSystem CreateSystem()
        {
            // Built from the config every time so edits to the config are picked up (SaveSystem.Default is runtime state).
            var config = AugustoLibSetup.ConfigOrDefaults();
            return new SaveSystem(new FileSaveStorage(config.saveFolder, config.saveExtension, config.keepBackups), SaveSystemOptions.FromConfig(config));
        }

        static string SettingsPath => Path.Combine(Application.persistentDataPath, AugustoLibSetup.ConfigOrDefaults().settingsFileName);

        void OnEnable() => RefreshList();
        void OnFocus() => RefreshList();

        void RefreshList()
        {
            try { _slots = CreateSystem().GetSlots(); }
            catch (Exception e)
            {
                _slots = Array.Empty<SaveSlotInfo>();
                Debug.LogWarning($"[SaveData] {e.Message}");
            }
            Repaint();
        }

        void OnGUI()
        {
            var config = AugustoLibSetup.ConfigOrDefaults();
            var folder = new FileSaveStorage(config.saveFolder, config.saveExtension).Folder;

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(60))) RefreshList();
                if (GUILayout.Button("Open Folder", EditorStyles.toolbarButton, GUILayout.Width(80)))
                {
                    Directory.CreateDirectory(folder);
                    EditorUtility.RevealInFinder(folder + "/");
                }
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(_slots.Count == 0))
                {
                    if (GUILayout.Button("Delete All Saves", EditorStyles.toolbarButton) &&
                        EditorUtility.DisplayDialog("Delete all saves", $"Delete {_slots.Count} save slot(s) in\n{folder}?", "Delete", "Cancel"))
                    {
                        var system = CreateSystem();
                        foreach (var slot in _slots) system.Delete(slot.Slot);
                        ClearSelection();
                        RefreshList();
                    }
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawList();
                DrawDetails();
            }
        }

        void DrawList()
        {
            using var scroll = new EditorGUILayout.ScrollViewScope(_listScroll, GUILayout.Width(260));
            _listScroll = scroll.scrollPosition;

            EditorGUILayout.LabelField("Settings", EditorStyles.boldLabel);
            var settingsExists = File.Exists(SettingsPath);
            using (new EditorGUI.DisabledScope(!settingsExists))
            {
                if (GUILayout.Toggle(_isSettings, settingsExists ? Path.GetFileName(SettingsPath) : "(no settings file)", "Button"))
                {
                    if (!_isSettings) SelectSettings();
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"Save slots ({_slots.Count})", EditorStyles.boldLabel);
            if (_slots.Count == 0)
                EditorGUILayout.LabelField("No saves.", EditorStyles.miniLabel);

            foreach (var slot in _slots)
            {
                var label = $"{slot.Slot}\n<size=9>v{slot.DataVersion} · {slot.SavedAtUtc.ToLocalTime():g} · {EditorUtility.FormatBytes(slot.SizeBytes)}{(slot.Compressed ? " · gz" : "")}{(slot.Encrypted ? " · aes" : "")}</size>";
                var style = new GUIStyle("Button") { richText = true, alignment = TextAnchor.MiddleLeft, wordWrap = true };
                var selected = !_isSettings && _selected == slot.Slot;
                if (GUILayout.Toggle(selected, label, style, GUILayout.MinHeight(34)) && !selected)
                    SelectSlot(slot.Slot);
            }
        }

        void DrawDetails()
        {
            using (new EditorGUILayout.VerticalScope())
            {
                if (_selected == null)
                {
                    EditorGUILayout.HelpBox("Select a save slot or the settings file.", MessageType.Info);
                    return;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(_isSettings ? "Settings" : _selected, EditorStyles.boldLabel);
                    if (GUILayout.Button("Copy JSON", GUILayout.Width(80))) EditorGUIUtility.systemCopyBuffer = _json;
                    if (GUILayout.Button("Delete", GUILayout.Width(60))) DeleteSelected();
                }

                using var scroll = new EditorGUILayout.ScrollViewScope(_jsonScroll);
                _jsonScroll = scroll.scrollPosition;
                EditorGUILayout.SelectableLabel(_json ?? "(unreadable)", EditorStyles.textArea, GUILayout.ExpandHeight(true));
            }
        }

        void SelectSlot(string slot)
        {
            _isSettings = false;
            _selected = slot;
            _json = CreateSystem().TryReadRawJson(slot, out var raw) ? Pretty(raw) : "Could not read this slot (corrupted, or encrypted with another key).";
        }

        void SelectSettings()
        {
            _isSettings = true;
            _selected = SettingsPath;
            try { _json = Pretty(File.ReadAllText(SettingsPath)); }
            catch (Exception e) { _json = e.Message; }
        }

        void DeleteSelected()
        {
            if (!EditorUtility.DisplayDialog("Delete", $"Delete {(_isSettings ? "the settings file" : $"save slot '{_selected}'")}?", "Delete", "Cancel"))
                return;

            if (_isSettings)
            {
                if (EditorApplication.isPlaying && GameSettings.IsInitialized) GameSettings.Store.DeleteFile();
                else File.Delete(SettingsPath);
            }
            else
            {
                CreateSystem().Delete(_selected);
            }

            ClearSelection();
            RefreshList();
        }

        void ClearSelection()
        {
            _selected = null;
            _json = null;
            _isSettings = false;
        }

        static string Pretty(string json)
        {
            try { return JToken.Parse(json).ToString(Newtonsoft.Json.Formatting.Indented); }
            catch { return json; }
        }
    }
}
