using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Background music and the place ambience. Music: the tracks in Resources/Music (field, cave, boss_mid,
    /// boss_final); <see cref="Want"/> names the one that should play and it cross-fades there. It sits low
    /// under the effects, and every combat sound (<see cref="OnSfx"/>) ducks it a little more for a moment
    /// so blades always read. Ambience: a cave bed whose level follows how far underground the camera is
    /// (<see cref="CaveAmount"/>), and point sources (waterfalls, the river) that grow louder as the player
    /// comes near (<see cref="AddEmitter"/>).
    /// </summary>
    public class Music : MonoBehaviour
    {
        static Music inst;
        static Music I { get { if (!inst) { var go = new GameObject("Music"); DontDestroyOnLoad(go); inst = go.AddComponent<Music>(); } return inst; } }

        /// <summary>Music level under everything (0..1), before ducking.</summary>
        public static float Volume = 0.34f;
        /// <summary>How far underground the listener is (0 surface .. 1 deep cave); stages set it every frame.</summary>
        public static float CaveAmount;

        class Emitter { public Vector2 a, b; public float radius, vol; public AudioSource src; }

        readonly AudioSource[] decks = new AudioSource[2];
        int live;
        string want, playing;
        float duck, fade = 1f;
        AudioSource caveBed;
        readonly List<Emitter> emitters = new();
        readonly Dictionary<string, AudioClip> clips = new();

        static readonly HashSet<string> combat = new() { "swing", "swingH", "clash", "clashD", "slice", "thud", "thudH", "metalH", "metalL", "ring", "gong", "roar", "roarS", "pot", "death" };

        /// <summary>Play <paramref name="track"/> (Resources/Music/&lt;track&gt;), cross-fading from whatever plays. Null fades out.</summary>
        public static void Want(string track) => I.want = track;

        /// <summary>Called by <see cref="Sfx"/> for every recorded one-shot: combat sounds duck the music briefly.</summary>
        public static void OnSfx(string group)
        {
            if (!inst || !combat.Contains(group)) return;
            inst.duck = Mathf.Max(inst.duck, group is "gong" or "roar" or "death" ? 0.6f : 0.4f);
        }

        /// <summary>A looping place sound along the segment a-b, full within the segment and fading out over <paramref name="radius"/>.</summary>
        public static void AddEmitter(string group, Vector2 a, Vector2 b, float radius, float vol)
        {
            var clip = Sfx.Clip(group);
            if (!clip) return;
            var src = I.gameObject.AddComponent<AudioSource>();
            src.clip = clip; src.loop = true; src.playOnAwake = false; src.volume = 0; src.spatialBlend = 0;
            src.time = Random.Range(0f, clip.length);
            src.Play();
            I.emitters.Add(new Emitter { a = a, b = b, radius = radius, vol = vol, src = src });
        }

        /// <summary>Drop every place sound (scene change).</summary>
        public static void ClearEmitters()
        {
            if (!inst) return;
            foreach (var e in inst.emitters) if (e.src) Destroy(e.src);
            inst.emitters.Clear();
        }

        void Awake()
        {
            for (int i = 0; i < 2; i++)
            {
                decks[i] = gameObject.AddComponent<AudioSource>();
                decks[i].loop = true; decks[i].playOnAwake = false; decks[i].volume = 0; decks[i].spatialBlend = 0;
            }
            caveBed = gameObject.AddComponent<AudioSource>();
            caveBed.loop = true; caveBed.playOnAwake = false; caveBed.volume = 0;
        }

        AudioClip Load(string track)
        {
            if (string.IsNullOrEmpty(track)) return null;
            if (!clips.TryGetValue(track, out var c)) clips[track] = c = Resources.Load<AudioClip>("Music/" + track);
            return c;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (want != playing)
            {
                // the old deck fades out on its own; the new one starts from silence
                var c = Load(want);
                playing = want;
                live = 1 - live;
                decks[live].Stop();
                decks[live].clip = c;
                decks[live].volume = 0;
                if (c) decks[live].Play();
                fade = 0;
            }
            fade = Mathf.MoveTowards(fade, 1, dt / 1.8f);
            duck = Mathf.MoveTowards(duck, 0, dt * 1.6f);
            float master = Sfx.MasterLevel;
            float level = Volume * master * (1 - duck);
            decks[live].volume = level * Mathf.SmoothStep(0, 1, fade);
            var old = decks[1 - live];
            old.volume = Mathf.MoveTowards(old.volume, 0, dt * level / 1.2f + dt * 0.05f);
            if (old.isPlaying && old.volume <= 0.001f) old.Stop();

            // the cave bed under the music
            if (!caveBed.clip) caveBed.clip = Sfx.Clip("ambCave");
            if (caveBed.clip && !caveBed.isPlaying && CaveAmount > 0.01f) caveBed.Play();
            caveBed.volume = Mathf.MoveTowards(caveBed.volume, 0.55f * master * Mathf.Clamp01(CaveAmount), dt * 0.4f);

            // place sounds: louder as the player nears their segment
            var p = World.Player;
            Vector2 at = p ? p.Feet + new Vector2(0, 0.8f) : (Camera.main ? (Vector2)Camera.main.transform.position : Vector2.zero);
            foreach (var e in emitters)
            {
                if (!e.src) continue;
                var ab = e.b - e.a;
                float k = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector2.Dot(at - e.a, ab) / ab.sqrMagnitude) : 0;
                float d = Vector2.Distance(at, e.a + ab * k);
                float v = e.vol * master * Mathf.Pow(Mathf.Clamp01(1 - d / e.radius), 1.6f);
                e.src.volume = Mathf.MoveTowards(e.src.volume, v, dt * 0.8f);
            }
        }
    }
}
