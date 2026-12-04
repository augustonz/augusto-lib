using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace AugustoLib.Localization
{
    /// <summary>
    /// Spreadsheet interchange. Format: first row is <c>key,en,pt-BR,...</c>; every following row is a key and its
    /// translations. Supports quoted fields with commas, quotes ("") and line breaks, as exported by Google Sheets/Excel.
    /// </summary>
    public static class LocalizationCsv
    {
        public sealed class Document
        {
            public readonly List<string> Languages = new();

            /// <summary>language → (key → text)</summary>
            public readonly Dictionary<string, Dictionary<string, string>> Tables = new();

            /// <summary>Keys in file order.</summary>
            public readonly List<string> Keys = new();
        }

        public static Document Parse(string csv, char separator = ',')
        {
            var rows = ParseRows(csv, separator);
            var document = new Document();
            if (rows.Count == 0)
                return document;

            var header = rows[0];
            for (var c = 1; c < header.Count; c++)
            {
                var code = header[c].Trim();
                if (string.IsNullOrEmpty(code)) continue;
                document.Languages.Add(code);
                document.Tables[code] = new Dictionary<string, string>(StringComparer.Ordinal);
            }

            for (var r = 1; r < rows.Count; r++)
            {
                var row = rows[r];
                if (row.Count == 0) continue;

                var key = row[0].Trim();
                if (string.IsNullOrEmpty(key) || key.StartsWith("#")) continue;

                if (!document.Keys.Contains(key))
                    document.Keys.Add(key);

                for (var c = 1; c < header.Count; c++)
                {
                    var code = header[c].Trim();
                    if (!document.Tables.TryGetValue(code, out var table)) continue;
                    var text = c < row.Count ? row[c] : string.Empty;
                    if (!string.IsNullOrEmpty(text))
                        table[key] = text;
                }
            }

            return document;
        }

        public static string Write(IReadOnlyList<string> languages, IReadOnlyDictionary<string, Dictionary<string, string>> tables, char separator = ',')
        {
            var keys = tables.Values.SelectMany(t => t.Keys).Distinct().OrderBy(k => k, StringComparer.Ordinal).ToList();
            var sb = new StringBuilder();

            sb.Append("key");
            foreach (var language in languages)
                sb.Append(separator).Append(Escape(language, separator));
            sb.Append('\n');

            foreach (var key in keys)
            {
                sb.Append(Escape(key, separator));
                foreach (var language in languages)
                {
                    tables.TryGetValue(language, out var table);
                    string text = null;
                    table?.TryGetValue(key, out text);
                    sb.Append(separator).Append(Escape(text ?? string.Empty, separator));
                }
                sb.Append('\n');
            }

            return sb.ToString();
        }

        static string Escape(string value, char separator)
        {
            if (value.IndexOfAny(new[] { separator, '"', '\n', '\r' }) < 0)
                return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        static List<List<string>> ParseRows(string csv, char separator)
        {
            var rows = new List<List<string>>();
            if (string.IsNullOrEmpty(csv)) return rows;

            var row = new List<string>();
            var field = new StringBuilder();
            var inQuotes = false;
            var i = 0;

            if (csv[0] == '﻿') i = 1; // BOM

            for (; i < csv.Length; i++)
            {
                var c = csv[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < csv.Length && csv[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        field.Append(c);
                    }
                    continue;
                }

                if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == separator)
                {
                    row.Add(field.ToString());
                    field.Clear();
                }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n') i++;
                    row.Add(field.ToString());
                    field.Clear();
                    if (row.Count > 1 || row[0].Length > 0) rows.Add(row);
                    row = new List<string>();
                }
                else
                {
                    field.Append(c);
                }
            }

            if (field.Length > 0 || row.Count > 0)
            {
                row.Add(field.ToString());
                rows.Add(row);
            }

            return rows;
        }
    }
}
