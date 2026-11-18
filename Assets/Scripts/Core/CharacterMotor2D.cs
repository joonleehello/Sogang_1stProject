using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Rigidbody2D wrapper shared by the player and enemies. Game code sets <see cref="Velocity"/>
    /// in its tick; physics is stepped by <see cref="GameLoop"/>; this component then works out
    /// whether the body stands on something and raises <see cref="Landed"/>.
    /// The transform pivot is the feet. Gravity comes from Project Settings (-26 u/s²) times
    /// <see cref="gravityMultiplier"/>.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public class CharacterMotor2D : MonoBehaviour, IGameTick
    {
        [Header("Body (units)")]
        public float width = 0.44f;
        public float height = 1.12f;

        [Header("Movement")]
        public float maxFall = 19f;
        [Tooltip("Set every tick by the owner (apex hang 0.55, faster fall 1.12).")]
        public float gravityMultiplier = 1f;
        public bool useGravity = true;
        [Tooltip("Stop at ledge edges instead of walking off (enemies keep to their floor).")]
        public bool edgeStop;
        [Tooltip("Walk up a ledge this high (u) without jumping. 0 = off (enemies); the player steps one tile.")]
        public float stepUp;

        public LayerMask groundMask;
        public LayerMask oneWayMask;

        public Rigidbody2D Body { get; private set; }
        public BoxCollider2D Collider { get; private set; }
        public bool OnGround { get; private set; }
        /// <summary>Normal of the ground under the feet (up on flat ground; tilted on a slope collider).</summary>
        public Vector2 GroundNormal { get; private set; } = Vector2.up;
        float slopeT = -10f; // last time the feet stood on a slope
        bool onSlopeLine;     // held on a SlopeWalk line this tick
        public bool OnOneWay { get; private set; }

        /// <summary>Raised the frame the body lands, with the downward speed it hit at (u/s, positive).</summary>
        public event Action<float> Landed;

        /// <summary>Horizontal limits for the feet (arena walls). Null = no clamp.</summary>
        public Vector2? XBounds;

        public Vector2 Position => Body.position;
        public Vector2 Velocity { get => Body.linearVelocity; set => Body.linearVelocity = value; }
        // on a SlopeWalk line the body moves along the incline at the walker's speed, so its horizontal part is
        // smaller; Vx reads back the walker's own (flat) speed so acceleration code does not see it shrink
        public float Vx { get => Body.linearVelocity.x / (onSlopeLine ? slopeScale : 1f); set => Body.linearVelocity = new Vector2(value, Body.linearVelocity.y); }
        float slopeScale = 1f;
        public float Vy { get => Body.linearVelocity.y; set => Body.linearVelocity = new Vector2(Body.linearVelocity.x, value); }

        float dropUntil = -1, fallSpeed;
        readonly System.Collections.Generic.List<Collider2D> dropIgnored = new();
        PreStep pre;
        readonly ContactPoint2D[] supportContacts = new ContactPoint2D[16];
        readonly ContactPoint2D[] seamContacts = new ContactPoint2D[16];

        public int TickOrder => Core.TickOrder.Motors;

        void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            Collider = GetComponent<BoxCollider2D>();
            Body.bodyType = RigidbodyType2D.Dynamic;
            Body.freezeRotation = true;
            Body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            Body.sleepMode = RigidbodySleepMode2D.NeverSleep;
            Body.interpolation = RigidbodyInterpolation2D.None;
            if (!Collider.sharedMaterial) Collider.sharedMaterial = new PhysicsMaterial2D("NoFriction") { friction = 0, bounciness = 0 };
            if (groundMask == 0) groundMask = LayerMask.GetMask("Ground");
            if (oneWayMask == 0) oneWayMask = LayerMask.GetMask("OneWay");
            ApplySize();
            pre = new PreStep(this);
        }

        /// <summary>Gap Box2D leaves between resting colliders (two contact offsets minus the solver slop).</summary>
        public static float Skin => Physics2D.defaultContactOffset * 2f - 0.005f;

        public void ApplySize()
        {
            if (!Collider) Collider = GetComponent<BoxCollider2D>();
            Collider.size = new Vector2(width, height);
            // Box2D rests bodies a contact gap above the floor; lift the box by that gap so the
            // transform pivot (the feet) sits exactly on the ground line
            Collider.offset = new Vector2(0, height * 0.5f + Skin);
        }

        void OnEnable() { GameLoop.Register(this); if (pre != null) GameLoop.Register(pre); }
        void OnDisable() { GameLoop.Unregister(this); if (pre != null) GameLoop.Unregister(pre); }

        /// <summary>Move instantly (respawn, execution dash). Keeps velocity unless told otherwise.</summary>
        public void Teleport(Vector2 feet, bool stop = true)
        {
            Body.position = feet;
            transform.position = feet;
            if (stop) Body.linearVelocity = Vector2.zero;
        }

        /// <summary>Fall through one-way platforms for <paramref name="seconds"/> (down + jump).</summary>
        public void DropThrough(float seconds)
        {
            dropUntil = GameClock.Now + seconds;
            Collider.excludeLayers |= oneWayMask;
            // excludeLayers alone left the standing contact with the plank in place (down + jump did nothing),
            // so ignore the planks under the feet outright for the drop, and start the fall just below the
            // plank's top so the one-way effector no longer treats the body as standing on it
            var feet = Body.position;
            var hits = Physics2D.OverlapBoxAll(feet + new Vector2(0, -0.07f), new Vector2(width * 0.9f, 0.16f), 0, oneWayMask);
            foreach (var h in hits)
            {
                if (!h || h.isTrigger) continue;
                Physics2D.IgnoreCollision(Collider, h, true);
                dropIgnored.Add(h);
            }
            if (dropIgnored.Count > 0)
            {
                feet.y -= 0.16f;
                Body.position = feet; transform.position = feet;
            }
            OnGround = false;
        }

        public bool Dropping => GameClock.Now < dropUntil;

        /// <summary>
        /// A ledge no higher than <see cref="stepUp"/> right ahead (rock only): lift the feet onto it so a one-tile
        /// rise in the floor (out of a pool, a rough floor) is walked up instead of stopping the body dead.
        /// </summary>
        void StepUp(float dir)
        {
            var pos = Body.position;
            float front = pos.x + dir * (width * 0.5f + 0.03f);
            // blocked at shin height, open above the step for the whole body
            // (probed from just above the feet: a plank set a hair below the rock beside it leaves a lip of a few
            // hundredths that stopped the body dead)
            // a seam where a plank meets rock at exactly the same height: no lip at all, yet the solver reports the
            // edge of the next collider as a wall at the feet (stuck walking off the start footbridge). Ride over it.
            // (only where the way ahead is open above the feet: against a real wall the contacts look the same)
            bool open = !Physics2D.OverlapArea(new Vector2(front - 0.02f, pos.y + 0.07f), new Vector2(front + 0.06f * dir, pos.y + 0.5f), groundMask);
            int nc = open ? Collider.GetContacts(seamContacts) : 0;
            for (int i = 0; i < nc; i++)
            {
                var c = seamContacts[i];
                if (Mathf.Abs(c.normal.x) > 0.9f && Mathf.Sign(c.normal.x) == -dir && c.point.y < pos.y + 0.06f)
                {
                    pos.y += 0.05f; pos.x += dir * 0.04f;
                    Body.position = pos; transform.position = pos;
                    return;
                }
            }
            var shin = Physics2D.OverlapArea(new Vector2(front - 0.02f, pos.y + 0.012f), new Vector2(front + 0.02f, pos.y + Mathf.Min(0.16f, stepUp)), groundMask);
            if (!shin) return;
            var hit = Physics2D.Raycast(new Vector2(front + dir * 0.02f, pos.y + stepUp + 0.02f), Vector2.down, stepUp + 0.02f, groundMask);
            if (!hit || hit.point.y <= pos.y + 0.004f) return;
            float rise = hit.point.y - pos.y;
            var room = Physics2D.OverlapBox(new Vector2(pos.x + dir * 0.06f, pos.y + rise + Skin + height * 0.5f + 0.02f), new Vector2(width * 0.96f, height - 0.04f), 0, groundMask);
            if (room) return;
            pos.y += rise + 0.01f;
            pos.x += dir * 0.06f;
            Body.position = pos; transform.position = pos;
        }

        /// <summary>Is there floor (solid or platform) right under (x, feet y)?</summary>
        public bool HasSupportAt(float x) => LevelQuery.HasSupport(new Vector2(x, Body.position.y), Dropping);

        void Before(float dt)
        {
            if (!Dropping && (Collider.excludeLayers & oneWayMask) != 0) Collider.excludeLayers &= ~oneWayMask;
            if (!Dropping && dropIgnored.Count > 0)
            {
                foreach (var c in dropIgnored) if (c) Physics2D.IgnoreCollision(Collider, c, false);
                dropIgnored.Clear();
            }
            Body.gravityScale = useGravity ? gravityMultiplier : 0f;
            var v = Body.linearVelocity;
            if (v.y < -maxFall) v.y = -maxFall;
            if (edgeStop && OnGround && v.x != 0)
            {
                float ahead = Body.position.x + Mathf.Sign(v.x) * (width * 0.5f * 0.6f + Mathf.Abs(v.x) * dt);
                if (!LevelQuery.HasSupport(new Vector2(ahead, Body.position.y), false)) v.x = 0;
            }
            if (stepUp > 0 && OnGround && !onSlopeLine && Mathf.Abs(v.x) > 0.05f && v.y <= 0.01f) StepUp(Mathf.Sign(v.x));
            // on a slope: move along it (no hops off it going down, no pushing into it going up), and stand
            // still on it without gravity pulling the body down the incline
            // (walking up it the body rises too, so anything up to the slope's own rise is still walking, not a jump)
            if (onSlopeLine && OnGround && v.y <= Mathf.Abs(v.x) + 0.3f)
            {
                // on a SlopeWalk line: walk along it at the same speed as on flat ground (the run speed turned
                // along the incline); GameTick puts the feet back on the line after physics
                Body.gravityScale = 0f;
                float s = v.x; // set this tick by the walker (Vx), still flat speed
                slopeScale = Mathf.Max(0.3f, GroundNormal.y);
                v = Mathf.Abs(s) < 0.05f ? Vector2.zero : new Vector2(s * GroundNormal.y, -s * GroundNormal.x);
            }
            else if (stepUp > 0 && OnGround && GroundNormal.y < 0.985f && GroundNormal.y > 0.5f
                && v.y <= Mathf.Abs(v.x) * Mathf.Abs(GroundNormal.x / GroundNormal.y) + 0.15f)
            {
                Body.gravityScale = 0f;
                v.y = Mathf.Abs(v.x) < 0.05f ? 0f : -v.x * GroundNormal.x / GroundNormal.y;
            }
            // over the top of a slope onto flat ground: drop what is left of the climb instead of hopping
            else if (stepUp > 0 && OnGround && GroundNormal.y >= 0.985f && v.y > 0.05f && v.y <= Mathf.Abs(v.x) + 0.3f && Time.time - slopeT < 0.4f) v.y = 0f;
            Body.linearVelocity = v;
            fallSpeed = -v.y;
        }

        public void GameTick(float dt)
        {
            if (XBounds.HasValue)
            {
                var b = XBounds.Value; var p = Body.position;
                float cx = Mathf.Clamp(p.x, b.x + width * 0.25f, b.y - width * 0.25f);
                if (cx != p.x) { Body.position = new Vector2(cx, p.y); Body.linearVelocity = new Vector2(0, Body.linearVelocity.y); }
            }
            bool was = OnGround;
            var feet = Body.position;
            OnGround = false; OnOneWay = false;
            // walking up a slope moves the body upward too: it still stands on the ground then
            // (a slope right under the feet, and rising no faster than walking up it: not a jump)
            var under = stepUp > 0 ? Physics2D.Raycast(feet + new Vector2(0, 0.06f), Vector2.down, 0.4f, groundMask) : default;
            // the ground is right under the feet and the body rises no faster than it walks: walking up (onto or off
            // a slope), not a jump (a jump starts at jumpVel, well above any walking speed)
            bool climbing = under && under.normal.y > 0.5f && under.distance < 0.3f && Body.linearVelocity.y > 0.05f
                && Body.linearVelocity.y <= Mathf.Abs(Body.linearVelocity.x) + 0.3f
                && (under.normal.y < 0.985f || Time.time - slopeT < 0.4f || was);
            if (Body.linearVelocity.y <= 0.05f || climbing)
            {
                // a thin box just below the feet, slightly narrower than the body
                var size = new Vector2(width * 0.9f, 0.02f);
                var center = feet + new Vector2(0, -0.012f);
                var hit = Physics2D.OverlapBox(center, size, 0, groundMask);
                if (hit) OnGround = true;
                else if (!Dropping)
                {
                    var plat = Physics2D.OverlapBox(center, size, 0, oneWayMask);
                    // a platform only counts when the feet are on its top, not passing up through it
                    if (plat && feet.y >= plat.bounds.max.y - 0.04f) { OnGround = true; OnOneWay = true; }
                }
                // A corner of the full body can rest on a ledge outside the narrower probe.
                // Use actual upward contacts as a fallback; wall/ceiling contacts never ground us.
                if (!OnGround)
                {
                    int count = Body.GetContacts(supportContacts);
                    int mask = groundMask | (Dropping ? 0 : oneWayMask.value);
                    for (int i = 0; i < count; i++)
                    {
                        var contact = supportContacts[i];
                        var other = contact.collider == Collider ? contact.otherCollider : contact.collider;
                        if (!other || other.isTrigger || (mask & (1 << other.gameObject.layer)) == 0
                            || contact.normal.y < 0.5f || contact.point.y > feet.y + Skin + 0.08f) continue;
                        OnGround = true;
                        OnOneWay = (oneWayMask.value & (1 << other.gameObject.layer)) != 0;
                        break;
                    }
                }
            }
            // walking down a stair of one-tile steps: stay on the ground instead of dropping off each step
            // (the slope down to the river read as a run of tiny falls). Only for walkers that step up too.
            if (!OnGround && was && stepUp > 0 && !Dropping && Body.linearVelocity.y <= 0.05f)
            {
                var down = Physics2D.BoxCast(feet + new Vector2(0, 0.05f), new Vector2(width * 0.8f, 0.02f), 0, Vector2.down, stepUp + 0.05f, groundMask | oneWayMask.value);
                if (down && down.normal.y > 0.7f && down.distance > 0.02f)
                {
                    float drop = down.distance - 0.05f;
                    Body.position = new Vector2(feet.x, feet.y - drop);
                    Body.linearVelocity = new Vector2(Body.linearVelocity.x, 0);
                    OnGround = true; OnOneWay = (oneWayMask.value & (1 << down.collider.gameObject.layer)) != 0;
                }
            }
            // a painted incline (SlopeWalk): the feet stay exactly on its line while walking, no hops, no slides
            onSlopeLine = false;
            if (stepUp > 0 && !Dropping && Game.Stages.SlopeWalk.At(feet.x, out float sy, out var sn))
            {
                var vel = Body.linearVelocity;
                float gap = feet.y - sy;
                bool walking = vel.y <= Mathf.Abs(vel.x) + 0.3f;
                if (walking && gap > -0.3f && gap < 0.3f && (was || OnGround || gap < 0.12f))
                {
                    Body.position = new Vector2(feet.x, sy);
                    Body.linearVelocity = new Vector2(vel.x, 0f);
                    OnGround = true; OnOneWay = false; onSlopeLine = true;
                }
            }
            GroundNormal = Vector2.up;
            if (onSlopeLine && Game.Stages.SlopeWalk.At(Body.position.x, out _, out var sn2)) { GroundNormal = sn2; slopeT = Time.time; }
            else if (OnGround)
            {
                var g = Physics2D.Raycast(Body.position + new Vector2(0, 0.06f), Vector2.down, 0.3f, groundMask);
                if (g && g.normal.y > 0.5f) GroundNormal = g.normal;
                if (GroundNormal.y < 0.985f) slopeT = Time.time;
            }
            if (OnGround && !was && fallSpeed > 2f) Landed?.Invoke(fallSpeed);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(transform.position + new Vector3(0, height * 0.5f), new Vector3(width, height));
        }

        class PreStep : IGameTick
        {
            readonly CharacterMotor2D m;
            public PreStep(CharacterMotor2D m) { this.m = m; }
            public int TickOrder => Core.TickOrder.Physics - 10;
            public void GameTick(float dt) { if (m) m.Before(dt); }
        }
    }

    /// <summary>Static terrain queries on the Ground and OneWay layers.</summary>
    public static class LevelQuery
    {
        static int ground = -1, oneWay = -1;
        static int Ground => ground >= 0 ? ground : ground = LayerMask.GetMask("Ground");
        static int OneWay => oneWay >= 0 ? oneWay : oneWay = LayerMask.GetMask("OneWay");

        /// <summary>Floor (solid or platform) within 0.06u under a point at feet height.</summary>
        public static bool HasSupport(Vector2 feet, bool ignorePlatforms)
        {
            int mask = ignorePlatforms ? Ground : Ground | OneWay;
            return Physics2D.Raycast(feet + new Vector2(0, 0.03f), Vector2.down, 0.09f, mask);
        }

        /// <summary>Top of the nearest floor at or below <paramref name="from"/>, within <paramref name="reach"/> units.</summary>
        public static float? FloorBelow(Vector2 from, float reach = 20f)
        {
            var hit = Physics2D.Raycast(from + new Vector2(0, 0.02f), Vector2.down, reach + 0.02f, Ground | OneWay);
            return hit ? hit.point.y : (float?)null;
        }

        /// <summary>Is the point inside solid ground (not platforms)?</summary>
        public static bool PointSolid(Vector2 p) => Physics2D.OverlapPoint(p, Ground);

        /// <summary>Pools the player can wade in, as (x0, x1, bed, surface); WaterZone keeps it filled.</summary>
        public static readonly System.Collections.Generic.List<Vector4> Water = new();

        /// <summary>Are these feet standing in water?</summary>
        public static bool InWater(Vector2 feet)
        {
            foreach (var w in Water) if (feet.x > w.x && feet.x < w.y && feet.y < w.w + 0.06f && feet.y > w.w - 3f) return true;
            return false;
        }

        /// <summary>Is there a one-way platform right under these feet?</summary>
        public static bool OnPlank(Vector2 feet) => Physics2D.Raycast(feet + new Vector2(0, 0.03f), Vector2.down, 0.08f, OneWay);
    }
}
