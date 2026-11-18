using UnityEngine;
using Game.Core;

namespace Game.Stages
{
    /// <summary>Breakable jar (spec 4-8): one blade hit breaks it and gives <see cref="souls"/>. Sits at its feet.</summary>
    public class Jar : MonoBehaviour
    {
        public int souls = 50;
        public SpriteRenderer body, glow;
        [Tooltip("Colour the jar is multiplied by underground.")]
        public Color caveTint = new(0.36f, 0.52f, 0.62f, 1f);

        [System.NonSerialized] public bool broken;

        public Vector2 Pos => transform.position;
        /// <summary>Blade hit box: 0.4u wide, 0.54u tall from the feet.</summary>
        public Box HitBox => new(Pos.x - 0.2f, Pos.y, 0.4f, 0.54f);

        public void Rebuild()
        {
            body = StageArt.Child(transform, "Body", "prop_jar", "Props", 10);
            body.transform.localPosition = Vector3.zero;
            glow = StageArt.Child(transform, "Glow", "prop_glow_small", "Props", 11);
            StageArt.Circle(glow, new Vector2(0, 0.24f), 0.07f);
        }

        void Awake() { if (!body) Rebuild(); }

        public void Draw(float now)
        {
            if (body) body.enabled = !broken;
            if (broken) { if (glow) glow.enabled = false; return; }
            // underground the clay takes the cave's cold light, like the lift and the rest of the props there
            if (body)
            {
                float k = ZoneBackdrop.CaveLight;
                body.color = Color.Lerp(Color.white, caveTint, k);
            }
            StageArt.Alpha(glow, Palette.Hex(0xfff2d0), 0.25f + Mathf.Sin(now * 3 + Pos.x * 100f) * 0.15f);
        }

        void OnDrawGizmos()
        {
            HitBox.DrawGizmo(new Color(1f, 0.95f, 0.8f, 0.8f));
            StageGizmos.Label(transform.position + new Vector3(-0.2f, 0.75f), $"jar {souls}");
        }
    }
}
