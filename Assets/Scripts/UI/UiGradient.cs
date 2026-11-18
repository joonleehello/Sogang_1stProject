using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Vertical colour ramp on a Graphic's vertices (the title screen's dark veil). Only sets
    /// vertex colours; the picture itself is still the Image's sprite.
    /// </summary>
    [RequireComponent(typeof(Graphic))]
    public class UiGradient : BaseMeshEffect
    {
        public Color top = new(0, 0, 0, 0.05f);
        public Color bottom = new(0, 0, 0, 0.7f);
        [Tooltip("Ramp left to right instead: top is the left edge's colour, bottom the right edge's.")]
        public bool horizontal;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            var v = new UIVertex();
            float yMin = float.MaxValue, yMax = float.MinValue;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                float q = horizontal ? v.position.x : v.position.y;
                yMin = Mathf.Min(yMin, q); yMax = Mathf.Max(yMax, q);
            }
            float h = Mathf.Max(0.0001f, yMax - yMin);
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                float q = horizontal ? v.position.x : v.position.y;
                var c = horizontal ? Color.Lerp(top, bottom, (q - yMin) / h) : Color.Lerp(bottom, top, (q - yMin) / h);
                v.color = (Color32)(c * (Color)v.color);
                vh.SetUIVertex(v, i);
            }
        }
    }
}
