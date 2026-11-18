using Game.Core;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Stages
{
    /// <summary>
    /// The end of the run (기획: 보스 존 우측 엔딩 연출): past the final boss the way opens onto a river,
    /// where the ferryman waits by his boat. Talk to him and the player boards; the boat drifts away
    /// to the right on the water, the screen fades to black and the run's end screen comes up.
    /// </summary>
    public class FerryEnding : MonoBehaviour
    {
        enum Phase { Wait, Talk, Board, Ride, Done }

        public string talkId = "ferry_talk";
        public string labelKey = "ferry.talk";
        public string labelText = "[처형] 말 걸기";
        public Vector2 reach = new(2.6f, 2.2f);

        [Header("Boat")]
        [Tooltip("The boat (moved as one, with the ferryman on it).")]
        public Transform boat;
        [Tooltip("Where the player's feet stand on the deck, local to the boat.")]
        public Vector2 deck = new(-0.6f, 0.18f);
        [Tooltip("How far the boat goes (world units) and in how many seconds.")]
        public float distance = 22f, duration = 9f;
        [Tooltip("Seconds into the ride when the fade to black starts, and how long it takes.")]
        public float fadeAt = 5.5f, fadeTime = 3f;
        [Tooltip("Ferryman figure (bobs with the boat, poles at the stern).")]
        public SpriteRenderer ferryman;
        [Tooltip("The art team's boatman sheet (boat, boatman and pole in one picture): idle while waiting.")]
        public Sprite[] idleFrames;
        [Tooltip("The same, poling the boat away (played during the ride).")]
        public Sprite[] rowFrames;
        public float fps = 24f;
        [Tooltip("Where the F prompt sits, from the ferryman sprite's origin.")]
        public Vector2 promptOffset = new(0, 1.9f);
        [Tooltip("An additive copy of the boatman frame: only the white figure and pole light up, the black boat adds nothing.")]
        public SpriteRenderer glowCopy;
        [Tooltip("Soft light around the boatman.")]
        public SpriteRenderer halo;
        [Tooltip("Camera zoom from the talk to the end of the ride (below 1 pulls back to show the river).")]
        public float endZoom = 0.6f;
        [Tooltip("Fireflies that wake around the boat when the ride starts (off until then).")]
        public ParticleSystem[] endFireflies;
        [Tooltip("Distant pictures (the sacred tree) that should barely move while the boat carries the camera along.")]
        public BackdropProp[] holdBackdrops;
        [Tooltip("Their share of the camera's motion during the ride (1 = fixed on screen).")]
        public float holdFollow = 0.88f;
        [Tooltip("Lantern glows that flicker.")]
        public SpriteRenderer[] glows;

        Phase phase;
        float t, labelA;
        Vector3 boatStart;
        TextMeshPro label;
        Image black;

        void Start()
        {
            if (boat) boatStart = boat.position;
            label = MakeLabel();
        }

        TextMeshPro MakeLabel()
        {
            var go = new GameObject("Label", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var tx = go.AddComponent<TextMeshPro>();
            tx.font = UiFonts.Serif;
            tx.fontSize = 2.4f;
            tx.alignment = TextAlignmentOptions.Center;
            tx.color = new Color(0.92f, 0.97f, 1f, 0f);
            // no outline: game text carries a soft drop shadow from its material instead
            tx.textWrappingMode = TextWrappingModes.NoWrap;
            tx.rectTransform.sizeDelta = new Vector2(3f, 0.5f);
            tx.rectTransform.localPosition = new Vector3(0, 2.3f, 0);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sortingLayerName = "Foreground"; mr.sortingOrder = 60;
            return tx;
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
            float now = Time.time;
            // the boat and the ferryman bob on the water the whole time
            float bob = Mathf.Sin(now * 1.3f) * 0.035f;
            if (boat && phase != Phase.Ride && phase != Phase.Done) boat.position = boatStart + new Vector3(0, bob, 0);
            if (glows != null) for (int i = 0; i < glows.Length; i++) { var g = glows[i]; if (!g) continue; var c = g.color; c.a = 0.55f + 0.2f * Mathf.PerlinNoise(now * 3f, i * 7.3f); g.color = c; }

            bool near = phase == Phase.Wait && InReach();
            labelA = Mathf.MoveTowards(labelA, near && !DialogueBox.Active ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            if (label)
            {
                label.text = GameText.Get(labelKey, labelText);
                var c = label.color; c.a = labelA; label.color = c;
                label.enabled = false; // the HUD's InteractPrompt shows the key and the verb now
            }
            if (near && !DialogueBox.Active && ferryman)
                InteractPrompt.Offer(this, (Vector2)ferryman.transform.position + promptOffset, GameText.Get(labelKey, labelText), ferryman);
            Animate(now);
            if (phase != Phase.Done) LeanIn(Time.unscaledDeltaTime);

            switch (phase)
            {
                case Phase.Wait:
                    if (!near || DialogueBox.Active || GameClock.Paused) return;
                    if (CampaignDirector.Instance && CampaignDirector.Instance.Fighting) return;
                    if (!CampaignDirector.TakeInteract()) return;
                    phase = Phase.Talk;
                    if (!DialogueBox.Play(talkId, Board)) Board();
                    break;
                case Phase.Ride:
                    Ride(Time.deltaTime, bob);
                    break;
            }
        }

        float rowT = -1, halo0 = -1;

        // once the boat is moving the camera keeps following the hero on the boat and slowly pulls back over
        // the whole ride, until the black closes over it
        void LeanIn(float dt)
        {
            var cam = World.Camera;
            if (!cam || !boat || phase != Phase.Ride) return;
            float k = Mathf.Clamp01(t / (fadeAt + fadeTime));
            float e = k * k * (3 - 2 * k);
            cam.Zoom = Mathf.Lerp(1f, endZoom, e);
        }

        // waits with the idle loop; once the hero is aboard, poles the boat away
        void Animate(float now)
        {
            if (!ferryman) return;
            if (halo0 < 0 && halo) halo0 = halo.transform.localScale.x;
            bool rowing = phase == Phase.Ride || phase == Phase.Done;
            var frames = rowing && rowFrames != null && rowFrames.Length > 0 ? rowFrames : idleFrames;
            if (frames == null || frames.Length == 0) return;
            if (rowing && rowT < 0) rowT = now;
            float t0 = rowing ? now - rowT : now;
            var s = frames[(int)(t0 * fps) % frames.Length];
            if (s) ferryman.sprite = s;
            // a slow breathing light, never quite steady, so he reads as not of this world
            float breathe = 0.5f + 0.5f * Mathf.Sin(now * 1.7f) * 0.7f + 0.15f * Mathf.PerlinNoise(now * 0.9f, 3.1f);
            if (glowCopy) { glowCopy.sprite = ferryman.sprite; var c = glowCopy.color; c.a = 0.35f + 0.3f * breathe; glowCopy.color = c; }
            if (halo) { var c = halo.color; c.a = 0.22f + 0.18f * breathe; halo.color = c; halo.transform.localScale = Vector3.one * (halo0 * (0.95f + 0.08f * breathe)); }
        }

        void Board()
        {
            var p = World.Player;
            if (!p) return;
            phase = Phase.Ride; t = 0;
            p.Held = true;
            p.Motor.useGravity = false;
            p.Facing = 1;
            // the sacred tree across the river should read as standing far away, not sliding past
            if (holdBackdrops != null) foreach (var b in holdBackdrops) if (b) b.SetFollow(holdFollow);
            // the river fills with fireflies as the boat sets off; prewarmed so they are already there
            if (endFireflies != null)
                foreach (var ps in endFireflies)
                {
                    if (!ps) continue;
                    ps.gameObject.SetActive(true);
                    ps.Simulate(4f, true, true);
                    ps.Play(true);
                }
            // the bounds stay: the camera stops at the map's end and the boat drifts on out of the frame
            Sfx.Reward();
            World.Telemetry("ending", "{\"ferry\":true}");
        }

        void Ride(float dt, float bob)
        {
            var p = World.Player;
            t += dt;
            // ease in, then a steady drift
            float k = Mathf.Clamp01(t / duration);
            float x = distance * (k < 0.25f ? 2f * k * k : k - 0.125f) / 0.875f;
            if (boat) boat.position = boatStart + new Vector3(x, bob, 0);
            if (p && boat) p.Motor.Teleport((Vector2)boat.position + deck);
            if (t >= fadeAt)
            {
                if (!black) black = MakeBlack();
                var c = black.color; c.a = Mathf.Clamp01((t - fadeAt) / fadeTime); black.color = c;
            }
            if (t >= fadeAt + fadeTime + 0.4f)
            {
                phase = Phase.Done;
                if (CampaignDirector.Instance) CampaignDirector.Instance.Ending();
            }
        }

        // a full-screen black under the other UI canvases (the end screen draws over it)
        static Image MakeBlack()
        {
            var go = new GameObject("Ferry Fade", typeof(Canvas), typeof(CanvasScaler));
            var cv = go.GetComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = -50;
            var img = new GameObject("Black", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(go.transform, false);
            var rt = img.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            img.color = new Color(0, 0, 0, 0);
            img.raycastTarget = false;
            return img;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.5f, 0.9f, 1f, 0.7f);
            Gizmos.DrawWireCube(transform.position, reach);
            if (boat) { Gizmos.DrawLine(boat.position, boat.position + Vector3.right * distance); }
        }
    }
}
