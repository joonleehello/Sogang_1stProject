using UnityEngine;
using Game.Core;

namespace Game.Stages
{
    /// <summary>
    /// A bamboo plank you can jump up through and stand on (prototype Level.plat). This object sits
    /// at the middle of the plank's top edge; the collider is 0.12u thick below it (layer OneWay,
    /// PlatformEffector2D). The art is prop_platform tiled across <see cref="width"/>, hanging down.
    /// </summary>
    public class OneWayPlatform : MonoBehaviour
    {
        public float width = 2.4f;
        public const float Thickness = 0.12f;
        public SpriteRenderer art;
        [Tooltip("Solid deck (layer Ground): no dropping through with down + jump. For bridges over water or pits.")]
        public bool solid;

        public Box WorldBox { get { var p = (Vector2)transform.position; return new Box(p.x - width * 0.5f, p.y - Thickness, width, Thickness); } }

        /// <summary>Layer, collider, effector and the tiled picture (builder; safe to re-run).</summary>
        public void Configure()
        {
            gameObject.layer = LayerMask.NameToLayer(solid ? "Ground" : "OneWay");
            var col = GetComponent<BoxCollider2D>();
            if (!col) col = gameObject.AddComponent<BoxCollider2D>();
            col.size = new Vector2(width, Thickness);
            col.offset = new Vector2(0, -Thickness * 0.5f);
            var eff = GetComponent<PlatformEffector2D>();
            if (!eff) eff = gameObject.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true; eff.surfaceArc = 140f; eff.useSideFriction = false; eff.useSideBounce = false; // 180 also caught the plank ends from the side: jumping past a plank snagged on it
            // a solid deck keeps the one-way effector too: as a plain box its side caught the player walking onto
            // it from floor flush with its top (stuck at the start footbridge). Being on layer Ground is what stops
            // down + jump from dropping through it.
            col.usedByEffector = true;
            eff.enabled = true;

            art = StageArt.Child(transform, "Art", "prop_platform", "Terrain", 1);
            art.drawMode = SpriteDrawMode.Tiled;
            art.tileMode = SpriteTileMode.Continuous;
            float h = art.sprite ? art.sprite.bounds.size.y : 0.48f;
            art.size = new Vector2(width, h);
            // prop_platform pivots at its bottom centre and its plank is at the top of the picture
            art.transform.localPosition = new Vector3(0, -h, 0);
        }

        void OnDrawGizmos()
        {
            WorldBox.DrawGizmo(new Color(0.9f, 0.85f, 0.6f, 0.9f));
        }
    }
}
