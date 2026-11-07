using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Draws a hanging cord picture (the pause menu's tassel) as a bendable strip instead of a rigid
    /// image. The picture is cut into horizontal slices; the pivot (where the cord is tied) stays put
    /// and each slice below follows a chain whose bend travels down the cord, so the lower end lags
    /// behind and whips like a real cord. <see cref="lift"/> is how far the wind blows it sideways
    /// (degrees at the free end), <see cref="gust"/> scales the flutter. Runs on unscaled time.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class UiTassel : MaskableGraphic
    {
        public Sprite sprite;
        [Tooltip("Sideways lift at the free end from the wind (deg, + blows it to the right).")]
        public float lift = 22f;
        [Tooltip("How the lift spreads along the cord: 1 = only the end rises (hanging), lower = the cord rises right from the knot (a flag).")]
        public float liftCurve = 0.85f;
        [Tooltip("Flutter amplitude at the free end (deg) and its speed (Hz).")]
        public float flutter = 14f, frequency = 1.4f;
        [Tooltip("How much later the end moves than the knot: phase lag along the cord (radians over the full length).")]
        public float lag = 3.2f;
        [Tooltip("Flutter multiplier, 1 = calm wind.")]
        public float gust = 1f;
        [Range(4, 64)] public int slices = 28;

        public override Texture mainTexture => sprite ? sprite.texture : s_WhiteTexture;

        void Update() { if (Application.isPlaying) SetVerticesDirty(); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!sprite) return;
            var r = rectTransform.rect;               // local, relative to the pivot (the knot)
            var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
            float t = Application.isPlaying ? Time.unscaledTime : 0f;
            float len = Mathf.Max(1f, -r.yMin);        // cord length below the knot
            Color32 c = color;

            // walk down the cord: each step bends a little more, with the sway arriving later further down
            Vector2 p = Vector2.zero; float prevL = 0f;
            for (int i = 0; i <= slices; i++)
            {
                float v = (float)i / slices;            // 0 top edge of the picture, 1 bottom edge
                float y = Mathf.Lerp(r.yMax, r.yMin, v);
                float L = Mathf.Max(0f, -y);           // distance down the cord from the knot
                float s = L / len;
                float a = Angle(s, t);
                if (L > prevL)
                {
                    // integrate the chain over the part we just walked down
                    float am = Angle((prevL + L) * 0.5f / len, t) * Mathf.Deg2Rad;
                    p += new Vector2(Mathf.Sin(am), -Mathf.Cos(am)) * (L - prevL);
                    prevL = L;
                }
                Vector2 centre = L > 0 ? p : new Vector2(0, y);
                float ar = a * Mathf.Deg2Rad;
                var across = new Vector2(Mathf.Cos(ar), Mathf.Sin(ar));
                var left = centre + across * r.xMin;
                var right = centre + across * r.xMax;
                float uy = Mathf.Lerp(uv.w, uv.y, v);
                vh.AddVert(left, c, new Vector2(uv.x, uy));
                vh.AddVert(right, c, new Vector2(uv.z, uy));
                if (i > 0)
                {
                    int b = (i - 1) * 2;
                    vh.AddTriangle(b, b + 2, b + 1);
                    vh.AddTriangle(b + 1, b + 2, b + 3);
                }
            }
        }

        // bend angle (deg) at fraction s down the cord: the wind lifts the whole cord more toward the end,
        // the flutter is a wave that starts at the knot and reaches the end later
        float Angle(float s, float t)
        {
            float w = Mathf.Pow(s, liftCurve);
            float ph = t * frequency * Mathf.PI * 2f - s * lag;
            float wave = Mathf.Sin(ph) + 0.3f * Mathf.Sin(ph * 2.2f + 0.7f);
            return lift * w + flutter * gust * wave * s;
        }
    }
}
