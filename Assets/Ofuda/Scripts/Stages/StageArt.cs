using UnityEngine;
using Ofuda.Core;

namespace Ofuda.Stages
{
    /// <summary>
    /// Sprite helpers for stage props. Pictures come from <see cref="IconSet"/> by id; the scene
    /// builder swaps <see cref="Lookup"/> for an AssetDatabase search while it runs. Child renderers
    /// are found by name and reused, so Rebuild() on a component can run any number of times.
    /// </summary>
    public static class StageArt
    {
        public static System.Func<string, Sprite> Lookup = IconSet.Sprite;

        public static Sprite Get(string id) => !string.IsNullOrEmpty(id) && Lookup != null ? Lookup(id) : null;

        /// <summary>Child SpriteRenderer named <paramref name="name"/> (created if missing) showing sprite <paramref name="id"/>.</summary>
        public static SpriteRenderer Child(Transform parent, string name, string id, string layer = "Props", int order = 0)
        {
            var t = parent.Find(name);
            if (!t)
            {
                var go = new GameObject(name);
                go.layer = parent.gameObject.layer;
                t = go.transform;
                t.SetParent(parent, false);
            }
            var r = t.GetComponent<SpriteRenderer>();
            if (!r) r = t.gameObject.AddComponent<SpriteRenderer>();
            var s = Get(id);
            if (s) r.sprite = s;
            r.sortingLayerName = layer;
            r.sortingOrder = order;
            return r;
        }

        /// <summary>Place a round glow sprite so it is centred on <paramref name="centre"/> (local) with radius <paramref name="r"/>.</summary>
        public static void Circle(SpriteRenderer sr, Vector2 centre, float r)
        {
            if (!sr) return;
            if (!sr.sprite) { sr.transform.localPosition = centre; return; }
            var b = sr.sprite.bounds;
            float k = 2f * r / Mathf.Max(0.0001f, b.size.x);
            sr.transform.localScale = new Vector3(k, k, 1);
            sr.transform.localPosition = (Vector3)centre - b.center * k;
        }

        /// <summary>Scale a sprite so its picture is <paramref name="w"/> by <paramref name="h"/> units.</summary>
        public static void Fit(SpriteRenderer sr, float w, float h)
        {
            if (!sr || !sr.sprite) return;
            var b = sr.sprite.bounds.size;
            sr.transform.localScale = new Vector3(w / Mathf.Max(0.0001f, b.x), h / Mathf.Max(0.0001f, b.y), 1);
        }

        public static void Alpha(SpriteRenderer sr, Color c, float a)
        {
            if (!sr) return;
            c.a = a;
            sr.color = c;
            sr.enabled = a > 0.004f;
        }
    }

    /// <summary>
    /// A stage component with a box (trigger, oath duel, secret cover): the box is
    /// <see cref="size"/> units centred on this object, drawn as a gizmo so it can be moved.
    /// </summary>
    public abstract class StageBox : MonoBehaviour
    {
        [Tooltip("Box size in units, centred on this object.")]
        public Vector2 size = Vector2.one;

        public Box WorldBox
        {
            get { var p = (Vector2)transform.position; return new Box(p.x - size.x * 0.5f, p.y - size.y * 0.5f, size.x, size.y); }
            set { transform.position = new Vector3(value.Center.x, value.Center.y, transform.position.z); size = value.Size; }
        }

        protected virtual Color GizmoColor => new(1f, 1f, 1f, 0.6f);

        protected virtual void OnDrawGizmos()
        {
            WorldBox.DrawGizmo(GizmoColor);
            StageGizmos.Label(new Vector3(WorldBox.xMin, WorldBox.yMax), name);
        }
    }

    /// <summary>Scene-view labels (editor only).</summary>
    public static class StageGizmos
    {
        public static void Label(Vector3 at, string text)
        {
#if UNITY_EDITOR
            UnityEditor.Handles.Label(at, text);
#endif
        }

        /// <summary>A vertical line marking an arena wall.</summary>
        public static void Wall(float x, float floor, Color c, float h = 4.6f)
        {
            Gizmos.color = c;
            Gizmos.DrawLine(new Vector3(x, floor), new Vector3(x, floor + h));
            Gizmos.DrawLine(new Vector3(x - 0.15f, floor), new Vector3(x + 0.15f, floor));
        }
    }
}
