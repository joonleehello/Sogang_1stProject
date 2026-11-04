using UnityEngine;
using UnityEngine.UI;

namespace Ofuda.UI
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

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            var v = new UIVertex();
            float yMin = float.MaxValue, yMax = float.MinValue;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                yMin = Mathf.Min(yMin, v.position.y); yMax = Mathf.Max(yMax, v.position.y);
            }
            float h = Mathf.Max(0.0001f, yMax - yMin);
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                var c = Color.Lerp(bottom, top, (v.position.y - yMin) / h);
                v.color = (Color32)(c * (Color)v.color);
                vh.SetUIVertex(v, i);
            }
        }
    }
}
