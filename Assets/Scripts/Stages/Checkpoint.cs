using UnityEngine;
using Game.Core;

namespace Game.Stages
{
    /// <summary>
    /// Small shrine (spec 3-14): touching it makes it the respawn point and refills hp, potions and
    /// talismans; F opens the bag to swap seals. This object sits at the shrine's feet.
    /// The shrine picture is assigned by the scene builder; the glow is drawn from prop_glow.
    /// </summary>
    public class Checkpoint : MonoBehaviour
    {
        public SpriteRenderer shrine;
        public SpriteRenderer glow;

        [System.NonSerialized] public bool reached;
        [Tooltip("Pictures lit while the F prompt is up. Empty: the shrine picture, or the prop standing on this spot.")]
        public SpriteRenderer[] highlight = new SpriteRenderer[0];

        /// <summary>What the interact prompt lights: the set list, the shrine picture, or the nearest small prop over this spot.</summary>
        public SpriteRenderer[] Highlight
        {
            get
            {
                if (highlight != null && highlight.Length > 0) return highlight;
                if (shrine) return highlight = new[] { shrine };
                // the lantern placed on this spot by the map tools is the child "Art"
                foreach (var r in GetComponentsInChildren<SpriteRenderer>())
                    if (r != glow && r.name == "Art") return highlight = new[] { r };
                var best = Game.UI.InteractPrompt.PropAt(Pos + new Vector2(0, 0.45f), 2.2f, 3f, transform);
                return highlight = best ? new[] { best } : new SpriteRenderer[0];
            }
        }

        public Vector2 Pos => transform.position;

        /// <summary>Create the glow child if missing (shrine picture: builder only).</summary>
        public void Rebuild()
        {
            glow = StageArt.Child(transform, "Glow", "prop_glow", "Props", 5);
            StageArt.Circle(glow, new Vector2(0, 0.4f), 0.46f);
        }

        void Awake() { if (!glow) Rebuild(); }

        public void Tint(Color ground) { if (shrine) shrine.color = new Color(ground.r, ground.g, ground.b, 0.95f); }

        /// <summary>Per frame: gold pulse once reached, a faint white otherwise.</summary>
        public void Draw(float now)
        {
            if (reached) StageArt.Alpha(glow, Palette.Hex(0xffd27a), 0.18f + Mathf.Sin(now * 2) * 0.05f);
            else StageArt.Alpha(glow, Color.white, 0.06f);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.82f, 0.48f, 0.8f);
            Gizmos.DrawWireCube(transform.position, new Vector3(1.4f, 1.2f));
            StageGizmos.Label(transform.position + new Vector3(-0.7f, 0.9f), name);
        }
    }
}
