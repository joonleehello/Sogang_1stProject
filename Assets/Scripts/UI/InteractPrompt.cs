using System.Collections.Generic;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// "Press F to ..." for everything the player can use (사당, 조사, 말 걸기, 결투). Each frame the thing in
    /// reach calls <see cref="Offer"/>; the nearest offer wins. The HUD shows one key cap and the verb
    /// floating over it, and whatever pictures it passed get a soft warm halo (a copy of the sprite
    /// behind it with Game/SpriteGlow) that breathes while it is offered and fades when the player walks
    /// away. Lives in the HUD prefab; <see cref="Hud"/> calls <see cref="Tick"/> on real time.
    /// </summary>
    public class InteractPrompt : MonoBehaviour
    {
        struct OfferData
        {
            public Object owner;
            public Vector2 anchor;
            public string verb;
            public SpriteRenderer[] glow;
            public int frame;
        }

        static readonly List<OfferData> offers = new();

        /// <summary>
        /// Show the prompt over <paramref name="anchor"/> (world) this frame. A "[처형] " key tag in the verb is
        /// dropped: the key cap shows the key. <paramref name="glow"/>: pictures that get the halo.
        /// </summary>
        public static void Offer(Object owner, Vector2 anchor, string verb, params SpriteRenderer[] glow)
        {
            if (!owner) return;
            verb = (verb ?? "").Replace("[처형]", "").Trim();
            // the key cap already shows the key: drop an old "F " or "[F] " written into the label
            verb = System.Text.RegularExpressions.Regex.Replace(verb, @"^(\[[A-Za-z]\]|[A-Za-z])\s+", "");
            int f = Time.frameCount;
            for (int i = 0; i < offers.Count; i++)
                if (offers[i].owner == owner) { offers[i] = new OfferData { owner = owner, anchor = anchor, verb = verb, glow = glow, frame = f }; return; }
            offers.Add(new OfferData { owner = owner, anchor = anchor, verb = verb, glow = glow, frame = f });
        }

        /// <summary>
        /// The small prop picture standing at <paramref name="at"/> (the lantern on a shrine spot, the corpse
        /// under a glint), for things whose picture is a separate scene object. Null if none.
        /// </summary>
        public static SpriteRenderer PropAt(Vector2 at, float maxW = 3f, float maxH = 3f, Transform skip = null)
        {
            SpriteRenderer best = null; float bestD = 1.4f;
            foreach (var r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            {
                if (!r.sprite || !r.enabled || r.name.Contains("Halo") || r.name.Contains("Glow") || r.name.Contains("Glint")) continue;
                // characters and effects walk through the spot; only scenery counts
                var layer = r.sortingLayerName;
                if (layer == "Actors" || layer == "FX") continue;
                if (skip && r.transform.IsChildOf(skip)) continue;
                var b = r.bounds;
                if (b.size.x > maxW || b.size.y > maxH || !b.Contains(new Vector3(at.x, at.y, b.center.z))) continue;
                float d = Mathf.Abs(b.center.x - at.x) + Mathf.Abs(b.center.y - at.y) * 0.5f;
                if (d < bestD) { bestD = d; best = r; }
            }
            return best;
        }

        [Tooltip("Moves with the offer: the key cap and the verb.")]
        public RectTransform root;
        public CanvasGroup group;
        public Image keycap;
        [Tooltip("Soft ink behind the key cap and the verb; sized to them.")]
        public Image wash;
        [Tooltip("Gap between the key cap and the verb.")]
        public float gap = 16f;
        public TMP_Text key, verb;
        [Tooltip("Thin brush line under the verb that paints in from the key.")]
        public Image underline;
        [Tooltip("Screen offset above the anchor, canvas units.")]
        public Vector2 offset = new(0, 40);
        public float fadeIn = 7f, fadeOut = 5f;

        [Header("Halo")]
        public Material glowMaterial;
        public Color glowColor = new(1f, 0.82f, 0.5f, 1f);
        [Tooltip("Halo width in world units.")]
        public float glowRadius = 0.09f;
        [Range(0, 1)] public float glowStrength = 0.75f;

        float a, t, line;
        Object shownOwner;
        OfferData shown;
        readonly Dictionary<SpriteRenderer, (SpriteRenderer glow, float a)> halos = new();
        readonly List<SpriteRenderer> haloKeys = new();
        MaterialPropertyBlock mpb;

        static readonly int RadiusId = Shader.PropertyToID("_Radius"), CenterId = Shader.PropertyToID("_Center"),
            RectId = Shader.PropertyToID("_UVRect"), ExpandId = Shader.PropertyToID("_Expand"),
            ClipId = Shader.PropertyToID("_ClipBottom"), ClipFadeId = Shader.PropertyToID("_ClipFade");

        public void Tick(bool blocked, float dt)
        {
            t += dt;
            var p = World.Player;
            int now = Time.frameCount;
            // offers live for the frame they were made and the next (stage scripts and the HUD tick in either order)
            offers.RemoveAll(o => !o.owner || now - o.frame > 1);
            bool has = false; OfferData best = default; float bestD = float.MaxValue;
            if (p && !p.Dead && !blocked)
                foreach (var o in offers)
                {
                    float d = (o.anchor - p.Feet).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = o; has = true; }
                }
            if (has)
            {
                if (best.owner != shownOwner) { a = Mathf.Min(a, 0.2f); line = 0; }
                shown = best; shownOwner = best.owner;
            }

            a = Mathf.MoveTowards(a, has ? 1f : 0f, dt * (has ? fadeIn : fadeOut));
            if (!has && a <= 0) shownOwner = null;
            line = Mathf.MoveTowards(line, has ? 1f : 0f, dt * 3f);

            if (group) { group.alpha = Mathf.SmoothStep(0, 1, a); group.gameObject.SetActive(a > 0.001f); }
            if (a > 0.001f && root && shownOwner)
            {
                var cam = Camera.main;
                var canvas = root.GetComponentInParent<Canvas>();
                if (cam && canvas)
                {
                    Vector2 sp = cam.WorldToScreenPoint(shown.anchor);
                    var parent = (RectTransform)root.parent;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, sp, canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var local);
                    float bob = Mathf.Sin(t * 2.4f) * 3f;
                    root.anchoredPosition = local + offset + new Vector2(0, (1 - a) * -14f + bob);
                }
                if (key) key.text = GameInput.KeyName(Act.Execute);
                if (verb) verb.text = shown.verb;
                // centre the key cap and the verb together over the anchor
                if (keycap && verb)
                {
                    float cw = keycap.rectTransform.sizeDelta.x, vw = verb.preferredWidth, total = cw + gap + vw;
                    var kp = keycap.rectTransform.anchoredPosition; kp.x = -total * 0.5f + cw * 0.5f; keycap.rectTransform.anchoredPosition = kp;
                    var vp = verb.rectTransform.anchoredPosition; vp.x = -total * 0.5f + cw + gap; verb.rectTransform.anchoredPosition = vp;
                    if (underline)
                    {
                        var up = underline.rectTransform.anchoredPosition; up.x = vp.x - 6; underline.rectTransform.anchoredPosition = up;
                        underline.rectTransform.sizeDelta = new Vector2(vw + 16, underline.rectTransform.sizeDelta.y);
                    }
                    if (wash) wash.rectTransform.sizeDelta = new Vector2(total + 200, wash.rectTransform.sizeDelta.y);
                }
                if (underline) underline.fillAmount = Mathf.SmoothStep(0, 1, line);
                if (keycap) keycap.rectTransform.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(t * 4.8f));
            }

            // halos: the current offer's pictures fade in, the rest fade out and are dropped
            var want = has ? shown.glow : null;
            if (want != null) foreach (var r in want) if (r && !halos.ContainsKey(r)) halos[r] = (MakeHalo(r), 0f);
            haloKeys.Clear(); haloKeys.AddRange(halos.Keys);
            foreach (var r in haloKeys)
            {
                var (g, ga) = halos[r];
                bool on = want != null && System.Array.IndexOf(want, r) >= 0 && r && r.enabled;
                ga = Mathf.MoveTowards(ga, on ? 1f : 0f, dt * (on ? 3f : 2f));
                if (!r || !g || (!on && ga <= 0)) { if (g) Destroy(g.gameObject); halos.Remove(r); continue; }
                halos[r] = (g, ga);
                Sync(r, g, ga);
            }
        }

        SpriteRenderer MakeHalo(SpriteRenderer r)
        {
            var go = new GameObject("Interact Halo");
            go.transform.SetParent(r.transform, false);
            var g = go.AddComponent<SpriteRenderer>();
            g.sharedMaterial = glowMaterial;
            g.sortingLayerID = r.sortingLayerID;
            g.sortingOrder = r.sortingOrder - 1;
            return g;
        }

        void Sync(SpriteRenderer r, SpriteRenderer g, float ga)
        {
            var s = r.sprite;
            g.sprite = s; g.flipX = r.flipX; g.flipY = r.flipY;
            g.sortingLayerID = r.sortingLayerID; g.sortingOrder = r.sortingOrder - 1;
            float breathe = 0.78f + 0.22f * Mathf.Sin(t * 3.1f);
            var c = glowColor; c.a = glowStrength * ga * breathe * r.color.a;
            g.color = c;
            if (!s) return;
            mpb ??= new MaterialPropertyBlock();
            g.GetPropertyBlock(mpb);
            var tex = s.texture;
            var tr = s.textureRect;
            mpb.SetVector(RectId, new Vector4(tr.xMin / tex.width, tr.yMin / tex.height, tr.xMax / tex.width, tr.yMax / tex.height));
            mpb.SetVector(CenterId, s.bounds.center);
            // the ground under the picture stays dark: no halo below its bottom edge, fading in over the lowest 15%
            mpb.SetFloat(ClipId, s.bounds.min.y + s.bounds.size.y * 0.04f);
            mpb.SetFloat(ClipFadeId, s.bounds.size.y * 0.15f);
            float scale = Mathf.Max(0.0001f, Mathf.Abs(r.transform.lossyScale.x));
            float texels = glowRadius * s.pixelsPerUnit / scale;
            mpb.SetFloat(RadiusId, texels);
            // grow the quad by the halo width on the sprite's shorter side
            float shortSide = Mathf.Max(1f, Mathf.Min(tr.width, tr.height));
            mpb.SetFloat(ExpandId, 1f + 2.4f * texels / shortSide);
            g.SetPropertyBlock(mpb);
        }

        void OnDisable()
        {
            foreach (var kv in halos) if (kv.Value.glow) Destroy(kv.Value.glow.gameObject);
            halos.Clear();
        }
    }
}
