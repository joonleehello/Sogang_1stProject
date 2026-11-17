using UnityEngine;
using Game.Core;

namespace Game.Stages
{
    public enum CoverStyle { Rock, Leaf }

    /// <summary>
    /// Hides a secret room until the player steps in (spec 4-8). Rock: terrain-black, stays 0.3
    /// inside so it reads as a cave. Leaf: the baked canopy picture (prop_cover_leaf, 0.6u margin
    /// round the box), 0.85 normally, 0.5 while the player is under it, 0.35 once found, clear inside.
    /// Entering counts the secret ("숨은 길 n / total").
    /// </summary>
    public class SecretCover : StageBox
    {
        public string secretId;
        public CoverStyle style = CoverStyle.Rock;
        [Tooltip("Counts toward the stage's secret total.")]
        public bool secret = true;
        public SpriteRenderer art;
        [Tooltip("Painted maps: the terrain rock look drawn over the room (replaces the flat box).")]
        public Renderer skin;
        [Tooltip("Painted maps: more pieces of fake rock (world rects) joined to the box, e.g. steps that make a sloped edge. Only the box reveals the secret.")]
        public Rect[] extraBoxes = new Rect[0];
        MaterialPropertyBlock mpb;
        [Tooltip("Small lights under an unfound leaf canopy.")]
        public SpriteRenderer[] fireflies = new SpriteRenderer[0];

        [System.NonSerialized] public float a = 1f;
        [System.NonSerialized] public bool found;

        const float Margin = 0.6f;

        protected override Color GizmoColor => new(0.5f, 0.8f, 1f, 0.8f);

        public void Rebuild()
        {
            var b = WorldBox;
            if (style == CoverStyle.Rock)
            {
                art = StageArt.Child(transform, "Art", "white", "FX", 0);
                art.transform.localPosition = Vector3.zero;
                StageArt.Fit(art, b.Width, b.Height);
                art.color = Palette.Ink;
                fireflies = new SpriteRenderer[0];
            }
            else
            {
                art = StageArt.Child(transform, "Art", "prop_cover_leaf", "FX", 0);
                // pivot top-left: the picture covers the box plus the margin on every side
                art.transform.localPosition = new Vector3(-b.Width * 0.5f - Margin, b.Height * 0.5f + Margin, 0);
                StageArt.Fit(art, b.Width + Margin * 2, b.Height + Margin * 2);
                fireflies = new SpriteRenderer[3];
                for (int k = 0; k < 3; k++) fireflies[k] = StageArt.Child(transform, "Firefly" + k, "prop_glow_small", "FX", 1);
            }
            Draw(0);
        }

        void Awake() { if (!art) Rebuild(); }

        public void Draw(float now)
        {
            var b = WorldBox;
            if (skin)
            {
                mpb ??= new MaterialPropertyBlock();
                skin.GetPropertyBlock(mpb);
                mpb.SetFloat("_Fade", a >= 0.02f ? a : 0f);
                skin.SetPropertyBlock(mpb);
                if (art && art.enabled) art.enabled = false;
            }
            else if (art)
            {
                var c = style == CoverStyle.Rock ? Palette.Ink : Color.white;
                StageArt.Alpha(art, c, a >= 0.02f ? a : 0f);
                if (style == CoverStyle.Leaf)
                    art.transform.localPosition = new Vector3(-b.Width * 0.5f - Margin + Mathf.Sin(now * 0.7f) * 0.015f, b.Height * 0.5f + Margin, 0);
            }
            for (int k = 0; k < fireflies.Length; k++)
            {
                var f = fireflies[k];
                if (!f) continue;
                if (found) { f.enabled = false; continue; }
                float fx = b.Width * (0.3f + k * 0.2f) + Mathf.Sin(now + k) * 0.2f - b.Width * 0.5f;
                float fy = -b.Height * 0.5f + 0.1f - Mathf.Cos(now * 1.3f + k) * 0.12f;
                StageArt.Circle(f, new Vector2(fx, fy), 0.06f);
                StageArt.Alpha(f, Palette.Hex(0xfff2b0), 0.5f + Mathf.Sin(now * 3 + k) * 0.3f);
            }
        }
    }
}
