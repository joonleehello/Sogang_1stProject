using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Title screen background: stills of the game's own places (the bamboo forest, the cave, the final
    /// arena) shown one after another. Each slowly leans in and drifts sideways while it is up, and the
    /// next one fades in over it. Runs on unscaled time.
    /// </summary>
    public class TitleShowcase : MonoBehaviour
    {
        public RawImage[] slides = new RawImage[0];
        [Tooltip("Seconds each picture is up before the next starts to come in.")]
        public float hold = 7f;
        [Tooltip("Cross-fade length.")]
        public float fade = 1.8f;
        [Tooltip("How much a picture grows over its time on screen.")]
        public float zoom = 0.07f;
        [Tooltip("Sideways drift over its time on screen (reference px), alternating direction.")]
        public float drift = 60f;

        float t;

        void Start()
        {
            for (int i = 0; i < slides.Length; i++) if (slides[i]) { var c = slides[i].color; c.a = i == 0 ? 1 : 0; slides[i].color = c; }
            Apply();
        }

        void Update() { t += Time.unscaledDeltaTime; Apply(); }

        void Apply()
        {
            int n = slides.Length;
            if (n == 0) return;
            float period = hold + fade, life = period + fade, total = period * n;
            float tt = Mathf.Repeat(t, total);
            int cur = (int)(tt / period) % n;
            float local = tt - cur * period;
            int next = (cur + 1) % n;
            for (int i = 0; i < n; i++)
            {
                var s = slides[i]; if (!s) continue;
                // how long this picture has been coming in or up (0..life)
                float age = i == cur ? local + fade : i == next ? local - hold : -1f;
                if (i == cur && t < fade) age = local + fade; // the first one is already up at the start
                float a = i == cur ? 1f : i == next && local > hold ? Mathf.SmoothStep(0, 1, (local - hold) / fade) : 0f;
                var c = s.color; c.a = a; s.color = c;
                s.enabled = a > 0.001f;
                // the incoming one sits on top
                if (i == next && a > 0) s.transform.SetAsLastSibling();
                float k = Mathf.Clamp01(age / life);
                float dir = (i % 2 == 0) ? 1f : -1f;
                s.rectTransform.localScale = Vector3.one * (1f + zoom * k);
                s.rectTransform.anchoredPosition = new Vector2(dir * drift * (k - 0.5f), 0);
            }
        }
    }
}
