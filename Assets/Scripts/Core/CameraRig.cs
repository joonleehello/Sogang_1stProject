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

        [Tooltip("Level vertical extent (units). Camera never shows above top or below bottom.")]
        public float levelTop = 0f, levelBottom = -7.2f;

        /// <summary>Set by the execution cinematic: frame the midpoint and zoom in.</summary>
        public Vector2? FocusOverride;
        public float Zoom = 1f;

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
        Vector2 pos; float look; float shakeAmp, shakeT;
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
            pos = Target(p.Feet, p.Facing, 0, false);
            look = p.Facing * lookAhead;
            Apply(0);
        }

        Vector2 Target(Vector2 feet, int facing, float vy, bool clampOnly)
        {
            float tx = feet.x + look;
            if (FocusOverride.HasValue) tx = FocusOverride.Value.x;
            float ty = feet.y + heightOffset - (vy < -5f ? fallLook : 0f);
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
                    var t = Target(p.Feet, p.Facing, vy, false);
                    pos.x += (t.x - pos.x) * (1 - Mathf.Exp(-dtR * followX));
                    pos.y += (t.y - pos.y) * (1 - Mathf.Exp(-dtR * (vy < -5f ? followYFalling : followY)));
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
