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

        void OnEnable() { if (anchor == Vector2.zero) anchor = transform.position; }

        void LateUpdate()
        {
            if (!Application.isPlaying) { anchor = transform.position; return; }
            var cam = World.Camera ? World.Camera.transform : Camera.main ? Camera.main.transform : null;
            if (!cam) return;
            Vector2 c = cam.position;
            var p = new Vector3(anchor.x + (c.x - anchor.x) * follow, anchor.y + (c.y - anchor.y) * followY, transform.position.z);
            transform.position = p;
        }
    }
}
