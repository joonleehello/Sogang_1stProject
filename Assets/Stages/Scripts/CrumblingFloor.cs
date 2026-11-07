using UnityEngine;
using Game.Core;
using Game.Combat;

namespace Game.Stages.Remix
{
    /// <summary>
    /// G1 (stage 2/3 only): a solid block that shakes for <see cref="warn"/> seconds once the
    /// player stands on it, then falls away and comes back after <see cref="back"/> seconds.
    /// While the player stands on it, the pit respawn point (SafePos) is moved to
    /// <see cref="safeAnchor"/> so a fall never puts the player back on a floor that is gone.
    /// Uses the shared <see cref="SwitchBlock"/> as its collider; the shared scripts are untouched.
    /// </summary>
    [RequireComponent(typeof(SwitchBlock))]
    public class CrumblingFloor : MonoBehaviour, IGameTick
    {
        [Tooltip("Seconds of shaking between the first step and the fall.")]
        public float warn = 0.6f;
        [Tooltip("Seconds until a fallen block comes back (only when the player is not inside it).")]
        public float back = 3.2f;
        [Tooltip("Where a pit fall returns the player while this block is the last footing.")]
        public Transform safeAnchor;
        [Tooltip("The block's picture (shakes, hidden while fallen through SwitchBlock.showWhenOn).")]
        public SpriteRenderer art;

        SwitchBlock block;
        Vector3 artPos;
        float t = -1f, downT;
        bool down;

        public int TickOrder => Core.TickOrder.Stage + 2;

        void Awake()
        {
            block = GetComponent<SwitchBlock>();
            if (art) artPos = art.transform.localPosition;
        }

        void OnEnable() { if (Application.isPlaying) GameLoop.Register(this); }
        void OnDisable() { if (Application.isPlaying) GameLoop.Unregister(this); }

        public void GameTick(float dt)
        {
            var p = World.Player;
            if (!p || !block) return;
            if (p.Dead) { if (down || t >= 0) Restore(false); return; }
            var b = block.WorldBox;
            var f = p.Feet;
            bool standing = p.Motor && p.Motor.OnGround && f.x > b.xMin - 0.22f && f.x < b.xMax + 0.22f && Mathf.Abs(f.y - b.yMax) < 0.14f;

            if (!down)
            {
                if (standing && t < 0) { t = 0; Sfx.Chop(); }
                if (t >= 0)
                {
                    t += dt;
                    float k = Mathf.Clamp01(t / warn);
                    if (art) art.transform.localPosition = artPos + new Vector3(Mathf.Sin(t * 70f) * 0.035f * k, -0.03f * k, 0);
                    if (t >= warn) Fall(b);
                }
            }
            else
            {
                downT += dt;
                if (downT >= back && !p.HurtBox().Overlaps(b)) Restore(true);
            }

            if (safeAnchor && p.SafePos.x > b.xMin - 0.3f && p.SafePos.x < b.xMax + 0.3f && Mathf.Abs(p.SafePos.y - b.yMax) < 0.2f)
                p.SafePos = safeAnchor.position;
        }

        void Fall(Box b)
        {
            down = true; downT = 0; t = -1;
            block.On = false;
            if (art) art.transform.localPosition = artPos;
            Sfx.Shatter(); World.Shake(0.03f, 0.12f);
            if (World.Fx)
            {
                World.Fx.Burst(b.Center, 22, Palette.Ink, 2.4f, PartKind.Ink, new PartOpts(size: 0.06f, grav: -8f, max: 0.8f));
                World.Fx.Burst(b.Center, 10, Palette.Hex(0x2a241a), 1.6f, PartKind.Ash, new PartOpts(size: 0.04f, grav: -2f, max: 0.9f, drag: 3f));
            }
        }

        void Restore(bool fx)
        {
            down = false; downT = 0; t = -1;
            block.On = true;
            if (art) art.transform.localPosition = artPos;
            if (fx && World.Fx) World.Fx.Burst(block.WorldBox.Center, 8, Palette.Hex(0x2a241a), 1f, PartKind.Ash, new PartOpts(size: 0.035f, grav: 0.4f, max: 0.5f, drag: 4f));
        }

        void OnDrawGizmos()
        {
            if (!block) block = GetComponent<SwitchBlock>();
            if (block) block.WorldBox.DrawGizmo(new Color(1f, 0.55f, 0.2f, 0.9f));
        }
    }
}
