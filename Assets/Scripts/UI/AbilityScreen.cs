using System.Collections.Generic;
using Game.Combat;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// "능력 획득" card (Hollow Knight's item pickup screen) for the dash and the ultimate. <see cref="Play"/>
    /// queues one; it plays on real time with game time paused:
    /// 1. a white flash and a burst of light and ink at the player, a short shake;
    /// 2. the world turns to grey ink (<see cref="Game.Rendering.PauseGrey"/>) under a dim, ink bleeds in from the edges;
    /// 3. the caption, the emblem soaking in like ink (Game/UIInkReveal), the name, the divider painting out
    ///    from its red seal, the key line and the description, one after the other;
    /// 4. after a short hold any of confirm / attack / interact closes it and everything fades back.
    /// Texts come from game_text.csv (ability.&lt;id&gt;.name / .key / .desc) with the defaults below.
    /// </summary>
    public class AbilityScreen : MonoBehaviour
    {
        public enum Ability { Dash, Ultimate }

        [System.Serializable]
        public class Entry
        {
            public Ability ability;
            public Sprite emblem;
            public string id;
            public string name;
            [Tooltip("Key line. [회피] and the like become the chosen key.")]
            public string keyLine;
            [TextArea] public string desc;
        }

        static readonly Queue<Ability> queue = new();
        /// <summary>True while a card is up (the HUD and the stage keep their hands off the keys).</summary>
        public static bool Active { get; private set; }

        /// <summary>Queue the card for <paramref name="a"/> (shown as soon as nothing else is).</summary>
        public static void Play(Ability a) => queue.Enqueue(a);

        [Header("Parts")]
        public GameObject panel;
        public Image flash;
        public Image dim;
        [Tooltip("Ink from the screen edges (Game/UIInkReveal).")]
        public Image inkEdge;
        public Image glow;
        [Tooltip("The emblem (Game/UIInkReveal material, instanced).")]
        public Image emblem;
        public TMP_Text caption, title, keyLine, desc, footer;
        [Tooltip("Image Type Filled, Horizontal, origin centre-ish: painted out from the seal.")]
        public Image divider;
        public RectTransform shakeRoot;

        [Header("Entries")]
        public List<Entry> entries = new()
        {
            new Entry { ability = Ability.Dash, id = "dash", name = "질주", keyLine = "[회피] 키를 누르면 질주합니다", desc = "짧은 거리를 순식간에 내달립니다. 공중에서도 한 번 쓸 수 있습니다.\n내달리는 순간에는 공격을 받지 않습니다." },
            new Entry { ability = Ability.Ultimate, id = "ultimate", name = "먹의 손", keyLine = "[궁극기] 키를 누르면 칼을 땅에 꽂습니다", desc = "먹 속에서 거대한 손이 내려와 주변의 적을 쓸어버립니다.\n한 번 쓰면 한동안 다시 쓸 수 없습니다." },
        };

        [Header("Timing (seconds)")]
        public float burstTime = 0.55f, greyTime = 0.7f, revealGap = 0.22f, minHold = 1.4f, outTime = 0.55f;
        [Range(0, 1)] public float dimAlpha = 0.55f;

        float t, outT = -1;
        Entry cur;
        Material emblemMat, edgeMat;
        static readonly int ProgressId = Shader.PropertyToID("_Progress");

        void Awake()
        {
            if (panel) panel.SetActive(false);
            if (emblem && emblem.material) { emblemMat = new Material(emblem.material); emblem.material = emblemMat; }
            if (inkEdge && inkEdge.material) { edgeMat = new Material(inkEdge.material); inkEdge.material = edgeMat; }
        }

        void OnEnable() => RunState.Unlocked += OnUnlocked;
        void OnDisable() => RunState.Unlocked -= OnUnlocked;
        void OnDestroy() { Active = false; queue.Clear(); }

        static void OnUnlocked(string id)
        {
            if (id == "dash") Play(Ability.Dash);
            else if (id == "ultimate") Play(Ability.Ultimate);
        }

        /// <summary>Called by the HUD every frame on real time. Returns true while the card owns the screen.</summary>
        public bool Tick(float dt)
        {
            if (cur == null)
            {
                if (queue.Count == 0 || (DialogueBox.Active)) return false;
                Begin(queue.Dequeue());
            }
            t += dt;
            float revealStart = burstTime + greyTime * 0.6f;

            // 1. burst
            if (flash)
            {
                float f = t < 0.06f ? t / 0.06f : Mathf.Max(0, 1 - (t - 0.06f) / 0.5f);
                var c = flash.color; c.a = f * 0.85f * (outT < 0 ? 1 : 0); flash.color = c;
            }
            if (shakeRoot)
            {
                float s = Mathf.Max(0, 1 - t / 0.45f);
                shakeRoot.anchoredPosition = new Vector2(Mathf.Sin(t * 83) * 14 * s, Mathf.Cos(t * 71) * 10 * s);
            }

            // 2. grey and ink, and back out at the end
            float inK = Mathf.Clamp01((t - burstTime * 0.5f) / greyTime);
            float k = outT < 0 ? inK : inK * (1 - Mathf.Clamp01((t - outT) / outTime));
            Game.Rendering.PauseGrey.Progress = Mathf.SmoothStep(0, 1, k);
            if (dim) { var c = dim.color; c.a = dimAlpha * k; dim.color = c; }
            if (edgeMat) edgeMat.SetFloat(ProgressId, k * 0.9f);
            if (inkEdge) inkEdge.enabled = k > 0.001f;

            // 3. the card, part by part
            float fade = outT < 0 ? 1 : 1 - Mathf.Clamp01((t - outT) / (outTime * 0.7f));
            Reveal(caption, revealStart, fade, 18);
            float e = Mathf.Clamp01((t - revealStart - revealGap * 0.5f) / 1.1f);
            if (emblemMat) emblemMat.SetFloat(ProgressId, Mathf.SmoothStep(0, 1, e) * fade);
            if (emblem) emblem.rectTransform.localScale = Vector3.one * (0.92f + 0.08f * Mathf.SmoothStep(0, 1, e));
            if (glow)
            {
                var c = glow.color; c.a = 0.55f * Mathf.SmoothStep(0, 1, e) * fade * (0.85f + 0.15f * Mathf.Sin(t * 2.2f)); glow.color = c;
                glow.rectTransform.localRotation = Quaternion.Euler(0, 0, t * 6f);
            }
            Reveal(title, revealStart + revealGap * 2, fade, 26);
            if (divider) divider.fillAmount = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - revealStart - revealGap * 2.6f) / 0.6f)) * (fade > 0 ? 1 : 0);
            if (divider) { var c = divider.color; c.a = fade; divider.color = c; }
            Reveal(keyLine, revealStart + revealGap * 3.5f, fade, 14);
            Reveal(desc, revealStart + revealGap * 4.3f, fade, 10);
            float footerAt = revealStart + revealGap * 4.3f + minHold;
            Reveal(footer, footerAt, fade * (0.6f + 0.4f * Mathf.Sin(t * 3f)), 0);

            // 4. close
            if (outT < 0 && t > footerAt && (GameInput.Take(Act.Confirm, GameClock.Now) || GameInput.Take(Act.Attack, GameClock.Now) || GameInput.Take(Act.Execute, GameClock.Now)))
            {
                outT = t;
                Sfx.Reward();
            }
            if (outT >= 0 && t > outT + outTime) End();
            return true;
        }

        void Reveal(TMP_Text txt, float at, float fade, float rise)
        {
            if (!txt) return;
            float r = Mathf.Clamp01((t - at) / 0.45f);
            float a = Mathf.SmoothStep(0, 1, r) * fade;
            var c = txt.color; c.a = a; txt.color = c;
            txt.enabled = a > 0.001f;
            // letters settle from slightly apart, as if being written
            txt.characterSpacing = Mathf.Lerp(rise, 0, Mathf.SmoothStep(0, 1, r));
        }

        void Begin(Ability a)
        {
            cur = entries.Find(x => x.ability == a) ?? new Entry { ability = a, id = a.ToString().ToLowerInvariant(), name = a.ToString() };
            t = 0; outT = -1;
            Active = true;
            GameClock.Paused = true;
            if (panel) panel.SetActive(true);
            if (emblem) emblem.sprite = cur.emblem;
            UiUtil.Text(caption, GameText.Get("ability.caption", "능력 획득"));
            UiUtil.Text(title, GameText.Get($"ability.{cur.id}.name", cur.name));
            UiUtil.Text(keyLine, GameText.Get($"ability.{cur.id}.key", cur.keyLine));
            UiUtil.Text(desc, GameText.Get($"ability.{cur.id}.desc", cur.desc));
            UiUtil.Text(footer, GameText.Get("ability.footer", "[확인] 계속"));
            foreach (var x in new[] { caption, title, keyLine, desc, footer }) if (x) { var c = x.color; c.a = 0; x.color = c; }
            if (divider) divider.fillAmount = 0;
            if (emblemMat) emblemMat.SetFloat(ProgressId, 0);
            // the moment itself, at the player: light and ink thrown out, a heavy hit of sound
            var p = World.Player;
            if (p && World.Fx)
            {
                var at = p.Feet + new Vector2(0, 0.9f);
                World.Fx.Burst(at, 46, new Color(1f, 0.92f, 0.7f), 4.2f, PartKind.Spark, new PartOpts(size: 0.06f, grav: -0.4f, max: 1.1f));
                World.Fx.Burst(at, 30, Color.black, 3.2f, PartKind.Ink, new PartOpts(size: 0.09f, grav: 0.2f, max: 0.9f));
                World.Fx.Burst(at, 18, Color.white, 3.6f, PartKind.Paper, new PartOpts(size: 0.05f, grav: -1.5f, max: 1.4f));
                BloodFx.Flash(at, 2.6f);
            }
            Sfx.AbilityGet();
            GameInput.ClearPresses();
        }

        void End()
        {
            cur = null; Active = false;
            GameClock.Paused = false;
            Game.Rendering.PauseGrey.Progress = 0;
            if (panel) panel.SetActive(false);
            GameInput.ClearPresses();
        }
    }
}
