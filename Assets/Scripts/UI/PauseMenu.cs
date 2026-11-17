using System.Collections.Generic;
using Game.Core;
using TMPro;
using UnityEngine;
using Game.Rendering;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Esc pause menu. Opening plays a short sequence on real time: the game behind dims and turns to
    /// grey ink from the edges inward (<see cref="PauseGrey"/>), ink bleeds in from the screen edges, a sword flies in and sticks with a blood splash
    /// and a shake, then the options appear one by one, each on a brush stroke painted left to right. Up and Down choose, Enter confirms,
    /// Esc closes. Game time is paused while it is open. The pictures are Images in the HUD prefab;
    /// this only moves and fades them. <see cref="Hud"/> opens it and forwards the input.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        [System.Serializable]
        public class Row
        {
            public RectTransform root;
            [Tooltip("Image Type Filled, Horizontal: painted in from the left.")]
            public Image stroke;
            public TMP_Text label;
        }

        public enum Choice { Resume, Bag, Title, Quit }

        [Header("Parts")]
        public GameObject panel;
        [Tooltip("Flat, light darkening over the whole screen.")]
        public Image dim;
        [Tooltip("Ink that bleeds in from the screen edges (material Game/UIInkReveal, animated through _Progress).")]
        public Image inkEdge;
        [Tooltip("Moves with the shake; everything except the dim sits under it.")]
        public RectTransform shakeRoot;
        [Tooltip("The sword picture, pivot at the tip. It is longer than the screen, so the tip and the ground it sticks in sit below the bottom edge.")]
        public RectTransform sword;
        [Tooltip("Faint glow around the lower blade, a child of the sword. Fades with it.")]
        public Graphic swordGlow;
        [Range(0, 1)] public float swordGlowAlpha = 0.22f;
        [Tooltip("The painted red cord and tassel, cut off the sword picture and drawn as a bending strip. Pivot where the cord leaves the hilt.")]
        public UiTassel tassel;
        public Image splash;
        public List<Row> rows = new();

        [Header("Look")]
        [Range(0, 1)] public float dimAlpha = 0.3f;
        [Range(0, 1)] public float inkEdgeAlpha = 0.95f;
        [Tooltip("Seconds for the grey to spread from the screen edges to the middle.")]
        public float greyTime = 1.2f;
        [Tooltip("Blood splash: size it bursts out to (overshoot), then settles to 1; final opacity.")]
        public float splashBurst = 1.12f, splashAlpha = 0.8f;
        [Tooltip("Charcoal rather than pure black, so the strokes still read over the black ground.")]
        public Color strokeColor = new(0.2f, 0.18f, 0.17f, 0.95f);
        [Tooltip("Blood red, the same as the hilt cord and the splash.")]
        public Color strokeSelected = UiUtil.Hex(0xc20d17);
        public Color labelColor = UiUtil.Hex(0xe9e2d6), labelSelected = Color.white;
        [Tooltip("The chosen row slides this far right (px).")]
        public float selectedShift = 26f;

        [Header("Timing (real seconds)")]
        public float dimTime = 0.15f;
        [Tooltip("Seconds for the ink to soak in from the edges. It slows down as it spreads, like a real bleed.")]
        public float inkEdgeTime = 1.1f;
        public float swordDelay = 0.04f, swordFlight = 0.13f;
        [Tooltip("Where the sword starts, relative to where it sticks (px).")]
        public Vector2 swordFrom = new(1250f, 1750f);
        public float swordFromAngle = -30f, swordAngle = 8f;
        [Tooltip("Wobble around the tip after it sticks. The sword is long, so a few degrees is a big swing at the hilt.")]
        public float wobbleDeg = 3.3f, wobbleFreq = 55f, wobbleDecay = 11f;
        public float shakePx = 16f, shakeTime = 0.28f;
        [Tooltip("Tassel: wind lift at rest and while the sword flies (deg at the free end).")]
        public float tasselWind = 50f, tasselFlight = 72f;
        public float rowsStart = 0.27f, rowStagger = 0.07f, strokeTime = 0.14f, labelTime = 0.12f;
        public float closeTime = 0.12f;

        readonly List<Choice> choices = new();
        Vector2 swordRest;
        Vector2[] rowRest;
        float[] labelX;
        float t = -1, closeT = -1, impactT = -1;
        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        Material inkMat;
        int sel;
        bool init;

        public bool IsOpen => panel && panel.activeSelf;

        void Init()
        {
            if (init) return;
            init = true;
            if (sword) swordRest = sword.anchoredPosition;
            rowRest = new Vector2[rows.Count]; labelX = new float[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].root) rowRest[i] = rows[i].root.anchoredPosition;
                if (rows[i].label) labelX[i] = rows[i].label.rectTransform.anchoredPosition.x;
            }
            // each menu gets its own copy of the ink material so the reveal can be animated
            if (inkEdge && inkEdge.material) inkEdge.material = inkMat = new Material(inkEdge.material);
            UiUtil.Show(panel, false);
        }

        void OnDisable() => PauseGrey.Progress = 0;

        void Awake() => Init();

        /// <summary>Open with these choices (top to bottom). Extra rows are hidden.</summary>
        public void Open(IList<Choice> list)
        {
            Init();
            choices.Clear(); choices.AddRange(list);
            for (int i = 0; i < rows.Count; i++)
            {
                bool on = i < choices.Count;
                UiUtil.Show(rows[i].root, on);
                if (on) UiUtil.Text(rows[i].label, Label(choices[i]));
            }
            sel = 0; t = 0; closeT = -1; impactT = -1;
            UiUtil.Show(panel, true);
            GameClock.Paused = true;
            GameInput.ClearPresses();
            Sfx.MenuWhoosh();
            Tick(0);
        }

        public void Close()
        {
            if (!IsOpen || closeT >= 0) return;
            closeT = 0;
            Sfx.Ui();
        }

        static string Label(Choice c) => c switch
        {
            Choice.Resume => GameText.Get("pause.resume", "계속하기"),
            Choice.Bag => GameText.Get("pause.bag", "행낭"),
            Choice.Title => GameText.Get("pause.title", "타이틀로"),
            _ => GameText.Get("pause.quit", "게임 종료"),
        };

        /// <summary>Reads Up, Down, Enter and Esc. Returns the chosen option once, or null.</summary>
        public Choice? HandleInput()
        {
            if (!IsOpen || closeT >= 0) return null;
            float now = GameClock.Now;
            if (GameInput.Take(Act.Back, now)) { Close(); return null; }
            // let the sword land before the options take input
            if (t < rowsStart) return null;
            int n = choices.Count;
            // mouse: hovering a row selects it, a click confirms it
            int hover = UiPointer.Hit(rows, n, r => r.root);
            if (hover >= 0 && UiPointer.Moved && hover != sel) { sel = hover; Sfx.Ui(); }
            bool click = hover >= 0 && UiPointer.Clicked;
            if (click) sel = hover;
            if (click || GameInput.Take(Act.Confirm, now))
            {
                var c = choices[sel];
                Sfx.Ui();
                if (c == Choice.Resume) { Close(); return null; }
                HideNow();
                return c;
            }
            if (GameInput.Take(Act.Up, now)) { sel = (sel + n - 1) % n; Sfx.Ui(); }
            else if (GameInput.Take(Act.Down, now)) { sel = (sel + 1) % n; Sfx.Ui(); }
            return null;
        }

        /// <summary>Hide at once and give the game back its time (for choices that move on).</summary>
        public void HideNow()
        {
            PauseGrey.Progress = 0;
            UiUtil.Show(panel, false);
            t = -1; closeT = -1;
            GameClock.Paused = false;
            GameInput.ClearPresses();
        }

        public void Tick(float dt)
        {
            if (!IsOpen) return;
            t += dt;
            float fade = 1f;
            if (closeT >= 0)
            {
                closeT += dt;
                fade = 1f - Mathf.Clamp01(closeT / closeTime);
                if (closeT >= closeTime) { HideNow(); return; }
            }

            float dk = EaseOut(Mathf.Clamp01(t / dimTime)) * fade;
            UiUtil.Alpha(dim, dimAlpha * dk);
            // grey creeps in from the edges, slowing down as it reaches the middle; on close it fades with the rest
            float gk = Mathf.Clamp01(t / greyTime);
            PauseGrey.Progress = (1f - Mathf.Pow(1f - gk, 2.2f)) * fade;
            if (inkEdge)
            {
                // fast at first, then slower and slower as the ink thins out
                float ik = Mathf.Clamp01(t / inkEdgeTime);
                if (inkMat) inkMat.SetFloat(ProgressId, 1f - Mathf.Pow(1f - ik, 2.6f));
                UiUtil.Alpha(inkEdge, inkEdgeAlpha * fade);
            }

            // sword: accelerates in tip first, then sticks and wobbles around the tip
            float st = (t - swordDelay) / swordFlight;
            if (sword)
            {
                var img = sword.GetComponent<Graphic>();
                if (swordGlow) UiUtil.Alpha(swordGlow, st < 0 ? 0 : swordGlowAlpha * fade);
                if (st < 0) UiUtil.Alpha(img, 0);
                else if (st < 1)
                {
                    float k = st * st;
                    sword.anchoredPosition = swordRest + swordFrom * (1 - k);
                    sword.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(swordFromAngle, swordAngle, k));
                    UiUtil.Alpha(img, fade);
                }
                else
                {
                    if (impactT < 0) { impactT = t; Sfx.MenuThunk(); }
                    float it = t - impactT;
                    float wob = wobbleDeg * Mathf.Sin(it * wobbleFreq) * Mathf.Exp(-it * wobbleDecay);
                    sword.anchoredPosition = swordRest;
                    sword.localRotation = Quaternion.Euler(0, 0, swordAngle + wob);
                    UiUtil.Alpha(img, fade);
                }
            }

            float since = impactT >= 0 ? t - impactT : -1;
            if (tassel)
            {
                UiUtil.Alpha(tassel, st < 0 ? 0 : fade);
                // streams back while the sword flies, whips at the impact, then flutters in the wind
                float settle = since < 0 ? 1f : Mathf.Exp(-since * 2.5f);
                tassel.lift = Mathf.Lerp(tasselWind, tasselFlight, settle);
                tassel.gust = since < 0 ? 0.5f : 1f + 1.3f * settle;
            }

            // impact: ink splash pops out, the menu shakes
            if (splash)
            {
                if (since < 0) UiUtil.Alpha(splash, 0);
                else
                {
                    // bursts out past full size in a few frames, settles back, then soaks in a little
                    float k = Mathf.Clamp01(since / 0.07f), k2 = Mathf.Clamp01((since - 0.07f) / 0.1f);
                    float sc = since < 0.07f ? Mathf.Lerp(0.15f, splashBurst, 1f - (1f - k) * (1f - k)) : Mathf.Lerp(splashBurst, 1f, k2 * k2 * (3 - 2 * k2));
                    splash.rectTransform.localScale = Vector3.one * sc;
                    UiUtil.Alpha(splash, Mathf.Lerp(1f, splashAlpha, Mathf.Clamp01((since - 0.1f) / 0.4f)) * fade);
                }
            }
            if (shakeRoot)
            {
                Vector2 off = Vector2.zero;
                if (since >= 0 && since < shakeTime)
                {
                    float a = shakePx * (1 - since / shakeTime);
                    off = new Vector2(Random.Range(-a, a), Random.Range(-a, a));
                }
                shakeRoot.anchoredPosition = off;
            }

            // rows: each brush stroke is painted in, then its label slides in
            for (int i = 0; i < rows.Count && i < choices.Count; i++)
            {
                var r = rows[i];
                float rt = t - rowsStart - i * rowStagger;
                if (rt >= 0 && rt - dt < 0) Sfx.MenuStroke(i);
                float sk = EaseOut(Mathf.Clamp01(rt / strokeTime));
                float lk = EaseOut(Mathf.Clamp01((rt - strokeTime * 0.4f) / labelTime));
                bool on = i == sel && t >= rowsStart;
                if (r.stroke)
                {
                    r.stroke.fillAmount = sk;
                    var c = on ? strokeSelected : strokeColor;
                    UiUtil.Tint(r.stroke, c, c.a * fade);
                }
                if (r.label)
                {
                    var c = on ? labelSelected : labelColor;
                    UiUtil.Tint(r.label, c, lk * fade);
                    var lr = r.label.rectTransform;
                    lr.anchoredPosition = new Vector2(labelX[i] + Mathf.Lerp(-24f, 0f, lk), lr.anchoredPosition.y);
                }
                if (r.root)
                {
                    float x = rowRest[i].x + (on ? selectedShift : 0f);
                    var p = r.root.anchoredPosition;
                    p.x = Mathf.Lerp(p.x, x, 1f - Mathf.Exp(-dt * 18f));
                    p.y = rowRest[i].y;
                    r.root.anchoredPosition = p;
                }
            }
        }

        static float EaseOut(float x) => 1f - (1f - x) * (1f - x) * (1f - x);
    }
}
