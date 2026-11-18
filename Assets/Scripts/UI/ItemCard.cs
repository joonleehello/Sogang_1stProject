using System.Collections.Generic;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// What was just picked up (a seal, a gourd shard, a talisman, a scroll), shown without stopping the game:
    /// the item's picture, its name and its description, on a soft ink wash in the lower middle of the
    /// screen. It rises in, holds, and fades; items picked up together are shown one after the other.
    /// <see cref="Show"/> queues one; <see cref="Hud"/> ticks it on real time.
    /// </summary>
    public class ItemCard : MonoBehaviour
    {
        struct Entry { public Sprite icon; public string name, desc; }
        static readonly Queue<Entry> queue = new();

        /// <summary>Queue a card. Empty <paramref name="desc"/> shows the name alone.</summary>
        public static void Show(Sprite icon, string name, string desc) => queue.Enqueue(new Entry { icon = icon, name = name, desc = desc });

        public CanvasGroup group;
        public RectTransform root;
        public Image icon, iconGlow, divider;
        public TMP_Text title, desc;
        public float inTime = 0.35f, hold = 2.6f, outTime = 0.6f, rise = 24f;

        float t = -1;
        Vector2 root0;

        void Awake()
        {
            if (root) root0 = root.anchoredPosition;
            if (group) { group.alpha = 0; group.gameObject.SetActive(false); }
        }

        void OnDestroy() => queue.Clear();

        public void Tick(bool blocked, float dt)
        {
            if (t < 0)
            {
                if (queue.Count == 0 || blocked) return;
                var e = queue.Dequeue();
                if (icon) { icon.sprite = e.icon; icon.enabled = e.icon; icon.preserveAspect = true; }
                UiUtil.Text(title, e.name);
                UiUtil.Text(desc, e.desc);
                UiUtil.Show(desc, !string.IsNullOrEmpty(e.desc));
                t = 0;
                if (group) group.gameObject.SetActive(true);
            }
            t += dt;
            float a = t < inTime ? t / inTime : t < inTime + hold ? 1f : 1f - (t - inTime - hold) / outTime;
            a = Mathf.Clamp01(a);
            if (group) group.alpha = Mathf.SmoothStep(0, 1, a);
            float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / inTime));
            if (root) root.anchoredPosition = root0 + new Vector2(0, (1 - k) * -rise);
            if (icon) icon.rectTransform.localScale = Vector3.one * (0.85f + 0.15f * k);
            if (iconGlow) iconGlow.rectTransform.localRotation = Quaternion.Euler(0, 0, t * 10f);
            if (divider) divider.fillAmount = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 0.1f) / 0.5f));
            if (t > inTime + hold + outTime)
            {
                t = -1;
                if (group) group.gameObject.SetActive(false);
            }
        }
    }
}
