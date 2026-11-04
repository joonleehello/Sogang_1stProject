using UnityEngine;

namespace Ofuda.Stages
{
    /// <summary>
    /// Big shrine between stages (spec 3-14): within 1.6u, F refills everything and opens the bag
    /// with the seal and offering (shop) tabs. This object sits at the shrine's feet.
    /// </summary>
    public class ShrineSpot : MonoBehaviour
    {
        public SpriteRenderer shrine;
        [Tooltip("Horizontal reach of the F prompt (prototype 160 px).")]
        public float reach = 1.6f;

        public Vector2 Pos => transform.position;

        public void Tint(Color ground) { if (shrine) shrine.color = new Color(ground.r, ground.g, ground.b, 1f); }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.82f, 0.48f, 0.8f);
            var p = transform.position;
            Gizmos.DrawLine(p + new Vector3(-reach, 0), p + new Vector3(reach, 0));
            Gizmos.DrawWireCube(p + new Vector3(0, 1.5f), new Vector3(2.6f, 3f));
            StageGizmos.Label(p + new Vector3(-1.3f, 3.2f), "big shrine");
        }
    }
}
