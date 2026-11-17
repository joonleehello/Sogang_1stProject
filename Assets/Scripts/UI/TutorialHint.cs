using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// One line of key guidance at the top centre of the screen during the training ground, written in
    /// ink on a torn hanji slip like the conversation choices ("K로 튕겨내세요  1 / 3", the count in red).
    /// The slip is sized to the text. Fades in when the hint changes, pops a little when only the count
    /// changes, and steps aside whenever game time is paused (conversations, the pause menu, the bag).
    /// <see cref="Game.Story.TutorialDirector"/> drives it through <see cref="Show"/> and <see cref="Hide"/>.
    /// </summary>
    public class TutorialHint : MonoBehaviour
    {
        public static TutorialHint Instance { get; private set; }

        [Tooltip("Parent of the slip and the text; scaled for the pop.")]
        public RectTransform root;
        [Tooltip("Hanji slip (dlg_choice), resized to the text.")]
        public Image paper;
        public TMP_Text text;
        [Tooltip("Space between the text and the torn edge of the slip (px, each side).")]
        public float padding = 110f;
        public float minWidth = 520f;
        public float fadeTime = 0.25f;

        string current;
        bool visible;
        float alpha, pop;

        void Awake() { Instance = this; Apply(0); }
        void OnEnable() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Show this line. Text that differs only after the last double space (a counter) pops instead of fading in again.</summary>
        public static void Show(string s) { if (Instance) Instance.Set(s); }

        public static void Hide() { if (Instance) Instance.visible = false; }

        void Set(string s)
        {
            if (s == current && visible) return;
            bool sameHint = current != null && visible && Head(current) == Head(s);
            current = s;
            UiUtil.Text(text, s);
            if (text && paper)
            {
                float w = Mathf.Max(minWidth, text.GetPreferredValues(s, 4000f, 400f).x + padding * 2f);
                var size = paper.rectTransform.sizeDelta;
                paper.rectTransform.sizeDelta = new Vector2(w, size.y);
                if (root) root.sizeDelta = new Vector2(w, root.sizeDelta.y);
            }
            if (sameHint) pop = 1f;
            else { alpha = 0f; pop = 0f; }
            visible = true;
        }

        // the part before the counter, so "... 1 / 3" and "... 2 / 3" count as the same hint
        static string Head(string s)
        {
            int i = s.LastIndexOf("  ", System.StringComparison.Ordinal);
            return i > 0 ? s.Substring(0, i) : s;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool on = visible && !GameClock.Paused;
            alpha = Mathf.MoveTowards(alpha, on ? 1f : 0f, dt / Mathf.Max(0.01f, fadeTime));
            pop = Mathf.MoveTowards(pop, 0f, dt * 5f);
            Apply(alpha);
        }

        void Apply(float a)
        {
            UiUtil.Alpha(paper, a);
            UiUtil.Alpha(text, a);
            if (root) root.localScale = Vector3.one * (1f + 0.07f * pop * pop);
        }
    }
}
