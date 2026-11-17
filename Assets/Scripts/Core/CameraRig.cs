using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Side-scroller camera (spec 3-10). Orthographic size 3.6 shows 12.8 × 7.2 units.
    /// Looks 0.9u ahead of the player's facing, keeps the player 30% up from the bottom,
    /// looks 1.2u lower while falling fast, stays inside the current bounds, shakes, and
    /// frames the pair during an execution. Runs on real time so it moves during hitstop.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraRig : MonoBehaviour, IRealTick
    {
        public float orthoSize = 3.6f;
        public float lookAhead = 0.9f;
        [Tooltip("Camera centre height above the player's feet.")]
        public float heightOffset = 1.44f;
        public float fallLook = 1.2f;
        public float followX = 5.5f, followY = 4f, followYFalling = 7f;

        [Tooltip("Platformer framing: while airborne the camera keeps the last ground height, so ordinary jumps do not bob the view; it follows once the player rises above that by jumpBand or drops below it.")]
        public bool holdJumpHeight;
        public float jumpBand = 1.7f;
        [Tooltip("Extra room below the level bottom the camera may show (painted maps draw rock past the edge).")]
        public float bottomMargin;

        [Tooltip("Level vertical extent (units). Camera never shows above top or below bottom.")]
        public float levelTop = 0f, levelBottom = -7.2f;

        /// <summary>Set by the execution cinematic: frame the midpoint and zoom in.</summary>
        public Vector2? FocusOverride;
        public float Zoom = 1f;
        /// <summary>Extra vertical look (u), set by scripted moments: the lift leads the view the way it travels.</summary>
        [System.NonSerialized] public float LookY;

        /// <summary>
        /// How much more of the world the view shows (1 = the normal 12.8 × 7.2). Big fights (the final
        /// boss) set <see cref="ViewScaleTarget"/>; the view eases there. Unlike <see cref="Zoom"/>, the
        /// background layers scale with it so they still fill the frame (see Parallax).
        /// </summary>
        public float ViewScaleTarget = 1f;
        public float ViewScale { get; private set; } = 1f;
        [Tooltip("How fast the view eases to a new ViewScaleTarget (1/s).")]
        public float viewEase = 1.6f;

        Camera cam;
        Vector2 pos; float look; float shakeAmp, shakeT; float groundY = float.NaN; float velY, fallBlend;
        float ViewH => orthoSize * ViewScale;
        public float HalfW => ViewH / Zoom * cam.aspect;
        public float HalfH => ViewH / Zoom;

        public int TickOrder => Core.TickOrder.Camera;

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.orthographic = true;
            World.Camera = this;
        }

        void OnEnable() => GameLoop.Register(this);
        void OnDisable() => GameLoop.Unregister(this);

        public void Shake(float amount, float seconds) { shakeAmp = Mathf.Max(shakeAmp, amount); shakeT = Mathf.Max(shakeT, seconds); }

        /// <summary>Jump straight to the player (scene start, respawn).</summary>
        public void Snap()
        {
            var p = World.Player;
            if (!p) return;
            ViewScale = ViewScaleTarget;
            pos = Target(p.Feet, p.Facing, 0, false, 0f);
            look = p.Facing * lookAhead;
            velY = 0; fallBlend = 0; groundY = float.NaN;
            Apply(0);
        }

        Vector2 Target(Vector2 feet, int facing, float vy, bool clampOnly, float fallK = -1f)
        {
            float tx = feet.x + look;
            if (FocusOverride.HasValue) tx = FocusOverride.Value.x;
            if (fallK < 0) fallK = vy < -5f ? 1f : 0f;
            float ty = feet.y + heightOffset - fallLook * fallK + LookY;
            var b = World.Bounds;
            float hw = ViewH * cam.aspect, hh = ViewH;
            tx = b.max - b.min > hw * 2 ? Mathf.Clamp(tx, b.min + hw, b.max - hw) : (b.min + b.max) * 0.5f;
            // a view taller than the level: centred on it at ViewScale 1; a larger ViewScale grows the view
            // upward (its bottom stays at the level bottom or the normal view's bottom), so more sky shows
            ty = levelTop - levelBottom > hh * 2 ? Mathf.Clamp(ty, levelBottom + hh, levelTop - hh)
                : Mathf.Min(levelBottom + hh, (levelTop + levelBottom) * 0.5f + (hh - orthoSize));
            return new Vector2(tx, ty);
        }

        public void RealTick(float dtR)
        {
            if (ViewScale != ViewScaleTarget)
            {
                ViewScale += (ViewScaleTarget - ViewScale) * (1 - Mathf.Exp(-dtR * viewEase));
                if (Mathf.Abs(ViewScaleTarget - ViewScale) < 0.002f) ViewScale = ViewScaleTarget;
            }
            var p = World.Player;
            if (p)
            {
                bool moving = GameClock.Dt > 0 || FocusOverride.HasValue;
                if (moving)
                {
                    look += (p.Facing * lookAhead - look) * Mathf.Min(1, dtR * 2.2f);
                    float vy = p.Motor ? p.Motor.Vy : 0f;
                    var feet = p.Feet;
                    float fallK = vy < -5f ? 1f : 0f;
                    if (holdJumpHeight && p.Motor)
                    {
                        if (p.Motor.OnGround || float.IsNaN(groundY)) groundY = feet.y;
                        else
                        {
                            // keep the last ground height through an ordinary jump, and follow only what goes past
                            // the band above it or below it, so the target never jumps when a band edge is crossed
                            float above = feet.y - groundY;
                            if (above > jumpBand) feet.y = groundY + (above - jumpBand);
                            else if (above < -0.5f) feet.y = groundY + (above + 0.5f);
                            else feet.y = groundY;
                            // look down (and follow faster) only on a real drop below the last ground, easing in
                            fallK = vy < -5f ? Mathf.Clamp01((-0.5f - above) / 1.5f) : 0f;
                        }
                    }
                    // the fall look eases in and out instead of switching off on the landing frame
                    fallBlend = Mathf.MoveTowards(fallBlend, fallK, dtR * (fallK > fallBlend ? 3f : 1.4f));
                    var t = Target(feet, p.Facing, vy, false, fallBlend);
                    pos.x += (t.x - pos.x) * (1 - Mathf.Exp(-dtR * followX));
                    // critically damped follow: the camera's vertical speed stays continuous when the target
                    // jumps (landing, a band edge), so a drop ends in a soft settle rather than a jolt
                    float smooth = 1f / Mathf.Lerp(followY, followYFalling, fallBlend);
                    pos.y = Mathf.SmoothDamp(pos.y, t.y, ref velY, smooth * 1.1f, Mathf.Infinity, Mathf.Max(dtR, 1e-5f));
                }
            }
            Apply(dtR);
        }

        void Apply(float dtR)
        {
            shakeT -= dtR;
            float sh = shakeT > 0 ? shakeAmp * Mathf.Min(1, shakeT * 8) : 0;
            if (shakeT <= 0) shakeAmp = 0;
            var o = new Vector2((Random.value - 0.5f) * sh * 2, (Random.value - 0.5f) * sh * 1.4f);
            transform.position = new Vector3(pos.x + o.x, pos.y + o.y, -10);
            cam.orthographicSize = ViewH / Mathf.Max(0.01f, Zoom);
        }
    }
}
