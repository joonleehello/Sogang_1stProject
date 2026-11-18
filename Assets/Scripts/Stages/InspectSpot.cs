using System;
using Game.Combat;
using Game.Core;
using Game.UI;
using TMPro;
using UnityEngine;

namespace Game.Stages
{
    /// <summary>
    /// Something the player can look at closely (조사): a glint over it, a "[처형] 조사" label when the
    /// feet are in reach, and on the interact key an optional conversation and then the reward
    /// (the dash, the ultimate, or nothing). Used for the corpse under the giant tree and the wraith's
    /// remains. <see cref="hidden"/> spots stay invisible until something reveals them.
    /// </summary>
    public class InspectSpot : MonoBehaviour
    {
        public enum Reward { None, Dash, Ultimate }

        public string id = "inspect";
        public Reward reward = Reward.None;
        [Tooltip("Played before the reward is given (dialogue.csv id). Empty = none.")]
        public string dialogueId;
        [Tooltip("Label shown in reach (game_text key, fallback text).")]
        public string labelKey = "inspect.label";
        public string labelText = "[처형] 조사";
        [Tooltip("Reach around this point, feet height in the middle.")]
        public Vector2 reach = new(1.6f, 1.4f);
        [Tooltip("Glint drawn here (world offset from this object).")]
        public Vector2 glintOffset = new(0f, 0.25f);
        public Color glintColor = new(1f, 0.93f, 0.7f, 1f);
        public float glintSize = 0.32f;
        public bool hidden;
        [Tooltip("Pictures that get the warm halo while the prompt is up (the corpse, the remains).")]
        public SpriteRenderer[] highlight = new SpriteRenderer[0];
        [Tooltip("Where the prompt floats, relative to this object.")]
        public Vector2 promptOffset = new(0f, 1.3f);
        [Tooltip("Additive material for the glint (GameMap_Glow). Plain sprite material if empty.")]
        public Material glowMaterial;

        [NonSerialized] public bool used;
        bool searched;
        /// <summary>Called once the reward is given.</summary>
        public event Action OnUsed;

        SpriteRenderer glint, halo;
        TextMeshPro label;
        float labelA;
        static Sprite starSprite, haloSprite;

        void Start()
        {
            glint = MakeSprite("Glint", Star(), 52);
            halo = MakeSprite("Glint Halo", Halo(), 51);
            label = MakeLabel();
        }

        SpriteRenderer MakeSprite(string n, Sprite s, int order)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = glintOffset;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = s;
            r.sortingLayerName = "FX"; r.sortingOrder = order;
            if (glowMaterial) r.sharedMaterial = glowMaterial;
            return r;
        }

        TextMeshPro MakeLabel()
        {
            var go = new GameObject("Label", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var t = go.AddComponent<TextMeshPro>();
            t.font = UiFonts.Serif;
            t.fontSize = 2.4f;
            t.alignment = TextAlignmentOptions.Center;
            t.color = new Color(0.97f, 0.94f, 0.86f, 0f);
            // no outline: game text carries a soft drop shadow from its material instead
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(3f, 0.5f);
            t.rectTransform.localPosition = new Vector3(glintOffset.x, glintOffset.y + 0.75f, 0);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sortingLayerName = "Foreground"; mr.sortingOrder = 60;
            return t;
        }

        bool InReach()
        {
            var p = World.Player;
            if (!p || p.Dead) return false;
            var d = p.Feet - (Vector2)transform.position;
            return Mathf.Abs(d.x) <= reach.x * 0.5f && Mathf.Abs(d.y) <= reach.y * 0.5f;
        }

        void Update()
        {
            float t = Time.time;
            bool show = !hidden && !used;
            bool near = show && InReach();
            // glint: a slow twinkle, brighter while the player is close
            if (glint)
            {
                float tw = 0.55f + 0.45f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 2.1f)), 3f);
                float s = glintSize * (0.75f + 0.35f * tw) * (near ? 1.15f : 1f);
                glint.enabled = show; halo.enabled = show;
                glint.transform.localScale = new Vector3(s, s, 1);
                glint.transform.localRotation = Quaternion.Euler(0, 0, t * 12f);
                glint.color = new Color(glintColor.r, glintColor.g, glintColor.b, tw);
                float hs = glintSize * 3.2f;
                halo.transform.localScale = new Vector3(hs, hs, 1);
                halo.color = new Color(glintColor.r, glintColor.g, glintColor.b, 0.22f + 0.12f * tw + (near ? 0.12f : 0));
            }
            labelA = Mathf.MoveTowards(labelA, near && !DialogueBox.Active ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            if (label)
            {
                label.text = GameText.Get(labelKey, labelText);
                var c = label.color; c.a = labelA; label.color = c;
                label.enabled = false; // the HUD's InteractPrompt shows the key and the verb now
            }
            if (near && !DialogueBox.Active)
            {
                // the picture to light is usually a separate prop under the glint: find it once
                if ((highlight == null || highlight.Length == 0) && !searched)
                {
                    searched = true;
                    var r = InteractPrompt.PropAt((Vector2)transform.position + new Vector2(0, 0.25f), 4f, 3.5f, transform);
                    if (r) highlight = new[] { r };
                }
                InteractPrompt.Offer(this, (Vector2)transform.position + promptOffset, GameText.Get(labelKey, labelText), highlight);
            }
            if (!near || DialogueBox.Active || GameClock.Paused) return;
            if (!CampaignDirector.TakeInteract()) return;
            used = true;
            if (!string.IsNullOrEmpty(dialogueId) && DialogueBox.Play(dialogueId, Give)) return;
            Give();
        }

        void Give()
        {
            switch (reward)
            {
                case Reward.Dash: RunState.UnlockDash(); break;
                case Reward.Ultimate: RunState.UnlockUltimate(); break;
            }
            Sfx.Reward();
            var at = (Vector2)transform.position + glintOffset;
            if (World.Fx) World.Fx.Burst(at, 26, glintColor, 2.4f, PartKind.Spark, new PartOpts(size: 0.05f, grav: -0.2f, max: 0.9f));
            World.Telemetry("inspect", $"{{\"id\":\"{id}\",\"reward\":\"{reward}\"}}");
            OnUsed?.Invoke();
        }

        // ---- procedural glint pictures (a four-point star and a soft halo), made once
        static Sprite Star()
        {
            if (starSprite) return starSprite;
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2 - 1, v = (y + 0.5f) / N * 2 - 1;
                    float ax = Mathf.Abs(u), ay = Mathf.Abs(v);
                    // two thin rays (horizontal, vertical) and a smaller diagonal pair, plus a bright core
                    float ray = Mathf.Max(Mathf.Exp(-ay * 40f) * (1 - ax), Mathf.Exp(-ax * 40f) * (1 - ay));
                    float d1 = Mathf.Abs(u - v) * 0.7071f, d2 = Mathf.Abs(u + v) * 0.7071f, r = Mathf.Sqrt(u * u + v * v);
                    float diag = Mathf.Max(Mathf.Exp(-d1 * 55f), Mathf.Exp(-d2 * 55f)) * Mathf.Clamp01(1 - r * 1.8f) * 0.6f;
                    float core = Mathf.Exp(-r * r * 60f);
                    float a = Mathf.Clamp01(ray + diag + core);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            return starSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        }

        static Sprite Halo()
        {
            if (haloSprite) return haloSprite;
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2 - 1, v = (y + 0.5f) / N * 2 - 1, r = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Clamp01(1 - r); a = a * a * a;
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            return haloSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.9f, 0.4f, 0.7f);
            Gizmos.DrawWireCube(transform.position, reach);
        }
    }
}
