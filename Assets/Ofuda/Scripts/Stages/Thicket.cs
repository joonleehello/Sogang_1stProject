using UnityEngine;
using Ofuda.Core;

namespace Ofuda.Stages
{
    /// <summary>
    /// Bamboo thicket in front of a secret room (spec 4-8): three blade hits switch its block off.
    /// Player talismans stop on it. Put it on the same object as its <see cref="SwitchBlock"/>.
    /// </summary>
    [RequireComponent(typeof(SwitchBlock))]
    public class Thicket : MonoBehaviour
    {
        public int hp = 3;
        public SpriteRenderer stalks;
        [Tooltip("White cut line shown once it has been hit (a hint that it breaks).")]
        public SpriteRenderer cut;

        [System.NonSerialized] public int hits;

        SwitchBlock block;
        public SwitchBlock Block => block ? block : block = GetComponent<SwitchBlock>();
        public int Hp => hp - hits;

        /// <summary>Stalk picture fitted to the block (prop_thicket, 0.14u taller than the block) and the cut line.</summary>
        public void Rebuild()
        {
            var b = Block;
            stalks = StageArt.Child(transform, "Stalks", "prop_thicket", "Props", 0);
            stalks.transform.localPosition = new Vector3(0, -b.size.y * 0.5f, 0);
            StageArt.Fit(stalks, b.size.x, b.size.y + 0.14f);
            if (!b.showWhenOn.Contains(stalks)) b.showWhenOn.Add(stalks);

            cut = StageArt.Child(transform, "Cut", "white", "Props", 1);
            // from (xMin-0.04, 40% down) to (xMax+0.04, 55% down)
            Vector2 a = new(-b.size.x * 0.5f - 0.04f, b.size.y * 0.5f - b.size.y * 0.4f), c = new(b.size.x * 0.5f + 0.04f, b.size.y * 0.5f - b.size.y * 0.55f);
            var d = c - a;
            cut.transform.localPosition = (a + c) * 0.5f;
            cut.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            if (cut.sprite) { var s = cut.sprite.bounds.size; cut.transform.localScale = new Vector3(d.magnitude / s.x, 0.02f / s.y, 1); }
            cut.color = new Color(1, 1, 1, 0.5f);
            cut.enabled = false;
        }

        void Awake() { if (!stalks) Rebuild(); }

        public void Draw() { if (cut) cut.enabled = Block.on && Hp < hp; }
    }
}
