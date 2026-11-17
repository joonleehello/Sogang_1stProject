using System;
using System.Collections.Generic;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// "조작 방식을 고르세요" on the title, shown when a game starts: two hanji cards, WASD + HJKL and
    /// the arrow keys + ZXCV, each listing its keys (read from the bindings, so they stay right if the
    /// bindings change). Left/Right or the mouse choose, Enter / Space / J / Z or a click picks, Esc goes
    /// back. Reads the keyboard directly, because no layout is active yet while it is open.
    /// </summary>
    public class ControlsPicker : MonoBehaviour
    {
        [Serializable]
        public class Option
        {
            public ControlScheme scheme;
            public RectTransform root;
            public Image paper;
            public TMP_Text title, keys;
            public Graphic marker;
        }

        public GameObject panel;
        public Image dim;
        public TMP_Text heading, footer;
        public List<Option> options = new();

        [Range(0, 1)] public float dimAlpha = 0.88f;
        public Color paperOn = Color.white, paperOff = new(0.5f, 0.5f, 0.5f, 1f);
        public Color inkOn = UiUtil.Hex(0x1e1a18), inkOff = UiUtil.Hex(0x3a342f);
        public float fadeTime = 0.2f;

        int sel;
        float t;
        Action<ControlScheme> onPick;
        Action onCancel;

        public bool IsOpen => panel && panel.activeSelf;

        void Awake() => UiUtil.Show(panel, false);

        public void Open(Action<ControlScheme> pick, Action cancel = null)
        {
            onPick = pick; onCancel = cancel;
            sel = Mathf.Max(0, options.FindIndex(o => o.scheme == GameInput.Scheme));
            UiUtil.Text(heading, GameText.Get("controls.heading", "조작 방식을 고르세요"));
            UiUtil.Text(footer, GameText.Get("controls.footer", "← → 고르기     Enter 정하기     Esc 돌아가기"));
            foreach (var o in options)
            {
                UiUtil.Text(o.title, GameText.Get(o.scheme == ControlScheme.Arrows ? "controls.arrows" : "controls.wasd",
                    o.scheme == ControlScheme.Arrows ? "방향키 + Z X C V" : "W A S D + H J K L"));
                UiUtil.Text(o.keys, KeyList(o.scheme));
            }
            t = 0;
            UiUtil.Show(panel, true);
            Sfx.MenuWhoosh();
        }

        /// <summary>The keys of a layout, one action per entry, from the bindings.</summary>
        public static string KeyList(ControlScheme s)
        {
            string K(Act a) => GameInput.KeyName(a, s);
            string move = $"{K(Act.Up)} {K(Act.Left)} {K(Act.Down)} {K(Act.Right)}";
            return GameText.Format("controls.keys",
                "이동  {0}\n점프  {1}\n베기  {2}\n튕겨내기  {3}\n회피  {4} / Shift\n부적  {5}     특수 부적  {6}\n처형  {7}     환약  {8}",
                move, K(Act.Jump), K(Act.Attack), K(Act.Parry), K(Act.Dodge), K(Act.Throw1), K(Act.Throw2), K(Act.Execute), K(Act.Heal));
        }

        void Close() { UiUtil.Show(panel, false); }

        /// <summary>Pick option <paramref name="index"/> as if clicked (also used by test bots).</summary>
        public void Choose(int index)
        {
            if (!IsOpen || index < 0 || index >= options.Count) return;
            sel = index;
            var s = options[index].scheme;
            Close();
            onPick?.Invoke(s);
        }

        void Update()
        {
            if (!IsOpen) return;
            float dt = Time.unscaledDeltaTime;
            t += dt;
            float ok = Mathf.Clamp01(t / fadeTime);

            var kb = Keyboard.current;
            bool Down(params Key[] keys) { if (kb == null) return false; foreach (var k in keys) if (kb[k].wasPressedThisFrame) return true; return false; }
            int n = options.Count;
            int hover = UiPointer.Hit(options, n, o => o.root);
            if (hover >= 0 && UiPointer.Moved && hover != sel) { sel = hover; Sfx.Ui(); }
            if (t > 0.15f)
            {
                if (Down(Key.Escape)) { Close(); Sfx.Ui(); onCancel?.Invoke(); return; }
                if (Down(Key.LeftArrow, Key.A, Key.UpArrow, Key.W)) { sel = (sel + n - 1) % n; Sfx.Ui(); }
                else if (Down(Key.RightArrow, Key.D, Key.DownArrow, Key.S)) { sel = (sel + 1) % n; Sfx.Ui(); }
                bool click = hover >= 0 && UiPointer.Clicked;
                if (click) sel = hover;
                if (click || Down(Key.Enter, Key.NumpadEnter, Key.Space, Key.J, Key.Z))
                {
                    Sfx.Ui();
                    var s = options[sel].scheme;
                    Close();
                    onPick?.Invoke(s);
                    return;
                }
            }

            UiUtil.Alpha(dim, dimAlpha * ok);
            UiUtil.Alpha(heading, ok);
            UiUtil.Alpha(footer, ok * 0.85f);
            for (int i = 0; i < n; i++)
            {
                var o = options[i];
                bool on = i == sel;
                UiUtil.Tint(o.paper, on ? paperOn : paperOff, ok);
                UiUtil.Tint(o.title, on ? inkOn : inkOff, ok);
                UiUtil.Tint(o.keys, on ? inkOn : inkOff, ok);
                UiUtil.Show(o.marker, on);
                if (on) UiUtil.Alpha(o.marker, ok);
                if (o.root)
                {
                    float target = on ? 1.04f : 0.97f;
                    float s = Mathf.Lerp(o.root.localScale.x, target, 1f - Mathf.Exp(-dt * 14f));
                    o.root.localScale = Vector3.one * s;
                }
            }
        }
    }
}
