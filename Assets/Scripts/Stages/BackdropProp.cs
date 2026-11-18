using Game.Core;
using UnityEngine;

namespace Game.Stages
{
    /// <summary>
    /// A single painted picture that stands far behind the play plane (the sacred tree across the river,
    /// the ghostly white trees in the grotto): it follows the camera by <see cref="follow"/>, so it drifts
    /// slower than the terrain and reads as distant. At <see cref="anchor"/> (camera centred there) it sits
    /// exactly where it was placed in the editor.
    /// </summary>
    [ExecuteAlways]
    public class BackdropProp : MonoBehaviour
    {
        [Tooltip("World point where the picture sits when the camera is centred on it (set from the editor position).")]
        public Vector2 anchor;
        [Tooltip("Share of the camera's motion the picture keeps (0 = in the world, 1 = fixed to the screen).")]
        [Range(0, 1)] public float follow = 0.5f;
        [Range(0, 1)] public float followY = 0.4f;

        Vector3 baseScale;

        /// <summary>
        /// Change how much of the camera's motion the picture keeps, without it jumping: the anchor is moved
        /// so the picture stays exactly where it is on screen at this moment.
        /// </summary>
        public void SetFollow(float newFollow)
        {
            var cam = World.Camera ? World.Camera.transform : Camera.main ? Camera.main.transform : null;
            if (!cam || newFollow >= 0.999f) { follow = newFollow; return; }
            float c = cam.position.x;
            float p = anchor.x + (c - anchor.x) * follow;
            anchor.x = (p - c * newFollow) / (1f - newFollow);
            follow = newFollow;
        }

        void OnEnable() { if (anchor == Vector2.zero) anchor = transform.position; }

        void LateUpdate()
        {
            if (!Application.isPlaying) { anchor = transform.position; return; }
            var cam = World.Camera ? World.Camera.transform : Camera.main ? Camera.main.transform : null;
            if (!cam) return;
            Vector2 c = cam.position;
            var p = new Vector3(anchor.x + (c.x - anchor.x) * follow, anchor.y + (c.y - anchor.y) * followY, transform.position.z);
            // when the view is pulled back, behave exactly like the backdrop layers (the black bamboo): grow by
            // ZoneBackdrop.ZoomK about the view centre, so the picture keeps its place and size among them
            if (baseScale.x == 0) baseScale = transform.localScale;
            float k = ZoneBackdrop.ZoomK;
            // like the layers: x grows about the view centre, y grows up from the bottom edge of the view
            var uc = World.Camera ? World.Camera.GetComponent<Camera>() : Camera.main;
            float halfH = uc ? uc.orthographicSize : 0f, halfH0 = halfH / Mathf.Max(0.01f, k);
            p = new Vector3(c.x + (p.x - c.x) * k, (c.y - halfH) + (p.y - (c.y - halfH0)) * k, p.z);
            transform.position = p;
            transform.localScale = new Vector3(baseScale.x * k, baseScale.y * k, baseScale.z);
        }
    }
}
