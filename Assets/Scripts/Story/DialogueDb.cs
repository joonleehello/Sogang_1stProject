using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Game.Story
{
    /// <summary>One line of a dialogue: who speaks, which face, what they say, and the choices that follow.</summary>
    public class DialogueLine
    {
        public string speaker;
        public string face;
        /// <summary>TMP rich text, already converted from the script's {red} markup.</summary>
        public string text;
        /// <summary>Choices shown instead of a speech bubble. Empty for a normal line.</summary>
        public readonly List<string> choices = new();
        public bool IsChoice => choices.Count > 0;
    }

    /// <summary>A named run of lines played in one go (one conversation).</summary>
    public class DialogueScript
    {
        public string id;
        public readonly List<DialogueLine> lines = new();
    }

    /// <summary>
    /// Every conversation in the game, read from <c>Resources/Dialogue/dialogue.csv</c> so the script can
    /// be edited as a table without touching code. Columns: <c>id, speaker, face, text, choices</c>.
    /// Rows with the same id are one conversation, in order. In <c>text</c>, <c>{word}</c> paints the word
    /// red (places, names, seals) and <c>\n</c> breaks the line. A row with <c>choices</c> (separated by
    /// <c>|</c>) is a choice line: the speaker's portrait steps forward and the choices replace the bubble.
    /// Lines starting with # are comments.
    /// </summary>
    public static class DialogueDb
    {
        public const string Path = "Dialogue/dialogue";
        /// <summary>Same red as the pause menu's chosen stroke and the hilt cord.</summary>
        public const string Red = "#C20D17";

        static Dictionary<string, DialogueScript> scripts;

        public static DialogueScript Get(string id)
        {
            if (scripts == null) Load();
            return scripts.TryGetValue(id, out var s) ? s : null;
        }

        public static IEnumerable<string> Ids
        {
            get { if (scripts == null) Load(); return scripts.Keys; }
        }

        /// <summary>Forget the parsed table so the next lookup reads the CSV again (after editing it in play mode).</summary>
        public static void Reload() => scripts = null;

        static void Load()
        {
            scripts = new Dictionary<string, DialogueScript>();
            var asset = Resources.Load<TextAsset>(Path);
            if (!asset) { Debug.LogWarning("[Game] dialogue table missing: Resources/" + Path + ".csv"); return; }
            var rows = ParseCsv(asset.text);
            for (int r = 0; r < rows.Count; r++)
            {
                var row = rows[r];
                if (row.Count == 0 || string.IsNullOrWhiteSpace(row[0]) || row[0].TrimStart().StartsWith("#")) continue;
                string id = row[0].Trim();
                if (r == 0 && id == "id") continue; // header
                if (!scripts.TryGetValue(id, out var s)) scripts[id] = s = new DialogueScript { id = id };
                var line = new DialogueLine
                {
                    speaker = Col(row, 1),
                    face = Col(row, 2),
                    text = Markup(Col(row, 3)),
                };
                foreach (var c in Col(row, 4).Split('|'))
                    if (!string.IsNullOrWhiteSpace(c)) line.choices.Add(Markup(c.Trim()));
                s.lines.Add(line);
            }
        }

        static string Col(List<string> row, int i) => i < row.Count ? row[i].Trim() : "";

        /// <summary><c>{word}</c> to red TMP rich text, <c>\n</c> to a line break.</summary>
        public static string Markup(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\n", "\n").Replace("{", $"<color={Red}>").Replace("}", "</color>");
        }

        /// <summary>RFC 4180 style: commas split, double quotes wrap a field that holds commas or line breaks, "" is a quote.</summary>
        static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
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
    }
}
