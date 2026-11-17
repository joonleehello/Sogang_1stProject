using System;
using System.Collections.Generic;
using Game.Core;
using Game.Story;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Conversation screen in the ink-wash style: the game behind dims, the two speakers stand as
    /// half-body portraits at the bottom left and right, and the one talking steps forward and lights up
    /// while the other darkens. Lines appear letter by letter on a torn hanji bubble whose tail points at
    /// the speaker, with the speaker's name on a red brush stroke. A choice line swaps the bubble for a
    /// stack of hanji slips. Game time is paused while it is open; everything runs on real time.
    /// Lines come from <see cref="DialogueDb"/>; <see cref="Hud"/> ticks it and forwards the input.
    /// Enter, F, Space, J or a click: finish the line, then the next one. Esc: skip ahead to the next
    /// choice, or close. Up, Down and the mouse pick a choice.
    /// </summary>
    public class DialogueBox : MonoBehaviour
    {
        [Serializable]
        public class FaceArt
        {
            public string id;
            public Sprite sprite;
        }

        [Serializable]
        public class SpeakerArt
        {
            public string id;
            public string displayName;
            [Tooltip("Stands on the left (the hero) or the right (whoever they talk to).")]
            public bool left;
            public Sprite portrait;
            [Tooltip("Other expressions, picked by the script's face column. Missing faces use the portrait.")]
            public List<FaceArt> faces = new();
            [Tooltip("Portrait size = picture pixels x this.")]
            public float scale = 0.8f;
            [Tooltip("Pitch of the typing blip.")]
            public float voice = 1f;

            public Sprite Face(string face)
            {
                if (!string.IsNullOrEmpty(face))
                    foreach (var f in faces)
                        if (f.id == face && f.sprite) return f.sprite;
                return portrait;
            }
        }

        [Serializable]
        public class Row
        {
            public RectTransform root;
            public Image paper;
            public TMP_Text label;
            [Tooltip("Small red diamond in front of the chosen slip.")]
            public Graphic marker;
        }

        [Header("Parts")]
        public GameObject panel;
        public Image dim;
        [Tooltip("Darkens toward the bottom of the screen, behind the portraits (UiGradient).")]
        public Image shade;
        public Image portraitLeft, portraitRight;
        [Tooltip("The bubble's paper body; the picture, name, text and arrow are its children.")]
        public RectTransform bubble;
        [Tooltip("Paper with the tail on its right. Mirrored around the body for a speaker on the left.")]
        public Image bubblePaper;
        public RectTransform namePlate;
        public TMP_Text nameText;
        public TMP_Text text;
        [Tooltip("Blinks at the end of a finished line.")]
        public Graphic next;
        public List<Row> rows = new();
        public List<SpeakerArt> speakers = new();

        [Header("Look")]
        [Range(0, 1)] public float dimAlpha = 0.62f;
        public Color speakingTint = Color.white, listeningTint = new(0.38f, 0.38f, 0.38f, 1f);
        [Tooltip("The speaking portrait moves this far toward the middle (px).")]
        public float stepIn = 30f;
        [Tooltip("Portraits slide in from this far outside when the conversation opens (px).")]
        public float slideIn = 260f;
        public Color slipColor = Color.white, slipDimColor = new(0.5f, 0.5f, 0.5f, 1f);
        public Color labelColor = UiUtil.Hex(0x1e1a18), labelDimColor = UiUtil.Hex(0x463f39);
        [Tooltip("The chosen slip slides this far right (px).")]
        public float selectedShift = 27f;

        [Header("Timing (real seconds)")]
        public float openTime = 0.25f, closeTime = 0.18f;
        public float charsPerSecond = 32f;
        public float bubbleTime = 0.12f, rowStagger = 0.06f;

        static readonly HashSet<string> seen = new();
        public static DialogueBox Instance { get; private set; }
        public static bool Active => Instance && Instance.IsOpen;
        /// <summary>The index picked at the last choice line, -1 before any.</summary>
        public static int LastChoice { get; private set; } = -1;

        DialogueScript script;
        int index, sel, shownChars, totalChars, voiceTick;
        float t = -1, lineT, closeT = -1;
        bool init, choosing;
        Action onDone;
        Action<int, int> onChoice;
        Vector2 leftRest, rightRest, bubbleRest;
        Vector2[] rowRest;
        SpeakerArt leftSpeaker, rightSpeaker, current;

        public bool IsOpen => panel && panel.activeSelf;
        bool Typing => !choosing && shownChars < totalChars;

        void Awake() { Instance = this; Init(); }
        void OnEnable() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Init()
        {
            if (init) return;
            init = true;
            if (portraitLeft) leftRest = portraitLeft.rectTransform.anchoredPosition;
            if (portraitRight) rightRest = portraitRight.rectTransform.anchoredPosition;
            if (bubble) bubbleRest = bubble.anchoredPosition;
            rowRest = new Vector2[rows.Count];
            for (int i = 0; i < rows.Count; i++) if (rows[i].root) rowRest[i] = rows[i].root.anchoredPosition;
            UiUtil.Show(panel, false);
        }

        // ------------------------------------------------------------------ playing

        /// <summary>Play a conversation from the dialogue table. False if there is no screen or no such id.</summary>
        public static bool Play(string id, Action done = null, Action<int, int> choice = null) =>
            Instance && Instance.Open(id, done, choice);

        /// <summary>Like <see cref="Play"/>, but each id plays once per session (dying and coming back does not repeat it).</summary>
        public static bool PlayOnce(string id, Action done = null, Action<int, int> choice = null) =>
            !seen.Contains(id) && Play(id, done, choice);

        public static bool Seen(string id) => seen.Contains(id);

        public bool Open(string id, Action done = null, Action<int, int> choice = null)
        {
            Init();
            var s = DialogueDb.Get(id);
            if (s == null || s.lines.Count == 0) { Debug.LogWarning("[Game] no dialogue with id " + id); return false; }
            seen.Add(id);
            script = s; onDone = done; onChoice = choice;
            index = 0; t = 0; closeT = -1;
            // both speakers stand from the start: the first one on each side
            leftSpeaker = rightSpeaker = null;
            foreach (var l in s.lines)
            {
                var sp = Speaker(l.speaker);
                if (sp == null) continue;
                if (sp.left && leftSpeaker == null) leftSpeaker = sp;
                if (!sp.left && rightSpeaker == null) rightSpeaker = sp;
            }
            SetPortrait(portraitLeft, leftSpeaker, null);
            SetPortrait(portraitRight, rightSpeaker, null);
            UiUtil.Show(panel, true);
            GameClock.Paused = true;
            GameInput.ClearPresses();
            Sfx.MenuWhoosh();
            ShowLine();
            Tick(0);
            return true;
        }

        SpeakerArt Speaker(string id)
        {
            foreach (var s in speakers) if (s.id == id) return s;
            return null;
        }

        void SetPortrait(Image img, SpeakerArt sp, string face)
        {
            if (!img) return;
            var spr = sp?.Face(face);
            UiUtil.Show(img, spr != null);
            if (!spr) return;
            if (img.sprite != spr) img.sprite = spr;
            img.rectTransform.sizeDelta = spr.rect.size * sp.scale;
        }

        void ShowLine()
        {
            var line = script.lines[index];
            current = Speaker(line.speaker);
            if (current != null)
            {
                if (current.left) { leftSpeaker = current; SetPortrait(portraitLeft, current, line.face); }
                else { rightSpeaker = current; SetPortrait(portraitRight, current, line.face); }
            }
            lineT = 0; voiceTick = 0;
            choosing = line.IsChoice;
            UiUtil.Show(bubble, !choosing);
            if (!choosing) foreach (var r in rows) UiUtil.Show(r.root, false);
            if (!choosing)
            {
                UiUtil.Text(nameText, current != null ? GameText.Get("speaker." + current.id, current.displayName) : line.speaker);
                UiUtil.Show(namePlate, current != null && !string.IsNullOrEmpty(current.displayName));
                // the tail points at the speaker: the paper is mirrored around the body for the left side
                if (bubblePaper)
                {
                    var s = bubblePaper.rectTransform.localScale;
                    s.x = current != null && current.left ? -1 : 1;
                    bubblePaper.rectTransform.localScale = s;
                }
                if (text)
                {
                    text.text = line.text;
                    text.maxVisibleCharacters = 0;
                    text.ForceMeshUpdate();
                    totalChars = text.textInfo.characterCount;
                }
                shownChars = 0;
            }
            else
            {
                sel = 0;
                for (int i = 0; i < rows.Count; i++)
                {
                    bool on = i < line.choices.Count;
                    UiUtil.Show(rows[i].root, on);
                    if (on) UiUtil.Text(rows[i].label, line.choices[i]);
                }
            }
        }

        void NextLine()
        {
            if (index + 1 >= script.lines.Count) { Close(); return; }
            index++;
            ShowLine();
            Sfx.MenuStroke(0);
        }

        void Pick(int i)
        {
            LastChoice = i;
            var s = script;
            onChoice?.Invoke(index, i);
            Sfx.Ui();
            if (script != s || !IsOpen || closeT >= 0) return; // the choice moved the talk elsewhere
            NextLine();
        }

        /// <summary>
        /// Carry on with another conversation without closing the screen (a choice that leads elsewhere,
        /// e.g. skipping the training). <paramref name="done"/> replaces the pending end callback.
        /// </summary>
        public bool Redirect(string id, Action done = null)
        {
            var s = DialogueDb.Get(id);
            if (s == null || s.lines.Count == 0) { Debug.LogWarning("[Game] no dialogue with id " + id); return false; }
            seen.Add(id);
            script = s; index = 0; onDone = done; onChoice = null;
            ShowLine();
            return true;
        }

        /// <summary>Esc: jump to the next choice line (choices are never skipped), or close.</summary>
        void Skip()
        {
            if (choosing) return;
            for (int i = index + 1; i < script.lines.Count; i++)
                if (script.lines[i].IsChoice) { index = i; ShowLine(); return; }
            Close();
        }

        public void Close()
        {
            if (!IsOpen || closeT >= 0) return;
            closeT = 0;
        }

        public void HideNow()
        {
            UiUtil.Show(panel, false);
            t = -1; closeT = -1; script = null;
            GameClock.Paused = false;
            GameInput.ClearPresses();
            var done = onDone; onDone = null; onChoice = null;
            done?.Invoke();
        }

        // ------------------------------------------------------------------ input

        public void HandleInput()
        {
            if (!IsOpen || closeT >= 0 || script == null) return;
            float now = GameClock.Now;
            if (GameInput.Take(Act.Back, now)) { Skip(); return; }
            if (t < openTime * 0.6f) return;
            if (choosing)
            {
                int n = script.lines[index].choices.Count;
                int hover = UiPointer.Hit(rows, n, r => r.root);
                if (hover >= 0 && UiPointer.Moved && hover != sel) { sel = hover; Sfx.Ui(); }
                if (hover >= 0 && UiPointer.Clicked) { Pick(hover); return; }
                if (lineT < rowStagger * n) return; // let the slips land first
                if (GameInput.Take(Act.Confirm, now) || GameInput.Take(Act.Execute, now)) { Pick(sel); return; }
                if (GameInput.Take(Act.Up, now)) { sel = (sel + n - 1) % n; Sfx.Ui(); }
                else if (GameInput.Take(Act.Down, now)) { sel = (sel + 1) % n; Sfx.Ui(); }
                return;
            }
            bool go = UiPointer.Clicked | GameInput.Take(Act.Confirm, now) | GameInput.Take(Act.Execute, now) | GameInput.Take(Act.Jump, now);
            if (!go) return;
            if (Typing) { shownChars = totalChars; if (text) text.maxVisibleCharacters = totalChars; }
            else NextLine();
        }

        // ------------------------------------------------------------------ drawing

        public void Tick(float dt)
        {
            if (!IsOpen) return;
            t += dt; lineT += dt;
            float fade = 1f;
            if (closeT >= 0)
            {
                closeT += dt;
                fade = 1f - Mathf.Clamp01(closeT / closeTime);
                if (closeT >= closeTime) { HideNow(); return; }
            }
            float ok = EaseOut(Mathf.Clamp01(t / openTime));

            UiUtil.Alpha(dim, dimAlpha * ok * fade);
            UiUtil.Alpha(shade, ok * fade);

            // portraits slide in from the sides; the one talking steps forward and lights up
            bool leftTalks = current != null && current.left;
            bool rightTalks = current != null && !current.left;
            DrawPortrait(portraitLeft, leftRest, -1, leftTalks, ok, fade, dt);
            DrawPortrait(portraitRight, rightRest, 1, rightTalks, ok, fade, dt);

            if (!choosing && bubble && script != null)
            {
                // typing
                if (Typing)
                {
                    int before = shownChars;
                    shownChars = Mathf.Min(totalChars, Mathf.FloorToInt(Mathf.Max(0, lineT - bubbleTime * 0.5f) * charsPerSecond));
                    if (text) text.maxVisibleCharacters = shownChars;
                    if (shownChars / 2 > before / 2 && shownChars > voiceTick) { voiceTick = shownChars; Sfx.Talk(current != null ? current.voice : 1f); }
                }
                // the bubble pops in a little for each line
                float bk = EaseOut(Mathf.Clamp01(lineT / bubbleTime));
                bubble.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, bk);
                bubble.anchoredPosition = bubbleRest + new Vector2(0, Mathf.Lerp(-10f, 0f, bk));
                float a = bk * ok * fade;
                UiUtil.Alpha(bubblePaper, a);
                if (namePlate) foreach (var g in namePlate.GetComponentsInChildren<Graphic>()) UiUtil.Alpha(g, a);
                UiUtil.Alpha(text, a);
                if (next)
                {
                    bool done = !Typing;
                    UiUtil.Show(next, done);
                    if (done)
                    {
                        UiUtil.Alpha(next, (0.65f + 0.35f * Mathf.Sin(GameClock.Real * 6f)) * a);
                        var nr = next.rectTransform;
                        nr.anchoredPosition = new Vector2(nr.anchoredPosition.x, -bubble.sizeDelta.y + 70f + Mathf.Sin(GameClock.Real * 5f) * 4f);
                    }
                }
            }

            if (choosing && script != null)
            {
                int n = script.lines[index].choices.Count;
                for (int i = 0; i < rows.Count && i < n; i++)
                {
                    var r = rows[i];
                    float rk = EaseOut(Mathf.Clamp01((lineT - i * rowStagger) / 0.14f));
                    bool on = i == sel;
                    float a = rk * ok * fade;
                    UiUtil.Tint(r.paper, on ? slipColor : slipDimColor, a);
                    UiUtil.Tint(r.label, on ? labelColor : labelDimColor, a);
                    UiUtil.Show(r.marker, on);
                    if (on) UiUtil.Alpha(r.marker, a);
                    if (r.root)
                    {
                        float x = rowRest[i].x + (on ? selectedShift : 0f) + Mathf.Lerp(-30f, 0f, rk);
                        var p = r.root.anchoredPosition;
                        p.x = rk < 1f ? x : Mathf.Lerp(p.x, x, 1f - Mathf.Exp(-dt * 18f));
                        p.y = rowRest[i].y;
                        r.root.anchoredPosition = p;
                    }
                }
            }
        }

        void DrawPortrait(Image img, Vector2 rest, int side, bool talking, float ok, float fade, float dt)
        {
            if (!img || !img.gameObject.activeSelf) return;
            var rt = img.rectTransform;
            float x = rest.x + side * slideIn * (1f - ok) - side * (talking ? stepIn : 0f);
            var p = rt.anchoredPosition;
            p.x = ok < 1f ? x : Mathf.Lerp(p.x, x, 1f - Mathf.Exp(-dt * 14f));
            p.y = rest.y;
            rt.anchoredPosition = p;
            var target = talking || current == null ? speakingTint : listeningTint;
            var c = Color.Lerp(img.color, target, ok < 1f ? 1f : 1f - Mathf.Exp(-dt * 12f));
            c.a = ok * fade;
            img.color = c;
        }

        static float EaseOut(float x) => 1f - (1f - x) * (1f - x) * (1f - x);
    }
}
