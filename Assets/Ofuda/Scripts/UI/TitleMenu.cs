using System.Collections.Generic;
using Ofuda.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Ofuda.Stages;

namespace Ofuda.UI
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

        int sel;
        bool leaving;

        void Start()
        {
            GameClock.Paused = false;
            GameInput.ClearPresses();
            if (startAmbience) Sfx.StartAmbient(false);
            for (int i = 0; i < itemTexts.Length && i < items.Count; i++)
                if (itemTexts[i]) itemTexts[i].text = items[i].name;
            Refresh();
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (!GameLoop.Instance) GameInput.Update(now);
            int n = items.Count;
            if (n == 0 || leaving) return;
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
            if (leaving || i < 0 || i >= items.Count) return;
            leaving = true;
            Sfx.Ui();
            GameInput.ClearPresses();
            if (items[i].mode == Mode.Stage) StageFlow.StartRun(); else StageFlow.StartDuel();
        }
    }
}
