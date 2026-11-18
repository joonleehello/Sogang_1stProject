using System.Collections.Generic;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Game.Stages;

namespace Game.UI
{
    /// <summary>
    /// Title menu (prototype main.ts Menu): the game name, the mode list and the key hints. Up/Down choose, Enter / Space / J start, M mutes, the mouse
    /// hovers and clicks (<see cref="TitleMenuItem"/>). Starts the day ambience. The Title scene has
    /// no GameLoop, so this reads the input itself on unscaled time.
    /// </summary>
    public class TitleMenu : MonoBehaviour
    {
        public enum Mode { Stage, Duel, Quit }

        [System.Serializable]
        public class Item
        {
            public string name;
            [Tooltip("Stage: a new run from stage 1 (StageFlow.StartRun). Duel: the duel practice scene.")]
            public Mode mode;
        }

        public List<Item> items = new()
        {
            new Item { name = "시작하기", mode = Mode.Stage },
            new Item { name = "결투 연습", mode = Mode.Duel },
            new Item { name = "게임 종료", mode = Mode.Quit },
        };

        [Tooltip("One text per item, in order.")]
        public TMP_Text[] itemTexts = new TMP_Text[2];
        public float itemX = 240f, itemXSelected = 272f;
        public Color itemColor = UiUtil.Hex(0xc8bba8), itemColorSelected = Color.white;
        public bool startAmbience = true;
        [Tooltip("Asks for the keyboard layout when a game starts. Optional.")]
        public ControlsPicker picker;

        [Header("Brush rows (pause menu style, optional)")]
        [Tooltip("One row per item: moves right when chosen. When set, the rows move instead of the texts.")]
        public RectTransform[] itemRows = new RectTransform[0];
        [Tooltip("One brush stroke per item (Image Type Filled, Horizontal): painted in at the start, blood red when chosen.")]
        public Image[] itemStrokes = new Image[0];
        public Color strokeColor = new(0.2f, 0.18f, 0.17f, 0.95f), strokeSelected = UiUtil.Hex(0xc20d17);
        [Tooltip("One marker per item (the red diamond), shown only on the chosen row.")]
        public Graphic[] itemMarkers = new Graphic[0];
        [Tooltip("Key art on the right: slides in a little and fades in.")]
        public CanvasGroup artGroup;
        [Tooltip("The title block (stroke and name) slides in from the left and fades in.")]
        public CanvasGroup titleGroup;
        public float rowsStart = 0.35f, rowStagger = 0.09f, strokeTime = 0.18f;

        int sel;
        bool leaving;
        float t;
        Vector2[] rowRest;
        Vector2 titleRest, artRest;

        void Start()
        {
            GameClock.Paused = false;
            // both layouts work on the title; the picked one takes over when a game starts
            GameInput.UseAllKeys();
            GameInput.ClearPresses();
            if (startAmbience) Sfx.StartAmbient(false);
            Music.CaveAmount = 0; Music.ClearEmitters(); Music.Want("field");
            rowRest = new Vector2[itemRows.Length];
            for (int i = 0; i < itemRows.Length; i++) if (itemRows[i]) rowRest[i] = itemRows[i].anchoredPosition;
            if (titleGroup) titleRest = ((RectTransform)titleGroup.transform).anchoredPosition;
            if (artGroup) artRest = ((RectTransform)artGroup.transform).anchoredPosition;
            for (int i = 0; i < itemTexts.Length && i < items.Count; i++)
                if (itemTexts[i]) itemTexts[i].text = GameText.Get("title." + items[i].mode.ToString().ToLowerInvariant(), items[i].name);
            Refresh();
        }

        void Update()
        {
            float now = Time.unscaledTime;
            t += Time.unscaledDeltaTime;
            if (!GameLoop.Instance) GameInput.Update(now);
            int n = items.Count;
            if (n == 0 || leaving || (picker && picker.IsOpen)) { Refresh(); return; }
            if (GameInput.Take(Act.Up, now)) { sel = (sel + n - 1) % n; Sfx.Ui(); }
            else if (GameInput.Take(Act.Down, now)) { sel = (sel + 1) % n; Sfx.Ui(); }
            else if (GameInput.Take(Act.Confirm, now) || GameInput.DebugKeyDown(Key.Space)) Go(sel);
            if (GameInput.DebugKeyDown(Key.M)) Sfx.Muted = !Sfx.Muted;
            Refresh();
        }

        void Refresh()
        {
            float dt = Time.unscaledDeltaTime;
            bool rows = itemRows.Length > 0;
            if (titleGroup)
            {
                float k = Ease(Mathf.Clamp01(t / 0.45f));
                titleGroup.alpha = k;
                ((RectTransform)titleGroup.transform).anchoredPosition = titleRest + new Vector2(Mathf.Lerp(-60f, 0f, k), 0);
            }
            if (artGroup)
            {
                float k = Ease(Mathf.Clamp01((t - 0.1f) / 0.7f));
                artGroup.alpha = k;
                ((RectTransform)artGroup.transform).anchoredPosition = artRest + new Vector2(Mathf.Lerp(90f, 0f, k), 0);
            }
            for (int i = 0; i < itemTexts.Length; i++)
            {
                var txt = itemTexts[i];
                bool on = i == sel;
                // each stroke is painted in left to right, one after another, then its label fades in
                float rt = t - rowsStart - i * rowStagger;
                float sk = Ease(Mathf.Clamp01(rt / strokeTime));
                float lk = Ease(Mathf.Clamp01((rt - strokeTime * 0.4f) / 0.15f));
                if (i < itemStrokes.Length && itemStrokes[i])
                {
                    itemStrokes[i].fillAmount = sk;
                    var c = on ? strokeSelected : strokeColor;
                    UiUtil.Tint(itemStrokes[i], c, c.a);
                }
                if (txt) UiUtil.Tint(txt, on ? itemColorSelected : itemColor, rows ? lk : 1f);
                if (i < itemMarkers.Length && itemMarkers[i])
                {
                    UiUtil.Show(itemMarkers[i], on);
                    UiUtil.Alpha(itemMarkers[i], lk);
                }
                if (rows)
                {
                    if (i >= itemRows.Length || !itemRows[i]) continue;
                    var p = itemRows[i].anchoredPosition;
                    float x = rowRest[i].x + (on ? itemXSelected - itemX : 0f);
                    p.x = Mathf.Lerp(p.x, x, 1f - Mathf.Exp(-dt * 18f));
                    itemRows[i].anchoredPosition = p;
                }
                else if (txt)
                {
                    var p = txt.rectTransform.anchoredPosition;
                    txt.rectTransform.anchoredPosition = new Vector2(on ? itemXSelected : itemX, p.y);
                }
            }
        }

        static float Ease(float x) => 1f - (1f - x) * (1f - x) * (1f - x);

        public void Hover(int i) { if (i >= 0 && i < items.Count) sel = i; }

        public void Go(int i)
        {
            if (leaving || i < 0 || i >= items.Count || (picker && picker.IsOpen)) return;
            Sfx.Ui();
            var mode = items[i].mode;
            if (mode == Mode.Quit) { Quit(); return; }
            if (!picker) { Begin(mode); return; }
            // pick the keyboard layout first; Esc on the picker comes back to the menu
            picker.Open(s => { GameInput.SetScheme(s); Begin(mode); }, () => GameInput.ClearPresses());
        }

        void Begin(Mode mode)
        {
            leaving = true;
            GameInput.UseSchemeKeys();
            GameInput.ClearPresses();
            if (mode == Mode.Stage) StageFlow.StartRun(); else StageFlow.StartDuel();
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
