using Game.Core;
using Game.Enemies;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Boss bar at the bottom centre (prototype hud.ts): name, a thin health line, one segment per
    /// talisman the foe needs (red when whole, half-bright while partial, orange while the first
    /// one burns, flashing while sealed) and three knot diamonds. Hidden during the knot execution.
    /// </summary>
    public class BossBar : MonoBehaviour
    {
        public GameObject panel;
        public TMP_Text nameText;
        public string bossName = "안개 장수 오보로";
        [Tooltip("Shown for an oath-duel foe (not a boss).")]
        public string oathName = "붉은 매듭의 검객";

        [Header("Health line")]
        [Tooltip("Image Type Filled, Horizontal.")]
        public Image hpFill;

        [Header("Talisman segments")]
        [Tooltip("Hidden template; copies are laid out across segmentWidth.")]
        public BossSegment segmentTemplate;
        public float segmentWidth = 1040f, segmentGap = 12f;
        public Color sealColor = UiUtil.Hex(0xd8233a);
        public Color burnColor = UiUtil.Hex(0xff9a50);
        public Color sealedFlash = Color.white;
        [Range(0, 1)] public float partialAlpha = 0.55f;

        [Header("Knots (boss only)")]
        public Image[] knots = new Image[3];
        public Color knotOn = UiUtil.Hex(0xd8233a), knotOff = UiUtil.Hex(0x3a2a2a);

        UiPool<BossSegment> segs;
        Vector2 seg0;
        int laidOut = -1;

        void Awake() => Init();

        void Init()
        {
            if (segs != null) return;
            segs = new UiPool<BossSegment>(segmentTemplate);
            if (segmentTemplate) seg0 = segmentTemplate.Rect.anchoredPosition;
        }

        public void Hide() => UiUtil.Show(panel, false);

        /// <summary>Show the bar for <paramref name="e"/>, or hide it when null, dead or in its knot.</summary>
        Enemy shown;
        int knotsAtStart;

        public void Tick(Enemy e)
        {
            Init();
            bool on = e && !e.Removed && e.Alive() && e.State != "knot";
            UiUtil.Show(panel, on);
            if (!on) return;
            // knot pips: as many as this boss started with (the mid boss and 묵령 have two, the old boss three)
            if (e != shown) { shown = e; knotsAtStart = e.Knots; }
            knotsAtStart = Mathf.Max(knotsAtStart, e.Knots);

            // the stage knows who is standing there (the final boss, the wraith, the oath foe); the table names are the fallback
            var cd = Game.Stages.CampaignDirector.Instance;
            string stageName = cd ? cd.BossName : null;
            UiUtil.Text(nameText, !string.IsNullOrEmpty(stageName) ? stageName
                : e.IsBoss ? Game.Core.GameText.Get("boss.name", bossName) : Game.Core.GameText.Get("oath.name", oathName));
            if (hpFill) hpFill.fillAmount = Mathf.Clamp01(e.Hp / (float)Mathf.Max(1, e.MaxHp));

            int n = Mathf.Max(1, e.Req);
            float sw = (segmentWidth - segmentGap * (n - 1)) / n;
            bool sealedNow = e.State == "sealed";
            bool flash = Mathf.FloorToInt(GameClock.Real * 10) % 2 == 1;
            int per = Mathf.Max(1, CombatTuning.I.hitsPerSeal);
            for (int i = 0; i < n; i++)
            {
                var s = segs.Get(i);
                if (!s) break;
                if (laidOut != n)
                {
                    s.Rect.anchoredPosition = seg0 + new Vector2(i * (sw + segmentGap), 0);
                    s.Rect.sizeDelta = new Vector2(sw, s.Rect.sizeDelta.y);
                }
                float fill = i < e.Seals.Count ? 1f : i == e.Seals.Count ? e.Partial / (float)per : 0f;
                if (!s.fill) continue;
                s.fill.fillAmount = fill;
                bool burning = i == 0 && Burning(e) && !sealedNow;
                var c = sealedNow ? (flash ? sealedFlash : sealColor) : burning ? burnColor : sealColor;
                UiUtil.Tint(s.fill, c, fill < 1f ? partialAlpha : 1f);
            }
            segs.HideFrom(n);
            laidOut = n;

            for (int i = 0; i < knots.Length; i++)
            {
                if (!knots[i]) continue;
                UiUtil.Show(knots[i], e.IsBoss && i < knotsAtStart);
                knots[i].color = i < e.Knots ? knotOn : knotOff;
            }
        }

        // the oldest talisman is burning: colour that segment orange
        static bool Burning(Enemy e) => e.NextBurnAt > 0;
    }
}
