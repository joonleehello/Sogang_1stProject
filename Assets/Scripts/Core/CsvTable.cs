using System.Collections.Generic;
using System.Text;

namespace Game.Core
{
    /// <summary>
    /// The CSV the text tables are written in (the dialogue and the game text): commas split, double
    /// quotes wrap a field that holds commas or line breaks, "" is a quote. A UTF-8 byte order mark
    /// (Excel's "CSV UTF-8" saves one) is ignored, so the files can be edited in Excel.
    /// </summary>
    public static class CsvTable
    {
        public static List<List<string>> Parse(string text)
        {
            var rows = new List<List<string>>();
            if (string.IsNullOrEmpty(text)) return rows;
            if (text[0] == '﻿') text = text.Substring(1);
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                        else quoted = false;
                    }
                    else cell.Append(c);
                    continue;
                }
                switch (c)
                {
                    case '"': quoted = true; break;
                    case ',': row.Add(cell.ToString()); cell.Clear(); break;
                    case '\r': break;
                    case '\n': row.Add(cell.ToString()); cell.Clear(); rows.Add(row); row = new List<string>(); break;
                    default: cell.Append(c); break;
                }
            }
            if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
            return rows;
        }

        public static string Col(List<string> row, int i) => i < row.Count ? row[i].Trim() : "";

        /// <summary>Comment rows start with #, blank rows have an empty first cell.</summary>
        public static bool Skip(List<string> row) => row.Count == 0 || string.IsNullOrWhiteSpace(row[0]) || row[0].TrimStart().StartsWith("#");
    }
}
