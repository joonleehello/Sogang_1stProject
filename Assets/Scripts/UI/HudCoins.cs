using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Money (엽전) at the top right, like Hollow Knight's geo: the coin, the count beside it, and under it
    /// the latest gain ("+100") that rises a little and fades. Gains that land close together add up on
    /// one line. The count rolls toward the real value instead of jumping. A spend shows as a grey "-300".
    /// <see cref="Hud"/> calls <see cref="Tick"/> with the current amount every frame on real time.
    /// </summary>
    public class HudCoins : MonoBehaviour
    {
        public RectTransform coin;
        public TMP_Text count;
        public TMP_Text gain;
        [Tooltip("Gap between the coin's right edge and the count.")]
        public float gap = 18f;
        public Color gainColor = new(0.96f, 0.94f, 0.9f, 1f), spendColor = new(0.7f, 0.66f, 0.62f, 1f);
        [Tooltip("Gains within this many seconds add up on one line.")]
        public float mergeTime = 1.1f;
        public float gainHold = 1.1f, gainFade = 0.9f, gainRise = 26f;

        float shown = -1, gainT = 99, coinPunch;
        int last = -1, pending;
        Vector2 gain0;

        void Awake() { if (gain) gain0 = gain.rectTransform.anchoredPosition; }

        public void Tick(int souls, float dt)
        {
            if (last < 0) { last = souls; shown = souls; }
            if (souls != last)
            {
                int d = souls - last;
                // a new line unless the last one is still fresh and the same sign
                if (gainT > mergeTime || Mathf.Sign(d) != Mathf.Sign(pending)) pending = 0;
                pending += d;
                gainT = 0;
                if (d > 0) { coinPunch = 1f; Sfx.Coin(); }
                last = souls;
            }

            // roll the number: fast for big jumps, never slower than ~40 a second
            float diff = souls - shown;
            float step = Mathf.Max(40f, Mathf.Abs(diff) * 4f) * dt;
            shown = Mathf.Abs(diff) <= step ? souls : shown + Mathf.Sign(diff) * step;
            if (count) count.text = Mathf.RoundToInt(shown).ToString();

            // the coin sits just left of the right-aligned count
            if (coin && count)
            {
                float w = count.preferredWidth;
                var cp = count.rectTransform.anchoredPosition;
                coin.anchoredPosition = new Vector2(cp.x - w - gap - coin.sizeDelta.x * 0.5f, coin.anchoredPosition.y);
            }
            coinPunch = Mathf.MoveTowards(coinPunch, 0, dt * 4f);
            if (coin) coin.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(coinPunch * Mathf.PI));

            gainT += dt;
            if (gain)
            {
                bool on = pending != 0 && gainT < gainHold + gainFade;
                gain.enabled = on;
                if (on)
                {
                    gain.text = (pending > 0 ? "+" : "") + pending;
                    float a = gainT < 0.12f ? gainT / 0.12f : gainT < gainHold ? 1f : 1f - (gainT - gainHold) / gainFade;
                    var c = pending > 0 ? gainColor : spendColor; c.a = Mathf.Clamp01(a);
                    gain.color = c;
                    float k = Mathf.Clamp01(gainT / (gainHold + gainFade));
                    // pops in a little large, settles, then drifts up as it fades
                    float pop = gainT < 0.18f ? 1.25f - gainT / 0.18f * 0.25f : 1f;
                    gain.rectTransform.localScale = Vector3.one * pop;
                    gain.rectTransform.anchoredPosition = gain0 + new Vector2(0, gainRise * Mathf.SmoothStep(0, 1, k));
                }
                else pending = gainT > mergeTime ? 0 : pending;
            }
        }
    }
}
