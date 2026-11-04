using UnityEngine;

namespace Ofuda.Stages
{
    /// <summary>
    /// Torii at the stage exit (spec 4-8). Its <see cref="block"/> stays on (a wall, with the red
    /// rope shown) until the arena marked opensGate is cleared. This object sits at the torii's feet.
    /// </summary>
    public class ExitGate : MonoBehaviour
    {
        public SwitchBlock block;
        public SpriteRenderer torii, rope;

        public bool Open => !block || !block.On;

        public void OpenGate() { if (block) block.On = false; }

        /// <summary>Torii frame and rope pictures (rope only while the block is on).</summary>
        public void Rebuild()
        {
            torii = StageArt.Child(transform, "Torii", "prop_torii", "Props", 0);
            torii.transform.localPosition = Vector3.zero;
            rope = StageArt.Child(transform, "Rope", "prop_torii_rope", "Props", 1);
            // rope line 0.6u under the beam (beam top 0.4u above the block), tassels to 0.9u
            float top = block ? block.size.y + 0.4f : 2.8f;
            rope.transform.localPosition = new Vector3(0, top - 0.9f, 0);
            if (block && !block.showWhenOn.Contains(rope)) block.showWhenOn.Add(rope);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.85f, 0.14f, 0.23f, 0.8f);
            Gizmos.DrawWireCube(transform.position + new Vector3(0, 1.5f), new Vector3(2f, 3f));
            StageGizmos.Label(transform.position + new Vector3(-1f, 3.2f), "exit gate");
        }
    }
}
