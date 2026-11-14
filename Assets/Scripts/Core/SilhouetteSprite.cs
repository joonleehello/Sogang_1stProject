using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Draws a character as a flat silhouette: a rim-light copy behind, the body, an untinted
    /// slash-effect layer on top and four offset copies for the telegraph outline glow.
    /// Gameplay code picks the exact animation frame each tick (<see cref="Set"/>), then calls
    /// <see cref="Draw"/>. Put this on a child of the character; its local position is the feet.
    /// </summary>
    public class SilhouetteSprite : MonoBehaviour
    {
        public CharacterSheet sheet;
        [Tooltip("In-game height in units (e.g. player 1.32, swordsman 1.4).")]
        public float height = 1.32f;
        public string sortingLayer = "Actors";
        public int sortingOrder = 10;

        SpriteRenderer body, rim, fx;
        readonly SpriteRenderer[] glow = new SpriteRenderer[4];
        static readonly Vector2[] glowOffs = { new(0.035f, 0), new(-0.035f, 0), new(0, 0.035f), new(0, -0.035f) };
        static Material fillMat;
        Material plainMat; // the renderer's default sprite material, for untinted slash pictures

        readonly List<(SpriteRenderer s, float life)> ghosts = new();

        public string Anim { get; private set; } = "idle";
        public int Frame { get; private set; }
        public int Facing { get; private set; } = 1;
        public float Height => height;

        void Awake() => Build();

        void Build()
        {
            if (body) return;
            if (!fillMat) fillMat = Resources.Load<Material>("SilhouetteFill");
            SpriteRenderer Make(string n, int order, bool fill)
            {
                var go = new GameObject(n);
                go.transform.SetParent(transform, false);
                var r = go.AddComponent<SpriteRenderer>();
                r.sortingLayerName = sortingLayer;
                r.sortingOrder = sortingOrder * 10 + order;
                if (fill && fillMat) r.sharedMaterial = fillMat;
                return r;
            }
            for (int i = 0; i < 4; i++) glow[i] = Make("Glow" + i, -2, true);
            rim = Make("Rim", -1, true);
            body = Make("Body", 0, true);
            fx = Make("Fx", 1, false);
            plainMat = fx.sharedMaterial;
            transform.localScale = Vector3.one * height;
        }

        public void Init(CharacterSheet s, float h)
        {
            sheet = s; height = h;
            Build();
            transform.localScale = Vector3.one * height;
        }

        public int Frames(string anim) => sheet ? sheet.Frames(anim) : 1;

        public void Set(string anim, float frame)
        {
            Anim = anim;
            Frame = Mathf.Clamp(Mathf.FloorToInt(frame), 0, Frames(anim) - 1);
        }

        /// <param name="facing">1 right, -1 left.</param>
        /// <param name="color">Body fill colour (silhouette black, or flash white/pink).</param>
        /// <param name="rimColor">Rim-light colour of the current theme.</param>
        /// <param name="rimSide">Which side the rim light sits on (+1 right, -1 left).</param>
        /// <param name="fxTint">Null hides the slash layer; white draws it untinted.</param>
        /// <param name="glowColor">Null hides the outline glow.</param>
        public void Draw(int facing, Color color, Color rimColor, int rimSide, float alpha, Color? fxTint, Color? glowColor = null, float glowAlpha = 1f)
        {
            Build();
            Facing = facing;
            var a = sheet ? sheet.Get(Anim) : null;
            Sprite spr = a != null && a.body.Length > 0 ? a.body[Mathf.Min(Frame, a.body.Length - 1)] : null;
            bool flip = (facing < 0) != (sheet && sheet.facesLeft);
            float inv = 1f / Mathf.Max(0.0001f, height); // children are scaled by height; offsets are in world units

            // the rim shows only on the plain silhouette, not while a hit flash fades back to black
            var s0 = Palette.Silhouette;
            bool silhouette = Mathf.Abs(color.r - s0.r) < 0.002f && Mathf.Abs(color.g - s0.g) < 0.002f && Mathf.Abs(color.b - s0.b) < 0.002f;
            // painted sheets show their own colours (black ink with red accents); a flash or the
            // execution's white silhouette still fills the shape with that colour
            bool painted = sheet && sheet.painted && silhouette;
            var bm = painted || !fillMat ? plainMat : fillMat;
            if (body.sharedMaterial != bm) body.sharedMaterial = bm;
            body.enabled = true; body.sprite = spr; body.flipX = flip;
            body.color = painted ? new Color(1f, 1f, 1f, alpha) : new Color(color.r, color.g, color.b, alpha);
            rim.enabled = silhouette || alpha < 1f;
            rim.sprite = spr; rim.flipX = flip; rim.color = new Color(rimColor.r, rimColor.g, rimColor.b, alpha * 0.8f);
            rim.transform.localPosition = new Vector3(-rimSide * 0.022f, 0.02f, 0) * inv;

            Sprite fxs = a != null && a.fx.Length > 0 && fxTint.HasValue ? a.fx[Mathf.Min(Frame, a.fx.Length - 1)] : null;
            fx.enabled = fxs;
            if (fxs)
            {
                fx.sprite = fxs; fx.flipX = flip;
                // white draws the picture as painted; any other tint fills it with that colour (Phaser setTintFill)
                var t = fxTint.Value;
                bool plain = t.r >= 0.999f && t.g >= 0.999f && t.b >= 0.999f;
                var m = plain || !fillMat ? plainMat : fillMat;
                if (fx.sharedMaterial != m) fx.sharedMaterial = m;
                fx.color = new Color(t.r, t.g, t.b, alpha);
            }

            for (int i = 0; i < 4; i++)
            {
                var g = glow[i];
                g.enabled = glowColor.HasValue;
                if (!glowColor.HasValue) continue;
                var c = glowColor.Value;
                g.sprite = spr; g.flipX = flip; g.color = new Color(c.r, c.g, c.b, glowAlpha * alpha);
                g.transform.localPosition = (Vector3)glowOffs[i] * inv;
            }
        }

        public void Hide()
        {
            Build();
            body.enabled = rim.enabled = fx.enabled = false;
            foreach (var g in glow) g.enabled = false;
        }

        /// <summary>After-image left behind by a dash or plunge; fades over <paramref name="life"/> seconds.</summary>
        public void Ghost(Color color, float life = 0.25f, float alpha = 0.5f)
        {
            if (!body || !body.sprite) return;
            var go = new GameObject("Ghost");
            go.transform.SetPositionAndRotation(transform.position, transform.rotation);
            go.transform.localScale = transform.lossyScale;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = body.sprite; r.flipX = body.flipX; r.sharedMaterial = fillMat ? fillMat : body.sharedMaterial; // a flat colour copy, even of painted art
            r.sortingLayerName = sortingLayer; r.sortingOrder = body.sortingOrder - 3;
            r.color = new Color(color.r, color.g, color.b, alpha);
            ghosts.Add((r, life));
        }

        /// <summary>A frozen silhouette copy of the current frame (used for the execution split).</summary>
        public SpriteRenderer Snapshot(Color color)
        {
            var go = new GameObject("Snapshot");
            go.transform.SetPositionAndRotation(transform.position, transform.rotation);
            go.transform.localScale = transform.lossyScale;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = body.sprite; r.flipX = body.flipX; r.sharedMaterial = fillMat ? fillMat : body.sharedMaterial;
            r.sortingLayerName = sortingLayer; r.sortingOrder = body.sortingOrder; r.color = color;
            return r;
        }

        /// <summary>
        /// A frozen copy of the current frame's effect art (the sheet's fx), filled with <paramref name="color"/>;
        /// null when this frame has none. Used by the final boss's echoes.
        /// </summary>
        public SpriteRenderer SnapshotFx(Color color)
        {
            Build();
            var a = sheet ? sheet.Get(Anim) : null;
            var spr = a != null && a.fx.Length > 0 ? a.fx[Mathf.Min(Frame, a.fx.Length - 1)] : null;
            if (!spr) return null;
            var go = new GameObject("SnapshotFx");
            go.transform.SetPositionAndRotation(transform.position, transform.rotation);
            go.transform.localScale = transform.lossyScale;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = spr; r.flipX = (Facing < 0) != sheet.facesLeft;
            r.sharedMaterial = fillMat ? fillMat : plainMat;
            r.sortingLayerName = sortingLayer; r.sortingOrder = fx.sortingOrder; r.color = color;
            return r;
        }

        /// <summary>Raise this character above the others (the execution cinematic draws its pair on top).</summary>
        public void SetSortingBoost(int boost)
        {
            Build();
            int baseOrder = (sortingOrder + boost) * 10;
            body.sortingOrder = baseOrder; rim.sortingOrder = baseOrder - 1; fx.sortingOrder = baseOrder + 1;
            foreach (var g in glow) g.sortingOrder = baseOrder - 2;
        }

        void LateUpdate()
        {
            float dt = GameClock.RealDt;
            for (int i = ghosts.Count - 1; i >= 0; i--)
            {
                var (s, life) = ghosts[i];
                life -= dt;
                if (!s) { ghosts.RemoveAt(i); continue; }
                if (life <= 0) { Destroy(s.gameObject); ghosts.RemoveAt(i); continue; }
                var c = s.color; c.a = Mathf.Max(0, life) * 2f; s.color = c;
                ghosts[i] = (s, life);
            }
        }

        void OnDestroy()
        {
            foreach (var (s, _) in ghosts) if (s) Destroy(s.gameObject);
        }

        /// <summary>Looping frame index: <c>floor(t * fps) % n</c>.</summary>
        public static float LoopF(int n, float fps, float t) => Mathf.Floor(t * fps * CombatTuning.I.animSpeed) % Mathf.Max(1, n);

        /// <summary>Frame spread evenly from <paramref name="from"/> to <paramref name="to"/> over <paramref name="dur"/>.</summary>
        public static float SpanF(float from, float to, float t, float dur) => from + (to - from + 1) * Mathf.Min(0.999f, Mathf.Max(0, t / Mathf.Max(dur, 1e-4f)));
    }
}
