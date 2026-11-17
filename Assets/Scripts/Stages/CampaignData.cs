using System.Collections.Generic;
using Game.Core;
using Game.Combat;
using Game.Enemies;

namespace Game.Stages
{
    /// <summary>One entry of the stage list on the map tab (prototype STAGES).</summary>
    public class StageEntry
    {
        public readonly string id;
        readonly string fallbackName;
        /// <summary>From the game text table (map.&lt;id&gt;), else the name written here.</summary>
        public string name => GameText.Get("map." + id, fallbackName);
        public readonly int secrets;
        public readonly bool oath;
        public StageEntry(string id, string name, int secrets, bool oath) { this.id = id; fallbackName = name; this.secrets = secrets; this.oath = oath; }
    }

    /// <summary>One shrine offering (prototype SHOP). <see cref="max"/> = times it can be bought.</summary>
    public class ShopEntry
    {
        public readonly string id, icon;
        readonly string fallbackName;
        /// <summary>From the game text table (shop.&lt;id&gt;), else the name written here.</summary>
        public string name => GameText.Get("shop." + id, fallbackName);
        public readonly int cost, max;
        public ShopEntry(string id, string name, int cost, string icon, int max = 1) { this.id = id; fallbackName = name; this.cost = cost; this.icon = icon; this.max = max; }
    }

    /// <summary>
    /// Campaign tables from campaign.ts: the stage list, scroll names, souls per kill and the shrine shop.
    /// The seal catalogue and talisman names live in <see cref="Seals"/> (Combat).
    /// </summary>
    public static class CampaignData
    {
        public static readonly StageEntry[] Stages =
        {
            new("s1", "一. 황금빛 대숲", 2, true),
            new("s2", "二. 해 질 녘 돌계단 (간이판)", 2, false),
            new("s3", "三. 밤의 신사 (간이판)", 2, false),
            new("boss", "朧. 안개 장수 오보로", 0, false),
        };

        /// <summary>Scroll id to its name in the bag.</summary>
        public static readonly Dictionary<string, string> Scrolls = new()
        {
            ["scroll1"] = "옛 두루마리 하나",
            ["scroll3"] = "옛 두루마리 둘",
        };

        /// <summary>Souls for a kill (elites and the boss give none).</summary>
        public static int SoulsFor(EnemyKind k) => k switch
        {
            EnemyKind.Swordsman => 30,
            EnemyKind.Thrower => 25,
            EnemyKind.Leaper => 30,
            EnemyKind.Monk => 45,
            _ => 0,
        };

        public static readonly ShopEntry[] Shop =
        {
            new("slot", "인장 칸 +1", 300, "slot", 2),
            new("heal", "환약 효과 +15", 200, "gourd"),
            new("ammo", "부적 묶음 +1", 150, "pouch"),
            new("parryHeal", "튕겨내기 회복", 250, "sword"),
            new("seal_swift", "인장 '날랜 발'", 180, "seal_swift"),
            new("seal_slowBurn", "인장 '느린 불씨'", 160, "seal_slowBurn"),
        };

        public static ShopEntry ShopById(string id)
        {
            foreach (var s in Shop) if (s.id == id) return s;
            return null;
        }

        /// <summary>Prototype element id ("fire") from the enum.</summary>
        public static string ElId(Element e) => e.ToString().ToLowerInvariant();

        /// <summary>Element from a prototype id ("fire", "bind" ...). Basic if unknown.</summary>
        public static Element ParseEl(string id) => System.Enum.TryParse<Element>(id, true, out var e) ? e : Element.Basic;

        /// <summary>"m분 ss초" (prototype fmtTime).</summary>
        public static string FmtTime(float s)
        {
            int m = UnityEngine.Mathf.FloorToInt(s / 60f), r = UnityEngine.Mathf.FloorToInt(s % 60f);
            return GameText.Format("time.minsec", "{0}분 {1:00}초", m, r);
        }
    }
}
