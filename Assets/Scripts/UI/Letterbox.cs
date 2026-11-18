using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Cinema bars: two black ink bands that slide in from the top and bottom edges and back out.
    /// Anything that wants them holds a reason (<see cref="Hold"/>) while it runs: a conversation, the
    /// boss entrance, the ferry ride, a scene change. The bars stay while any reason is held. While they
    /// are mostly in, the HUD's player cluster steps aside (<see cref="Amount"/>).
    /// </summary>
    public class Letterbox : MonoBehaviour
    {
        static readonly HashSet<string> reasons = new();
        static readonly Dictionary<string, float> timed = new();

        /// <summary>0 = out of view, 1 = fully in.</summary>
        public static float Amount { get; private set; }

        /// <summary>Hold or release the bars for <paramref name="reason"/>.</summary>
        public static void Hold(string reason, bool on)
        {
            if (on) reasons.Add(reason); else reasons.Remove(reason);
        }

        /// <summary>Hold the bars for <paramref name="reason"/> for <paramref name="seconds"/> of real time.</summary>
        public static void HoldFor(string reason, float seconds) => timed[reason] = Time.unscaledTime + seconds;

        public static bool Any => reasons.Count > 0 || timed.Count > 0;

        static string titleText, subText;
        static float titleAt = -1, titleHold;

        /// <summary>
        /// Write a name across the lower bar (the boss entrance): it appears <paramref name="delay"/> seconds from now,
        /// stays <paramref name="hold"/> seconds and fades. <paramref name="sub"/> is the small line over it.
        /// </summary>
        public static void ShowTitle(string title, string sub, float delay, float hold)
        {
            titleText = title; subText = sub; titleAt = Time.unscaledTime + delay; titleHold = hold;
        }

        [Tooltip("Top band; pivot at its top edge.")]
        public RectTransform top;
        [Tooltip("Bottom band; pivot at its bottom edge, picture flipped.")]
        public RectTransform bottom;
        [Tooltip("Band height in canvas units when fully in (the ragged ink edge hangs below it).")]
        public float height = 170f;
        public float inTime = 0.55f, outTime = 0.45f;

        [Header("Title (boss entrance)")]
        public TMP_Text title;
        public TMP_Text subtitle;
        [Tooltip("Image Type Filled, Horizontal: a red brush line painted under the name.")]
        public Image titleLine;

        float k;
        readonly List<string> drop = new();

        void OnDestroy() { reasons.Clear(); timed.Clear(); Amount = 0; titleAt = -1; }

        public void Tick(float dt)
        {
            drop.Clear();
            foreach (var kv in timed) if (Time.unscaledTime > kv.Value) drop.Add(kv.Key);
            foreach (var r in drop) timed.Remove(r);

            bool on = Any;
            k = Mathf.MoveTowards(k, on ? 1f : 0f, dt / (on ? inTime : outTime));
            // ease in-out so they glide rather than snap
            float e = k * k * (3 - 2 * k);
            Amount = e;
            float off = (1 - e) * (height + 60f);
            if (top) { top.gameObject.SetActive(k > 0); top.anchoredPosition = new Vector2(0, off); }
            if (bottom) { bottom.gameObject.SetActive(k > 0); bottom.anchoredPosition = new Vector2(0, -off); }

            // the title: letters settle in from wide spacing, the red line paints under them, then all fade
            float tt = titleAt < 0 ? -1 : Time.unscaledTime - titleAt;
            float ta = tt < 0 ? 0 : tt < 0.6f ? tt / 0.6f : tt < 0.6f + titleHold ? 1f : 1f - (tt - 0.6f - titleHold) / 0.5f;
            ta = Mathf.Clamp01(ta);
            if (tt > 0.6f + titleHold + 0.5f) titleAt = -1;
            float settle = Mathf.SmoothStep(0, 1, Mathf.Clamp01(tt / 0.9f));
            if (title)
            {
                title.enabled = ta > 0.001f;
                if (title.enabled) { title.text = titleText; var c = title.color; c.a = ta; title.color = c; title.characterSpacing = Mathf.Lerp(60, 8, settle); }
            }
            if (subtitle)
            {
                float sa = Mathf.Clamp01(ta * 1.2f - 0.2f);
                subtitle.enabled = sa > 0.001f;
                if (subtitle.enabled) { subtitle.text = subText; var c = subtitle.color; c.a = sa; subtitle.color = c; }
            }
            if (titleLine)
            {
                titleLine.enabled = ta > 0.001f;
                titleLine.fillAmount = Mathf.SmoothStep(0, 1, Mathf.Clamp01((tt - 0.25f) / 0.7f));
                var c = titleLine.color; c.a = ta * 0.9f; titleLine.color = c;
            }
        }
    }
}
