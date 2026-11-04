using System.Collections.Generic;

namespace Ofuda.Core
{
    /// <summary>
    /// Everything that carries across stages in one run: souls, seals owned and equipped, slots,
    /// potions, special talismans, secrets found, scrolls, oath duels won, totals for the result
    /// screen. Lives for the whole session (static) and is reset from the title screen.
    /// </summary>
    public static class RunState
    {
        public static int Souls;
        public static readonly HashSet<string> Owned = new();
        public static readonly List<string> Equipped = new();
        public static int Slots = 3, SlotBuys;
        /// <summary>Special talismans unlocked (fire, bind ...); <see cref="Special"/> is the one on O.</summary>
        public static readonly List<Element> Specials = new();
        public static Element? Special;
        public static int Potions = 2, Shards, Ammo = 3, HealBonus;
        /// <summary>Shop items already bought (one-off upgrades).</summary>
        public static readonly HashSet<string> Bought = new();
        public static readonly List<string> Scrolls = new();
        /// <summary>Secret ids found per stage id.</summary>
        public static readonly Dictionary<string, List<string>> Secrets = new();
        public static readonly List<string> Oaths = new();
        public static int TotalParries, TotalPerfect, TotalExecutions, TotalHitsTaken;
        public static float TotalTime;
        public static readonly List<(string id, string grade)> Results = new();

        public static void Reset()
        {
            Souls = 0; Owned.Clear(); Equipped.Clear(); Slots = 3; SlotBuys = 0;
            Specials.Clear(); Special = null;
            Potions = 2; Shards = 0; Ammo = 3; HealBonus = 0;
            Bought.Clear(); Scrolls.Clear(); Secrets.Clear(); Oaths.Clear();
            TotalParries = TotalPerfect = TotalExecutions = TotalHitsTaken = 0; TotalTime = 0;
            Results.Clear();
        }

        public static List<string> SecretsOf(string stage)
        {
            if (!Secrets.TryGetValue(stage, out var l)) Secrets[stage] = l = new List<string>();
            return l;
        }
    }
}
