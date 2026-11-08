using System.Collections.Generic;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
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
        public enum Mode { Stage, Duel }

        [System.Serializable]
        public class Item
        {
            public string name;
            [Tooltip("Stage: a new run from stage 1 (StageFlow.StartRun). Duel: the duel practice scene.")]
            public Mode mode;
        }

        public List<Item> items = new()
        {
            new Item { name = "스테이지식", mode = Mode.Stage },
            new Item { name = "결투 연습", mode = Mode.Duel },
        };

        [Tooltip("One text per item, in order.")]
        public TMP_Text[] itemTexts = new TMP_Text[2];
        public float itemX = 240f, itemXSelected = 272f;
        public Color itemColor = UiUtil.Hex(0xc8bba8), itemColorSelected = Color.white;
        public bool startAmbience = true;
        [Tooltip("Asks for the keyboard layout when a game starts. Optional.")]
        public ControlsPicker picker;

        int sel;
        bool leaving;

        void Start()
        {
            GameClock.Paused = false;
            // both layouts work on the title; the picked one takes over when a game starts
            GameInput.UseAllKeys();
            GameInput.ClearPresses();
            if (startAmbience) Sfx.StartAmbient(false);
            for (int i = 0; i < itemTexts.Length && i < items.Count; i++)
                if (itemTexts[i]) itemTexts[i].text = GameText.Get(items[i].mode == Mode.Stage ? "title.stage" : "title.duel", items[i].name);
            Refresh();
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (!GameLoop.Instance) GameInput.Update(now);
            int n = items.Count;
            if (n == 0 || leaving || (picker && picker.IsOpen)) return;
            if (GameInput.Take(Act.Up, now)) { sel = (sel + n - 1) % n; Sfx.Ui(); }
            else if (GameInput.Take(Act.Down, now)) { sel = (sel + 1) % n; Sfx.Ui(); }
            else if (GameInput.Take(Act.Confirm, now) || GameInput.DebugKeyDown(Key.Space)) Go(sel);
            if (GameInput.DebugKeyDown(Key.M)) Sfx.Muted = !Sfx.Muted;
            Refresh();
        }

        void Refresh()
        {
            for (int i = 0; i < itemTexts.Length; i++)
            {
                var t = itemTexts[i];
                if (!t) continue;
                bool on = i == sel;
                t.color = on ? itemColorSelected : itemColor;
                var p = t.rectTransform.anchoredPosition;
                t.rectTransform.anchoredPosition = new Vector2(on ? itemXSelected : itemX, p.y);
            }
        }

        public void Hover(int i) { if (i >= 0 && i < items.Count) sel = i; }

        public void Go(int i)
        {
            if (leaving || i < 0 || i >= items.Count || (picker && picker.IsOpen)) return;
            Sfx.Ui();
            var mode = items[i].mode;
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
    }
}
