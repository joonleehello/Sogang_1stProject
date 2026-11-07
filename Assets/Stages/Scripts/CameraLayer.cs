using UnityEngine;
using Game.Core;

namespace Game.Stages.Remix
{
    /// <summary>
    /// G3 helper: one extra background picture placed against the camera by <see cref="RemixMood"/>.
    /// Tiled: a horizontally repeating strip that scrolls by <see cref="factor"/> of the camera's
    /// motion (an extra, deeper ridge behind Stage 1's far bamboo). Anchored: a single picture
    /// (the moon) that sits near <see cref="anchorX"/> and drifts by <see cref="factor"/>.
    /// The tint can follow the time-of-day palette so the layer stays inside Stage 1's colours.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class CameraLayer : MonoBehaviour
    {
        public enum Mode { Tiled, Anchored }
        public enum Tint { Fixed, Far, Mid, Fog }

        public Mode mode = Mode.Tiled;
        [Tooltip("Share of the camera's horizontal motion the picture scrolls by.")]
        public float factor = 0.08f;
        [Header("Tiled")]
        [Tooltip("Units from the screen bottom to the strip's bottom edge.")]
        public float bottom = 1.2f;
        public float height = 5f;
        [Tooltip("Share of the camera's vertical motion below the level top that moves the strip.")]
        public float drift = 0.03f;
        [Header("Anchored")]
        public float anchorX;
        [Tooltip("Picture centre above the screen centre (units).")]
        public float screenY = 1.8f;
        public float size = 2.6f;
        [Header("Colour")]
        public Tint tint = Tint.Fixed;
        [Tooltip("Palette colour is multiplied by this (rgb) and takes its alpha.")]
        public Color tintMul = Color.white;

        SpriteRenderer r;

        public void Place(Camera cam, Palette.Theme th)
        {
            if (!r) r = GetComponent<SpriteRenderer>();
            if (!r || !r.sprite || !cam) return;
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            Vector2 c = cam.transform.position;
            var sz = r.sprite.bounds.size;

            if (mode == Mode.Tiled)
            {
                float s = height / Mathf.Max(0.01f, sz.y), tileW = sz.x * s;
                if (r.drawMode != SpriteDrawMode.Tiled) { r.drawMode = SpriteDrawMode.Tiled; r.tileMode = SpriteTileMode.Continuous; }
                float viewLeft = c.x - halfW;
                float left = viewLeft - Mathf.Repeat(viewLeft * factor, tileW);
                int n = Mathf.CeilToInt((c.x + halfW - left) / tileW) + 1;
                var size2 = new Vector2(n * sz.x, sz.y);
                if (r.size != size2) r.size = size2;
                var sc = new Vector3(s, s, 1);
                if (transform.localScale != sc) transform.localScale = sc;
                float sy = Mathf.Max(0, -(c.y + halfH));
                float b = c.y - halfH + bottom + sy * drift;
                var spr = r.sprite;
                var min = -Vector2.Scale(new Vector2(spr.pivot.x / spr.rect.width, spr.pivot.y / spr.rect.height), r.size);
                var pos = new Vector3(left - min.x * s, b - min.y * s, transform.position.z);
                if (transform.position != pos) transform.position = pos;
            }
            else
            {
                float k = size / Mathf.Max(0.01f, sz.y);
                var sc = new Vector3(k, k, 1);
                if (transform.localScale != sc) transform.localScale = sc;
                var bc = r.sprite.bounds.center * k;
                var pos = new Vector3(anchorX + (c.x - anchorX) * (1f - factor) - bc.x, c.y + screenY - bc.y, transform.position.z);
                if (transform.position != pos) transform.position = pos;
            }

            if (tint != Tint.Fixed)
            {
                var basec = tint == Tint.Far ? th.far : tint == Tint.Mid ? th.mid : th.fog;
                var col = new Color(basec.r * tintMul.r, basec.g * tintMul.g, basec.b * tintMul.b, r.color.a);
                if (r.color != col) r.color = col;
            }
        }
    }
}
