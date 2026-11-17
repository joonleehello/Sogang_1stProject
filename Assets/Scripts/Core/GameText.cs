using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Every on-screen sentence outside the conversations, read from <c>Resources/Text/game_text.csv</c>
    /// so it can be edited as a table (Excel works: save as "CSV UTF-8"). Columns: <c>key, text, memo</c>.
    /// Code asks by key and passes its built-in sentence as a fallback, so a missing row never breaks
    /// the game. In a text:
    /// <list type="bullet">
    /// <item><c>[베기]</c> and the other action names become the key for the chosen layout
    /// (J or Z, ...); <see cref="KeyTags"/> lists them.</item>
    /// <item><c>{0}</c>, <c>{1}</c> are numbers or names the game fills in (time, count, ...).</item>
    /// <item><c>\n</c> breaks the line.</item>
    /// </list>
    /// </summary>
    public static class GameText
    {
        public const string Path = "Text/game_text";

        /// <summary>Action names usable as [이름] in any text, and the action each one shows the key of.</summary>
        public static readonly (string tag, Act act)[] KeyTags =
        {
            ("왼쪽", Act.Left), ("오른쪽", Act.Right), ("위", Act.Up), ("아래", Act.Down),
            ("점프", Act.Jump), ("베기", Act.Attack), ("튕겨내기", Act.Parry), ("회피", Act.Dodge),
            ("부적", Act.Throw1), ("특수부적", Act.Throw2), ("처형", Act.Execute), ("환약", Act.Heal),
            ("확인", Act.Confirm), ("메뉴", Act.Back), ("행낭", Act.Bag), ("이전탭", Act.PrevTab), ("다음탭", Act.NextTab),
            ("궁극기", Act.Ultimate),
        };

        static Dictionary<string, string> table;

        /// <summary>The text for <paramref name="key"/>, or <paramref name="fallback"/> when the table has no such row.</summary>
        public static string Get(string key, string fallback)
        {
            if (table == null) Load();
            string s = table != null && table.TryGetValue(key, out var t) && !string.IsNullOrEmpty(t) ? t : fallback;
            return Keys(s);
        }

        /// <summary><see cref="Get"/> with {0}, {1}... filled in.</summary>
        public static string Format(string key, string fallback, params object[] args)
        {
            string s = Get(key, fallback);
            try { return string.Format(s, args); }
            catch (System.FormatException) { return s; }
        }

        public static bool Has(string key)
        {
            if (table == null) Load();
            return table != null && table.ContainsKey(key);
        }

        /// <summary>Read the table again (after editing it while the game runs).</summary>
        public static void Reload() => table = null;

        /// <summary>[베기] → the key for the chosen layout, \n → line break. Also used by the dialogue.</summary>
        public static string Keys(string s)
        {
            if (string.IsNullOrEmpty(s)) return s ?? "";
            if (s.Contains("\\n")) s = s.Replace("\\n", "\n");
            if (s.IndexOf('[') < 0) return s;
            var sb = new StringBuilder(s);
            foreach (var (tag, act) in KeyTags)
            {
                string mark = "[" + tag + "]";
                if (s.Contains(mark)) sb.Replace(mark, GameInput.KeyName(act));
            }
            // movement as one word: [이동] → "A D" or "← →"
            if (s.Contains("[이동]")) sb.Replace("[이동]", GameInput.KeyName(Act.Left) + " " + GameInput.KeyName(Act.Right));
            return sb.ToString();
        }

        static void Load()
        {
            TextAsset asset;
            // Unity forbids Resources.Load while it builds objects (field initializers): use the
            // built-in text this time and read the table on the next call
            try { asset = Resources.Load<TextAsset>(Path); }
            catch (UnityException) { table = null; return; }
            table = new Dictionary<string, string>();
            if (!asset) return;
            foreach (var row in CsvTable.Parse(asset.text))
            {
                if (CsvTable.Skip(row)) continue;
                string key = CsvTable.Col(row, 0);
                if (key == "key") continue;
                table[key] = row.Count > 1 ? row[1] : "";
            }
        }
    }
}
