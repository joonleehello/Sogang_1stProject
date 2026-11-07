using UnityEngine;
using Game.Core;

namespace Game.Stages.Remix
{
    /// <summary>
    /// G2 (stage 3 bell tower): a wall of spirit mist that starts rising between
    /// <see cref="xMin"/> and <see cref="xMax"/> when the player enters this box, and chases the
    /// player up the tower. Touching it costs <see cref="damage"/> hp and puts the player back at
    /// <see cref="resetPoint"/> (the mist starts over). Reaching <see cref="doneY"/> ends the chase.
    /// A player death anywhere resets it. Drawn with a ShapeBatch child (no shared code changed).
    /// </summary>
    public class RisingMist : StageBox, IGameTick, IRealTick
    {
        [Header("Column (world units)")]
        public float xMin, xMax;
        [Tooltip("Mist top when the chase starts (below the tower floor).")]
        public float startY;
        [Tooltip("The mist never rises above this.")]
        public float stopY;
        [Tooltip("Player feet at or above this end the chase.")]
        public float doneY;

        [Header("Chase")]
        [Tooltip("Rise speed (u/s). A steady climb up 3-tile planks is about 1.2 u/s, a hurried one 1.6 u/s.")]
        public float speed = 0.6f;
        [Tooltip("Seconds between entering and the first rise.")]
        public float delay = 2f;
        public int damage = 20;
        public Transform resetPoint;
        public Color color = new(0.5f, 0.95f, 0.88f, 1f);
        public ShapeBatch batch;

        enum S { Idle, Delay, Rise, Done }
        S s = S.Idle;
        float y, t;

        int IGameTick.TickOrder => Core.TickOrder.Stage + 3;
        int IRealTick.TickOrder => Core.TickOrder.Camera + 12;

        protected override Color GizmoColor => new(0.5f, 0.95f, 0.88f, 0.8f);

        void Awake() { y = startY; }

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            GameLoop.Register((IGameTick)this);
            GameLoop.Register((IRealTick)this);
        }

        void OnDisable()
        {
            if (!Application.isPlaying) return;
            GameLoop.Unregister((IGameTick)this);
            GameLoop.Unregister((IRealTick)this);
        }

        public void GameTick(float dt)
        {
            var p = World.Player;
            if (!p) return;
            if (p.Dead) { s = S.Idle; y = startY; return; }
            var f = p.Feet;
            switch (s)
            {
                case S.Idle:
                    y = Mathf.MoveTowards(y, startY, speed * 2f * dt);
                    if (WorldBox.Contains(f + new Vector2(0, 0.4f))) { s = S.Delay; t = 0; y = startY; Sfx.Knot(); World.Shake(0.05f, 0.5f); }
                    break;
                case S.Delay:
                    t += dt;
                    if (t >= delay) s = S.Rise;
                    break;
                case S.Rise:
                    y = Mathf.Min(stopY, y + speed * dt);
                    if (f.y >= doneY) { s = S.Done; Sfx.Reward(); break; }
                    if (f.x > xMin && f.x < xMax && f.y + 0.35f < y && World.Now >= p.IframesUntil) Engulf(p);
                    break;
                case S.Done:
                    y = Mathf.MoveTowards(y, startY, speed * 2f * dt);
                    break;
            }
        }

        void Engulf(Game.Player.PlayerController p)
        {
            p.Hp -= damage; p.Stats.hitsTaken++; p.Flash = 0.5f;
            Sfx.Hurt(); World.Shake(0.08f, 0.25f);
            if (p.Hp <= 0) { p.Hp = 0; p.Dead = true; p.Set("dead"); return; }
            if (resetPoint) { p.Motor.Teleport(resetPoint.position, true); p.SafePos = resetPoint.position; }
            p.IframesUntil = World.Now + 1f;
            s = S.Delay; t = 0; y = startY;
        }

        public void RealTick(float dtR) => Draw(GameClock.Real);

        /// <summary>Mist body, a glowing wavy crest and a faint haze above it.</summary>
        public void Draw(float now)
        {
            if (!batch) return;
            batch.Clear();
            if (y > startY + 0.02f)
            {
                float w = xMax - xMin, bottom = startY - 4f;
                var body = new Color(color.r * 0.18f, color.g * 0.22f, color.b * 0.22f, 0.93f);
                batch.Rect(xMin, bottom, w, y - bottom - 0.3f, body);
                for (int i = 0; i < 6; i++)
                {
                    float k = i / 6f;
                    batch.Rect(xMin, y - 0.3f + k * 0.3f, w, 0.05f, Color.Lerp(body, new Color(color.r, color.g, color.b, 0.5f), k));
                }
                int n = Mathf.Max(4, Mathf.CeilToInt(w / 0.5f));
                for (int i = 0; i <= n; i++)
                {
                    float x = xMin + w * i / n;
                    float h = Mathf.Sin(now * 2.2f + i * 1.3f) * 0.12f;
                    batch.Circle(new Vector2(x, y + h - 0.1f), 0.32f, new Color(color.r * 0.3f, color.g * 0.4f, color.b * 0.4f, 0.75f), 12);
                    batch.Circle(new Vector2(x, y + h + 0.02f), 0.09f, new Color(color.r, color.g, color.b, 0.55f), 8);
                }
                for (int i = 0; i < 5; i++)
                    batch.Rect(xMin, y + i * 0.35f, w, 0.35f, new Color(color.r, color.g, color.b, 0.07f * (1 - i / 5f)));
            }
            batch.Flush();
        }
    }
}
