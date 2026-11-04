using UnityEngine;
using Ofuda.Core;

namespace Ofuda.Stages
{
    public enum BambooState { Stand, Fall, Down }

    /// <summary>
    /// The shortcut bamboo (spec 4-9): a blade hit at its base or a player talisman anywhere on the
    /// trunk fells it to the left; once flat it switches on its one-way <see cref="bridge"/> block.
    /// This object sits at the base. A red strip near the base marks it while it stands.
    /// </summary>
    public class FellingBamboo : MonoBehaviour
    {
        [Tooltip("Trunk length in units (prototype 19.2 tiles).")]
        public float length = 7.68f;
        public SwitchBlock bridge;
        public SpriteRenderer trunk, mark, markGlow;

        [System.NonSerialized] public BambooState state = BambooState.Stand;
        [System.NonSerialized] public float ang, av;

        public bool Standing => state == BambooState.Stand;
        public Vector2 Base => transform.position;
        /// <summary>Blade box at the base: 0.36u wide, 3.2u tall.</summary>
        public Box BladeBox => new(Base.x - 0.18f, Base.y, 0.36f, 3.2f);
        /// <summary>Talisman box: 0.44u wide, 4u tall.</summary>
        public Box ProjBox => new(Base.x - 0.22f, Base.y, 0.44f, 4f);

        public void Rebuild()
        {
            var pivot = transform.Find("Pivot");
            if (!pivot) { pivot = new GameObject("Pivot").transform; pivot.SetParent(transform, false); }
            trunk = StageArt.Child(pivot, "Trunk", "prop_bamboo", "Props", 0);
            trunk.transform.localPosition = Vector3.zero;
            if (trunk.sprite) { float k = length / trunk.sprite.bounds.size.y; trunk.transform.localScale = new Vector3(1, k, 1); }
            mark = StageArt.Child(pivot, "Mark", "prop_bamboo_mark", "Props", 2);
            mark.transform.localPosition = new Vector3(0, 0.9f, 0);
            markGlow = StageArt.Child(pivot, "MarkGlow", "prop_glow_small", "Props", 1);
            StageArt.Circle(markGlow, new Vector2(0, 1.05f), 0.3f);
            Draw(0);
        }

        void Awake() { if (!trunk) Rebuild(); }

        public void Draw(float now)
        {
            if (!trunk) return;
            var pivot = trunk.transform.parent;
            // prototype tip = base + (-sin a, cos a) * len: counter-clockwise, falling to the left
            pivot.localRotation = Quaternion.Euler(0, 0, ang * Mathf.Rad2Deg);
            pivot.localPosition = new Vector3(0, state == BambooState.Down ? 0.08f : 0f, 0);
            bool stand = state == BambooState.Stand;
            float pulse = 0.6f + Mathf.Sin(now * 4) * 0.3f;
            if (mark) { mark.enabled = stand; mark.color = new Color(1, 1, 1, pulse); }
            if (markGlow) { if (stand) StageArt.Alpha(markGlow, Color.white, 0.15f * pulse); else markGlow.enabled = false; }
        }

        void OnDrawGizmos()
        {
            BladeBox.DrawGizmo(new Color(1f, 0.3f, 0.3f, 0.8f));
            Gizmos.color = new Color(1f, 1f, 0.6f, 0.6f);
            Gizmos.DrawLine(Base, Base + Vector2.up * length);
            Gizmos.DrawLine(Base, Base + Vector2.left * length);
            StageGizmos.Label(Base + new Vector2(0.2f, 3.4f), "felling bamboo");
        }
    }
}
