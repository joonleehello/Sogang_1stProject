using UnityEngine;

namespace Game.Stages
{
    public enum PickupKind { Seal, Shard, Bundle, Scroll, Special, Potion, Ultimate }

    /// <summary>
    /// A floating item (prototype Pickup). Seal: <see cref="refId"/> is the seal id; Special: the
    /// element ("fire", "bind"); Scroll: <see cref="id"/> is the scroll id (scroll1, scroll3); Ultimate: unlocks
    /// the player's ultimate (RunState.UnlockUltimate), <see cref="refId"/> unused.
    /// Hidden pickups appear when an arena listing them in revealOnDone is cleared.
    /// This object sits at the item's feet point; the icon bobs 0.46u above it.
    /// </summary>
    public class Pickup : MonoBehaviour
    {
        public string id;
        public PickupKind kind;
        public string refId;
        public bool hidden;

        public SpriteRenderer icon, glow, glowOuter;

        [System.NonSerialized] public bool taken;

        public Vector2 Pos => transform.position;
        public bool Available => !taken && !hidden;

        /// <summary>IconSet id of the picture (prototype drawIcon names: bundle -> pouch, tal_fire -> talisman_fire).</summary>
        public string IconId => kind switch
        {
            PickupKind.Special => "talisman_" + (string.IsNullOrEmpty(refId) ? "basic" : refId.ToLowerInvariant()),
            PickupKind.Bundle => "pouch",
            PickupKind.Potion => "gourd",
            PickupKind.Seal => "seal",
            PickupKind.Shard => "shard",
            _ => "scroll",
        };

        public void Rebuild()
        {
            glowOuter = StageArt.Child(transform, "GlowOuter", "prop_glow", "Props", 10);
            glow = StageArt.Child(transform, "Glow", "prop_glow", "Props", 11);
            icon = StageArt.Child(transform, "Icon", IconId, "Props", 12);
            var s = icon.sprite;
            if (s) { float k = 0.34f / Mathf.Max(0.01f, s.bounds.size.x); icon.transform.localScale = new Vector3(k, k, 1); }
            Draw(0);
        }

        void Awake() { if (!icon) Rebuild(); }

        /// <summary>Per frame: bob and pulse (prototype drawProps items).</summary>
        public void Draw(float now)
        {
            bool on = Available;
            if (icon) icon.enabled = on;
            if (!on) { if (glow) glow.enabled = false; if (glowOuter) glowOuter.enabled = false; return; }
            float y = 0.46f + Mathf.Sin(now * 2.4f + Pos.x * 100f) * 0.05f;
            if (icon) icon.transform.localPosition = new Vector3(0, y, 0);
            StageArt.Circle(glow, new Vector2(0, y), 0.26f);
            StageArt.Circle(glowOuter, new Vector2(0, y), 0.4f);
            StageArt.Alpha(glow, Color.white, 0.12f);
            StageArt.Alpha(glowOuter, Color.white, 0.08f + Mathf.Sin(now * 3) * 0.04f);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = hidden ? new Color(0.6f, 0.6f, 1f, 0.8f) : new Color(1f, 1f, 1f, 0.8f);
            Gizmos.DrawWireSphere(transform.position + new Vector3(0, 0.46f), 0.26f);
            StageGizmos.Label(transform.position + new Vector3(-0.3f, 0.9f), $"{kind} {id}{(hidden ? " (hidden)" : "")}");
        }
    }
}
