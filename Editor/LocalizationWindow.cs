using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using AugustoLib.Localization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace AugustoLib.EditorTools
{
    /// <summary>
    /// Localization tables in StreamingAssets: overview, validation (missing keys, empty values, mismatched
    /// placeholders), CSV import/export for translators, and installation of the library's own strings.
    /// </summary>
    public sealed class LocalizationWindow : EditorWindow
    {
        sealed class Issue
        {
            public string Language;
            public string Key;
            public string Message;
        }

        Dictionary<string, Dictionary<string, string>> _tables = new();
        List<Issue> _issues = new();
        string _newLanguage = "";
        string _search = "";
        Vector2 _scroll;

        [MenuItem("Tools/AugustoLib/Localization", priority = 22)]
        public static void Open() => GetWindow<LocalizationWindow>("Localization").Show();

        static AugustoLibConfig Config => AugustoLibSetup.ConfigOrDefaults();
        public static string Folder => Path.Combine("Assets", "StreamingAssets", Config.localizationFolder);
        static string DefaultLanguage => Config.defaultLanguage;

        void OnEnable() => Reload();
        void OnFocus() => Reload();

        void Reload()
        {
            _tables = LoadTables();
            _issues = Validate(_tables, DefaultLanguage);
            Repaint();
        }

        // ------------------------------------------------------------------ IO

        public static Dictionary<string, Dictionary<string, string>> LoadTables()
        {
            var tables = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(Folder)) return tables;

            foreach (var file in Directory.GetFiles(Folder, "*.json"))
            {
                if (string.Equals(Path.GetFileName(file), StreamingAssetsLocalizationSource.IndexFileName, StringComparison.OrdinalIgnoreCase))
                    continue;
                try { tables[Path.GetFileNameWithoutExtension(file)] = LocalizationJson.Flatten(JObject.Parse(File.ReadAllText(file))); }
                catch (Exception e) { Debug.LogError($"[Localization] {file}: {e.Message}"); }
            }
            return tables;
        }

        public static void WriteTable(string language, Dictionary<string, string> table)
        {
            Directory.CreateDirectory(Folder);
            var path = Path.Combine(Folder, language + ".json");
            File.WriteAllText(path, LocalizationJson.ToJson(table).ToString(Formatting.Indented), new UTF8Encoding(false));
        }

        // ------------------------------------------------------------------ Validation

        static readonly Regex Placeholder = new(@"\{([A-Za-z0-9_]+)(?::[^}]*)?\}", RegexOptions.Compiled);

        static List<Issue> Validate(Dictionary<string, Dictionary<string, string>> tables, string defaultLanguage)
        {
            var issues = new List<Issue>();
            if (!tables.TryGetValue(defaultLanguage, out var reference))
            {
                if (tables.Count > 0)
                    issues.Add(new Issue { Language = defaultLanguage, Key = "", Message = "Default language file is missing." });
                return issues;
            }

            foreach (var (language, table) in tables)
            {
                foreach (var (key, value) in reference)
                {
                    if (string.Equals(language, defaultLanguage, StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.IsNullOrWhiteSpace(value))
                            issues.Add(new Issue { Language = language, Key = key, Message = "Empty value." });
                        continue;
                    }

                    if (!table.TryGetValue(key, out var translated))
                    {
                        issues.Add(new Issue { Language = language, Key = key, Message = "Missing." });
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(translated))
                        issues.Add(new Issue { Language = language, Key = key, Message = "Empty value." });
                    else if (!Placeholders(value).SetEquals(Placeholders(translated)))
                        issues.Add(new Issue { Language = language, Key = key, Message = $"Placeholders differ: '{translated}'" });
                }

                if (!string.Equals(language, defaultLanguage, StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var key in table.Keys.Where(k => !reference.ContainsKey(k)))
                        issues.Add(new Issue { Language = language, Key = key, Message = $"Not in '{defaultLanguage}' (unused?)." });
                }
            }
            return issues;
        }

        static HashSet<string> Placeholders(string text) =>
            new(Placeholder.Matches(text ?? string.Empty).Select(m => m.Groups[1].Value));

        // ------------------------------------------------------------------ GUI

        void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Reload", EditorStyles.toolbarButton, GUILayout.Width(55))) Reload();
                if (GUILayout.Button("Open Folder", EditorStyles.toolbarButton, GUILayout.Width(80)))
                {
                    Directory.CreateDirectory(Folder);
                    EditorUtility.RevealInFinder(Folder + "/");
                }
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Import CSV…", EditorStyles.toolbarButton)) ImportCsv();
                using (new EditorGUI.DisabledScope(_tables.Count == 0))
                    if (GUILayout.Button("Export CSV…", EditorStyles.toolbarButton)) ExportCsv();
            }

            EditorGUILayout.LabelField("Folder", Folder);
            EditorGUILayout.LabelField("Default language", DefaultLanguage);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Languages", EditorStyles.boldLabel);
            if (_tables.Count == 0)
                EditorGUILayout.HelpBox("No localization files yet. Install the library strings or add a language.", MessageType.Info);

            foreach (var (language, table) in _tables.OrderBy(t => t.Key))
            {
                var problems = _issues.Count(i => string.Equals(i.Language, language, StringComparison.OrdinalIgnoreCase));
                table.TryGetValue(StreamingAssetsLocalizationSource.LanguageNameKey, out var name);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"{language}  {name}", GUILayout.Width(220));
                    EditorGUILayout.LabelField($"{table.Count} keys", GUILayout.Width(80));
                    EditorGUILayout.LabelField(problems == 0 ? "✓" : $"{problems} issue(s)", problems == 0 ? EditorStyles.label : EditorStyles.boldLabel);
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                _newLanguage = EditorGUILayout.TextField("New language code", _newLanguage);
                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_newLanguage) || _tables.ContainsKey(_newLanguage.Trim())))
                {
                    if (GUILayout.Button("Add", GUILayout.Width(60)))
                    {
                        AddLanguage(_newLanguage.Trim());
                        _newLanguage = "";
                        GUI.FocusControl(null);
                    }
                }
            }

            if (GUILayout.Button("Install / Update Library Strings"))
                InstallLibraryStrings(true);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"Issues ({_issues.Count})", EditorStyles.boldLabel);
            _search = EditorGUILayout.TextField("Filter", _search);

            using var scroll = new EditorGUILayout.ScrollViewScope(_scroll);
            _scroll = scroll.scrollPosition;
            foreach (var issue in _issues.Where(Matches).Take(500))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(issue.Language, GUILayout.Width(60));
                    EditorGUILayout.SelectableLabel(issue.Key, GUILayout.Width(280), GUILayout.Height(EditorGUIUtility.singleLineHeight));
                    EditorGUILayout.LabelField(issue.Message);
                }
            }
        }

        bool Matches(Issue issue) =>
            string.IsNullOrEmpty(_search) ||
            issue.Key.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0 ||
            issue.Language.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0;

        // ------------------------------------------------------------------ Actions

        void AddLanguage(string code)
        {
            var table = new Dictionary<string, string> { [StreamingAssetsLocalizationSource.LanguageNameKey] = LanguageCodes.GetNativeName(code) };
            if (LibraryStrings.Tables.TryGetValue(code, out var builtIn))
                foreach (var pair in builtIn) table[pair.Key] = pair.Value;
            WriteTable(code, table);
            AssetDatabase.Refresh();
            Reload();
        }

        /// <summary>Adds library keys that are missing from the project's tables (never overwrites).</summary>
        public static int InstallLibraryStrings(bool log)
        {
            var tables = LoadTables();
            var added = 0;

            // Always install the default language and English/Portuguese; other existing languages get the English
            // text for missing keys only when a built-in table does not exist for them (so they show up as "to translate").
            var languages = new HashSet<string>(tables.Keys, StringComparer.OrdinalIgnoreCase) { DefaultLanguage };
            foreach (var code in LibraryStrings.Tables.Keys) languages.Add(code);

            foreach (var language in languages)
            {
                if (!tables.TryGetValue(language, out var table))
                    table = new Dictionary<string, string>();

                if (!LibraryStrings.Tables.TryGetValue(language, out var source))
                {
                    // Unknown language: only add its display name; validation will report the missing keys.
                    if (!table.ContainsKey(StreamingAssetsLocalizationSource.LanguageNameKey))
                    {
                        table[StreamingAssetsLocalizationSource.LanguageNameKey] = LanguageCodes.GetNativeName(language);
                        added++;
                        WriteTable(language, table);
                    }
                    continue;
                }

                var before = table.Count;
                foreach (var pair in source)
                    if (!table.ContainsKey(pair.Key))
                        table[pair.Key] = pair.Value;

                if (table.Count != before || !File.Exists(Path.Combine(Folder, language + ".json")))
                {
                    added += table.Count - before;
                    WriteTable(language, table);
                }
            }

            AssetDatabase.Refresh();
            if (log) Debug.Log($"[Localization] Installed library strings: {added} key(s) added in {Folder}.");
            return added;
        }

        void ImportCsv()
        {
            var path = EditorUtility.OpenFilePanel("Import localization CSV", "", "csv");
            if (string.IsNullOrEmpty(path)) return;

            LocalizationCsv.Document document;
            try { document = LocalizationCsv.Parse(File.ReadAllText(path)); }
            catch (Exception e)
            {
                EditorUtility.DisplayDialog("Import CSV", $"Could not parse the file:\n{e.Message}", "OK");
                return;
            }

            if (document.Languages.Count == 0)
            {
                EditorUtility.DisplayDialog("Import CSV", "The first row must be: key, <language codes...>", "OK");
                return;
            }

            var replace = EditorUtility.DisplayDialogComplex("Import CSV",
                $"{document.Keys.Count} keys × {document.Languages.Count} languages ({string.Join(", ", document.Languages)}).\n\n" +
                "Merge: CSV values overwrite matching keys, other keys are kept.\nReplace: the files contain exactly the CSV keys.",
                "Merge", "Cancel", "Replace");
            if (replace == 1) return;

            var tables = LoadTables();
            foreach (var language in document.Languages)
            {
                var incoming = document.Tables[language];
                var table = replace == 2 || !tables.TryGetValue(language, out var existing) ? new Dictionary<string, string>() : existing;
                foreach (var pair in incoming)
                    if (!string.IsNullOrEmpty(pair.Value)) table[pair.Key] = pair.Value;
                WriteTable(language, table);
            }

            AssetDatabase.Refresh();
            Reload();
        }

        void ExportCsv()
        {
            var path = EditorUtility.SaveFilePanel("Export localization CSV", "", "localization.csv", "csv");
            if (string.IsNullOrEmpty(path)) return;

            // Default language first so translators see the source text next to the key.
            var languages = _tables.Keys
                .OrderBy(l => string.Equals(l, DefaultLanguage, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(l => l)
                .ToList();
            File.WriteAllText(path, LocalizationCsv.Write(languages, _tables), new UTF8Encoding(true));
            EditorUtility.RevealInFinder(path);
        }
    }
}
