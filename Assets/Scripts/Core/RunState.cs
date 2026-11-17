using System.Collections.Generic;

namespace Game.Core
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
        /// <summary>
        /// The ultimate (player key Ultimate, every PlayerTuning.ultCooldown seconds) is unlocked. Set it with
        /// <see cref="UnlockUltimate"/>: a Pickup of kind Ultimate, a DialogueTrigger with grantUltimate, or code.
        /// </summary>
        public static bool UltimateUnlocked;
        /// <summary>The dash (Act.Dodge) is earned in GameMap at the giant tree. Scenes that do not lock it ignore this.</summary>
        public static bool DashUnlocked;
        public static int TotalParries, TotalPerfect, TotalExecutions, TotalHitsTaken;
        public static float TotalTime;
        public static readonly List<(string id, string grade)> Results = new();

        public static void Reset()
        {
            Souls = 0; Owned.Clear(); Equipped.Clear(); Slots = 3; SlotBuys = 0;
            Specials.Clear(); Special = null;
            Potions = 2; Shards = 0; Ammo = 3; HealBonus = 0;
            Bought.Clear(); Scrolls.Clear(); Secrets.Clear(); Oaths.Clear();
            UltimateUnlocked = false; DashUnlocked = false;
            TotalParries = TotalPerfect = TotalExecutions = TotalHitsTaken = 0; TotalTime = 0;
            Results.Clear();
        }

        /// <summary>Unlock the ultimate for the rest of the run and in the current scene (the player passive "ultimate").</summary>
        public static void UnlockUltimate()
        {
            UltimateUnlocked = true;
            World.Passives.Add(UltimatePassive);
        }

        /// <summary>Unlock the dash for the rest of the run and in the current scene.</summary>
        public static void UnlockDash()
        {
            DashUnlocked = true;
            World.DashLocked = false;
        }

        /// <summary>World passive that lets the player use the ultimate in this scene.</summary>
        public const string UltimatePassive = "ultimate";

        public static List<string> SecretsOf(string stage)
        {
            if (!Secrets.TryGetValue(stage, out var l)) Secrets[stage] = l = new List<string>();
            return l;
        }
    }
}
