using UnityEngine;
using Game.Core;

namespace Game.Combat
{
    public enum PartKind { Dot, Ink, Paper, Spark, Ash, Shard }

    /// <summary>
    /// Optional particle overrides. Null fields use the call's defaults. <c>grav</c> is u/s² on the
    /// Unity axis: positive pushes UP and is added to vy each second (prototype 600 down = -6).
    /// </summary>
    public struct PartOpts
    {
        public float? size, grav, max, drag;
        public PartOpts(float? size = null, float? grav = null, float? max = null, float? drag = null) { this.size = size; this.grav = grav; this.max = max; this.drag = drag; }
    }

    /// <summary>
    /// World-space hit effects drawn as one procedural mesh per layer each frame: particles,
    /// slash arcs, star flashes, rings, the red unparryable warning, lines.
    /// Two instances exist per scene: <c>World.Fx</c> (behind actors) and <c>World.FxTop</c> (in front).
    /// All lengths are world units, speeds u/s, angles radians counter-clockwise (+y up).
    /// API contract shared by Player, Enemies and Combat code; the body is the Combat port.
    /// </summary>
    public partial class FxSystem : MonoBehaviour
    {
        /// <summary>Particles flying out in every direction.</summary>
        public void Burst(Vector2 p, int n, Color color, float speed, PartKind kind = PartKind.Dot, PartOpts o = default) => BurstImpl(p, n, color, speed, kind, o);

        /// <summary>Particles thrown towards dirX (+1 right, -1 left) within <paramref name="spread"/> radians.</summary>
        public void Directional(Vector2 p, int n, Color color, int dirX, float spread, float speed, PartKind kind = PartKind.Spark, PartOpts o = default) => DirectionalImpl(p, n, color, dirX, spread, speed, kind, o);

        /// <summary>Crescent sweep around <paramref name="center"/>, mirrored by facing <paramref name="f"/>.</summary>
        public void Slash(Vector2 center, int f, float r, float a0, float a1, Color color, float width = 0.14f, float max = 0.16f, float tilt = 0f) => SlashImpl(center, f, r, a0, a1, color, width, max, tilt);

        /// <summary>Eight-point star flash (parry, glint, plunge).</summary>
        public void Star(Vector2 p, float size = 0.26f, Color? color = null, float max = 0.22f) => StarImpl(p, size, color ?? Color.white, max);

        /// <summary>Red unparryable telegraph: swirl then a cross flare with a short white flicker.</summary>
        public void RedWarn(Vector2 p, float total, float size = 1f) => RedWarnImpl(p, total, size);

        /// <summary>Expanding ring. <paramref name="flat"/> squashes it vertically.</summary>
        public void Ring(Vector2 p, float r0, float r1, Color color, float max = 0.4f, float width = 0.06f, float flat = 1f) => RingImpl(p, r0, r1, color, max, width, flat);

        public void Line(Vector2 a, Vector2 b, Color color, float width, float max) => LineImpl(a, b, color, width, max);

        /// <summary>Advance every effect by <paramref name="dt"/> and rebuild the mesh. Called by the combat director.</summary>
        public void Step(float dt) => StepImpl(dt);

        partial void BurstImpl(Vector2 p, int n, Color color, float speed, PartKind kind, PartOpts o);
        partial void DirectionalImpl(Vector2 p, int n, Color color, int dirX, float spread, float speed, PartKind kind, PartOpts o);
        partial void SlashImpl(Vector2 center, int f, float r, float a0, float a1, Color color, float width, float max, float tilt);
        partial void StarImpl(Vector2 p, float size, Color color, float max);
        partial void RedWarnImpl(Vector2 p, float total, float size);
        partial void RingImpl(Vector2 p, float r0, float r1, Color color, float max, float width, float flat);
        partial void LineImpl(Vector2 a, Vector2 b, Color color, float width, float max);
        partial void StepImpl(float dt);
    }
}
