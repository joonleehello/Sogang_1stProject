using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Stages
{
    /// <summary>
    /// A block that can be switched on and off (prototype Level.block): the thicket, the exit gate,
    /// the fallen-bamboo bridge. On = its collider is enabled and the listed renderers show.
    /// Solid blocks are on layer Ground; one-way blocks on layer OneWay with a PlatformEffector2D,
    /// 0.12u thick with the top at the box top. The box is <see cref="size"/> centred on this object.
    /// </summary>
    public class SwitchBlock : MonoBehaviour
    {
        public string id;
        [Tooltip("State at scene start.")]
        public bool on = true;
        public bool oneWay;
        public Vector2 size = new(0.4f, 0.4f);
        [Tooltip("Renderers shown only while the block is on (thicket stalks, gate rope).")]
        public List<Renderer> showWhenOn = new();

        BoxCollider2D col;

        public bool On
        {
            get => on;
            set { on = value; Apply(); }
        }

        public Box WorldBox { get { var p = (Vector2)transform.position; return new Box(p.x - size.x * 0.5f, p.y - size.y * 0.5f, size.x, size.y); } }

        /// <summary>Layer, collider and effector for the current settings (builder and Awake).</summary>
        public void Configure()
        {
            gameObject.layer = LayerMask.NameToLayer(oneWay ? "OneWay" : "Ground");
            col = GetComponent<BoxCollider2D>();
            if (!col) col = gameObject.AddComponent<BoxCollider2D>();
            col.size = size;
            col.offset = Vector2.zero;
            var eff = GetComponent<PlatformEffector2D>();
            if (oneWay)
            {
                if (!eff) eff = gameObject.AddComponent<PlatformEffector2D>();
                eff.useOneWay = true; eff.surfaceArc = 140f; eff.useSideFriction = false; eff.useSideBounce = false;
                col.usedByEffector = true;
            }
            else if (eff)
            {
                col.usedByEffector = false;
                if (Application.isPlaying) Destroy(eff); else DestroyImmediate(eff);
            }
            Apply();
        }

        void Awake()
        {
            col = GetComponent<BoxCollider2D>();
            if (!col) Configure();
            Apply();
        }

        void Apply()
        {
            if (col) col.enabled = on;
            foreach (var r in showWhenOn) if (r) r.enabled = on;
        }

        void OnDrawGizmos()
        {
            WorldBox.DrawGizmo(on ? new Color(0.6f, 0.9f, 0.4f, 0.9f) : new Color(0.6f, 0.9f, 0.4f, 0.3f));
            StageGizmos.Label(new Vector3(WorldBox.xMin, WorldBox.yMax + 0.2f), $"block {id}{(on ? "" : " (off)")}");
        }
    }
}
