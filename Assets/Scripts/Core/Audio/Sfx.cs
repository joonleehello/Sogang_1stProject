using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Every game sound in one place (spec 3-15). Each cue layers 2-3 recorded clips from the
    /// <see cref="SfxBank"/> (Resources/SfxBank) with pitch jitter, plus the synthesized ring or
    /// drum where the design needs an unmistakable signal. If a group has no clips the cue falls
    /// back to synthesized noise, so the game still makes sound before art and audio land.
    /// </summary>
    public static class Sfx
    {
        static SfxBank bank;
        static AudioHub hub;
        static readonly Dictionary<string, int> last = new();
        public static bool Muted { get => AudioListener.volume == 0; set => AudioListener.volume = value ? 0 : 1; }

        /// <summary>The bank's master level (the music and the place sounds follow it too).</summary>
        public static float MasterLevel { get { if (!bank) bank = Resources.Load<SfxBank>("SfxBank"); return bank ? bank.masterVolume : 0.7f; } }

        /// <summary>The first clip of a bank group (loops: the cave bed, waterfalls), or null.</summary>
        public static AudioClip Clip(string group)
        {
            if (!bank) bank = Resources.Load<SfxBank>("SfxBank");
            var g = bank ? bank.Get(group) : null;
            return g != null && g.clips.Length > 0 ? g.clips[0] : null;
        }

        static AudioHub Hub
        {
            get
            {
                if (hub) return hub;
                if (!bank) bank = Resources.Load<SfxBank>("SfxBank");
                var go = new GameObject("[Audio]");
                Object.DontDestroyOnLoad(go);
                hub = go.AddComponent<AudioHub>();
                hub.Init(bank);
                return hub;
            }
        }

        // ---- primitives -------------------------------------------------------------
        /// <summary>Play one clip from a bank group (never the same clip twice in a row). False if the group is empty.</summary>
        static bool Play(string group, float vol, float rate = 1f, float delay = 0f, float jitter = -1f)
        {
            var h = Hub;
            var g = bank ? bank.Get(group) : null;
            if (g == null || g.clips.Length == 0) return false;
            int i = Random.Range(0, g.clips.Length);
            if (g.clips.Length > 1 && last.TryGetValue(group, out var li) && li == i) i = (i + 1) % g.clips.Length;
            last[group] = i;
            float j = jitter < 0 ? bank.pitchJitter : jitter;
            h.PlayClip(g.clips[i], vol, rate * (1 + Random.Range(-j, j)), delay);
            Music.OnSfx(group);
            return true;
        }

        static void Tone(float freq, Synth.Wave type, float dur, float vol, float freqEnd = 0, float delay = 0) =>
            Hub.PlayClip(Synth.Tone(freq, type, dur, freqEnd), vol, 1f, delay);

        static void Noise(float dur, float vol, Synth.Filter f, float f0, float f1 = 0, float q = 1, float delay = 0) =>
            Hub.PlayClip(Synth.Noise(dur, f, f0, f1, q), vol, 1f, delay);

        const Synth.Wave Sine = Synth.Wave.Sine, Tri = Synth.Wave.Triangle, Sq = Synth.Wave.Square, Saw = Synth.Wave.Saw;
        const Synth.Filter LP = Synth.Filter.Lowpass, HP = Synth.Filter.Highpass, BP = Synth.Filter.Bandpass;

        // ---- cues ---------------------------------------------------------------------
        /// <summary>Player and enemy swings; <paramref name="heavy"/> also covers red unparryable swings.</summary>
        public static void Swing(bool heavy = false, bool enemy = false)
        {
            float r = enemy ? 0.9f : 1.04f;
            if (!Play(heavy ? "swingH" : "swing", heavy ? 0.6f : 0.48f, heavy ? r * 0.9f : r)) Noise(heavy ? 0.22f : 0.14f, heavy ? 0.5f : 0.35f, BP, heavy ? 900 : 1600, heavy ? 300 : 600, 1.2f);
            Play("cloth", 0.16f, 1.2f, 0, 0.15f);
        }

        /// <summary>Blade bites: a slice on top of a body thump.</summary>
        public static void Hit(bool heavy = false)
        {
            bool a = Play("slice", heavy ? 0.75f : 0.6f, heavy ? 0.85f : 1f);
            bool b = Play(heavy ? "thudH" : "thud", heavy ? 0.85f : 0.7f, 1f, 0.005f);
            if (!a && !b) { Noise(0.09f, 0.7f, LP, 2400, 400); Tone(140, Tri, 0.09f, 0.4f, 70); }
        }

        /// <summary>"칭": steel on steel with the clean ring on top so a parry stays unmistakable.</summary>
        public static void Parry(bool perfect = false)
        {
            if (!Play("clash", 0.95f, perfect ? 1.08f : 1f, 0, 0.04f)) Noise(0.05f, 0.6f, HP, 4000);
            Play("metalL", 0.35f, 1.3f);
            // the bright ring that tells a parry apart: a struck steel ring, plus the old tone a little lower in the mix
            if (!Play("ring", perfect ? 0.8f : 0.5f, perfect ? 1.15f : 1.3f)) Tone(2350, Sine, perfect ? 0.7f : 0.45f, perfect ? 0.2f : 0.12f);
            Tone(2350, Sine, perfect ? 0.5f : 0.3f, perfect ? 0.08f : 0.05f);
            if (perfect) Tone(4700, Sine, 0.5f, 0.05f, 0, 0.03f);
        }

        /// <summary>A guarded hit: duller clash, lower pitch.</summary>
        public static void Block()
        {
            if (!Play("clashD", 0.65f, 0.82f)) { Tone(900, Sq, 0.06f, 0.18f, 600); Noise(0.06f, 0.4f, BP, 2500); }
            Play("metalH", 0.45f, 0.9f);
        }

        /// <summary>Soft high tick riding on the white glint telegraph.</summary>
        public static void Glint() { Tone(3100, Sine, 0.12f, 0.07f); Play("metalL", 0.08f, 2.2f); }
        /// <summary>"둥": low drum for an unparryable red attack.</summary>
        public static void Drum() { Tone(95, Sine, 0.55f, 0.9f, 48); Noise(0.12f, 0.35f, LP, 300, 80); Play("thudH", 0.5f, 0.6f); }
        /// <summary>Low ground rumble that swells for <paramref name="seconds"/> (the final boss climbing out of the floor).</summary>
        public static void Rumble(float seconds) { Noise(seconds, 0.5f, LP, 120, 220, 1); Tone(42, Sine, seconds, 0.45f, 58); Play("thudH", 0.25f, 0.45f); }
        public static void Hurt() { if (!Play("thudH", 0.9f, 0.95f)) Noise(0.15f, 0.6f, LP, 1500, 200); Play("slice", 0.4f, 0.78f); Tone(180, Saw, 0.14f, 0.12f, 80); }
        public static void Seal() { if (!Play("paper", 0.6f, 1.1f)) Noise(0.05f, 0.25f, BP, 3000); Tone(720, Tri, 0.08f, 0.08f, 980); }
        public static void SealPartial() { Tone(520, Tri, 0.05f, 0.08f); }
        public static void Sealed() { if (!Play("bell", 0.45f, 0.75f)) { Tone(196, Sine, 0.6f, 0.35f); Tone(294, Sine, 0.6f, 0.25f); } Tone(392, Sine, 0.8f, 0.08f, 0, 0.05f); }
        public static void Burn() { if (!Play("fire", 0.65f, 1f)) Noise(0.25f, 0.22f, BP, 1800, 900, 0.8f); Play("wood", 0.3f, 0.8f); }
        public static void Execute()
        {
            Play("draw", 0.45f, 1f);
            Play("swingH", 0.75f, 0.78f, 0.03f);
            Play("slice", 0.9f, 0.72f, 0.06f);
            Play("thudH", 1f, 0.75f, 0.07f);
            Tone(60, Sine, 0.9f, 0.9f, 30); Noise(0.5f, 0.45f, LP, 900, 60, 1, 0.06f);
        }
        public static void Throw() { Play("cloth", 0.3f, 1.5f); if (!Play("paper", 0.35f, 1.4f)) Noise(0.12f, 0.22f, BP, 2600, 1200, 2); }
        public static void Dodge() { if (!Play("cloth", 0.55f, 1.15f, 0, 0.12f)) Noise(0.16f, 0.25f, BP, 700, 2000, 0.8f); Noise(0.14f, 0.1f, BP, 800, 2200, 0.8f); }
        public static void Jump() { Play("cloth", 0.28f, 1.1f); if (!Play("step", 0.2f, 1.15f)) Noise(0.08f, 0.18f, LP, 800, 300); }
        public static void Land(bool hard = false) { if (!Play("step", hard ? 0.55f : 0.36f, hard ? 0.8f : 0.92f)) Noise(0.06f, 0.2f, LP, 500); if (hard) Play("cloth", 0.2f, 0.9f); }
        /// <summary>A footstep in shallow water: a soft slosh.</summary>
        public static void Wade() { if (!Play("wade", 0.22f, 1f, 0, 0.08f)) Step(); }
        public static void Step(bool wood = false) { if (!Play(wood ? "stepW" : "step", wood ? 0.16f : 0.2f, 1f, 0, 0.1f)) Noise(0.03f, 0.06f, LP, 500); }
        public static void Heal() { if (!Play("drink", 0.7f, 1f)) Tone(523, Sine, 0.3f, 0.15f); Play("chime", 0.25f, 1.2f, 0.25f); }
        public static void Knot() { Play("metalH", 0.8f, 0.55f); if (!Play("gong", 0.9f, 0.8f)) Tone(70, Saw, 1.2f, 0.3f, 40); Noise(0.9f, 0.3f, LP, 600, 80); Tone(110, Sine, 1f, 0.35f, 55, 0.3f); }
        public static void Chop() { if (!Play("chop", 0.7f, 1f, 0, 0.1f)) Noise(0.09f, 0.5f, LP, 2000, 400); Play("wood", 0.35f, 1.1f); }
        public static void Shatter() { if (!Play("pot", 0.85f, 1f, 0, 0.1f)) Play("plate", 0.75f, 1f, 0, 0.1f); Play("plate", 0.3f, 1.2f, 0.02f); }
        public static void Timber() { Play("wood", 0.8f, 0.6f); Play("chop", 0.6f, 0.7f, 0.05f); Noise(0.5f, 0.25f, LP, 900, 200, 1, 0.1f); }
        public static void Ui() { if (!Play("ui", 0.5f, 1f, 0, 0.03f)) Tone(880, Sine, 0.06f, 0.1f); }
        /// <summary>Money comes in: a few coins.</summary>
        public static void Coin() { if (!Play("coin", 0.4f, 1f, 0, 0.08f)) Tone(1320, Sine, 0.08f, 0.06f); }
        /// <summary>An item picked up: a clear chime.</summary>
        public static void Pickup() { if (!Play("chime", 0.5f, 1f)) Reward(); }
        /// <summary>The 능력 획득 card: a gong under a rising shimmer.</summary>
        public static void AbilityGet() { Play("gong", 0.9f, 0.9f); Play("magic", 0.6f, 0.9f, 0.15f); Play("chime", 0.4f, 0.8f, 0.5f); }
        /// <summary>A boss arena closes: a gong and a roar.</summary>
        public static void BossIntro(bool final) { Play("gong", 1f, final ? 0.7f : 0.85f); Play(final ? "roar" : "roarS", final ? 0.9f : 0.6f, final ? 0.9f : 0.8f, 0.45f); Drum(); }
        /// <summary>Into the water.</summary>
        public static void Splash() { Play("splash", 0.55f, 1f, 0, 0.1f); }
        // dialogue: a soft blip every couple of letters while a line types out, pitched per speaker
        public static void Talk(float pitch = 1f) { Tone(540f * pitch * Random.Range(0.94f, 1.06f), Sine, 0.035f, 0.035f); }
        // pause menu: the sword flies in (whoosh), sticks (thunk), each option's brush stroke (swish)
        public static void MenuWhoosh() { if (!Play("swingH", 0.55f, 1.25f, 0.03f, 0)) Noise(0.14f, 0.3f, BP, 900, 2600, 0.8f); }
        public static void MenuThunk()
        {
            if (!Play("chop", 0.8f, 0.85f, 0, 0)) Noise(0.09f, 0.5f, LP, 1800, 300);
            Play("metalL", 0.3f, 1.35f, 0, 0); Play("thudH", 0.45f, 0.8f, 0, 0);
        }
        public static void MenuStroke(int i) { if (!Play("cloth", 0.22f, 1.55f + i * 0.08f, 0, 0)) Noise(0.07f, 0.12f, BP, 2400, 1400); }
        public static void Deny() { if (!Play("deny", 0.55f, 1f)) Tone(220, Tri, 0.1f, 0.15f, 180); }
        /// <summary>The signal bell at a lift landing; a dull clank while the lift is locked.</summary>
        public static void Bell(bool dull = false) { if (!Play("bell", dull ? 0.35f : 0.7f, dull ? 0.7f : 1f)) Tone(dull ? 330 : 880, Sine, dull ? 0.3f : 1.4f, 0.15f); }
        /// <summary>The lift's pull rope tugged: rope creak and a wooden knock.</summary>
        public static void RopePull() { if (!Play("rope", 0.6f, 1f)) { Play("cloth", 0.5f, 0.8f); Play("wood", 0.4f, 1.1f, 0.05f); } }
        /// <summary>The hero falls: a heavy hit and a low ink swell.</summary>
        public static void Death() { if (!Play("death", 0.8f, 1f)) { Play("thudH", 0.9f, 0.7f); Tone(110, Sine, 1.2f, 0.4f, 45); } }
        /// <summary>The soul leaves the body: a soft rising shimmer.</summary>
        public static void SoulRise() { if (!Play("soul", 0.55f, 1f)) { Tone(660, Sine, 0.9f, 0.08f, 1320); Tone(990, Sine, 0.9f, 0.05f, 1980, 0.08f); } }
        /// <summary>The hero stands again at the shrine.</summary>
        public static void Revive() { if (!Play("revive", 0.6f, 1f)) { Tone(392, Sine, 0.5f, 0.12f); Tone(587, Sine, 0.7f, 0.1f, 0, 0.1f); Tone(784, Sine, 0.9f, 0.08f, 0, 0.2f); } }
        public static void Reward() { if (!Play("chime", 0.45f, 1.05f)) { Tone(660, Sine, 0.2f, 0.15f); Tone(990, Sine, 0.3f, 0.12f, 0, 0.08f); } }

        // ---- ambience -----------------------------------------------------------------
        /// <summary>Day: birds and wind (plus a quieter wind layer). Night: wind and crickets. No owl-like low tones by day.</summary>
        public static void StartAmbient(bool night)
        {
            var h = Hub;
            AudioClip day = bank?.Get("ambDay")?.clips is { Length: > 0 } d ? d[0] : null;
            AudioClip wind = bank?.Get("ambWind")?.clips is { Length: > 0 } w ? w[0] : null;
            h.SetAmbient(night ? wind : day, night ? 0.9f : 0.8f, night ? null : wind, 0.35f, night);
        }

        public static void StopAmbient() { if (hub) hub.SetAmbient(null, 0, null, 0, false); }

        internal static void Cricket() { for (int i = 0; i < 3; i++) Tone(4300 + Random.value * 300, Sine, 0.05f, 0.015f, 0, i * 0.09f); }
    }

    /// <summary>Pooled AudioSources for one-shots plus a cross-fading ambience looper.</summary>
    public class AudioHub : MonoBehaviour
    {
        SfxBank bank;
        readonly List<AudioSource> pool = new();
        int next;
        Looper a, b;
        bool night; float cricketT, surface = 1f;
        AudioReverbFilter reverb;
        /// <summary>Wet level of the cave reverb at full depth (millibels; -10000 is off, 0 is full).</summary>
        public static float CaveRoom = -1700;

        public void Init(SfxBank bk)
        {
            bank = bk;
            for (int i = 0; i < 24; i++) pool.Add(NewSource());
            a = new Looper(this); b = new Looper(this);
            // underground every effect rings off the rock a little; the music lives on another object and stays dry
            reverb = gameObject.AddComponent<AudioReverbFilter>();
            reverb.reverbPreset = AudioReverbPreset.User;
            reverb.dryLevel = 0; reverb.room = -10000; reverb.roomHF = -900; reverb.roomLF = 0;
            reverb.decayTime = 1.9f; reverb.decayHFRatio = 0.55f;
            reverb.reflectionsLevel = -1400; reverb.reflectionsDelay = 0.025f;
            reverb.reverbLevel = -600; reverb.reverbDelay = 0.04f;
            reverb.diffusion = 100; reverb.density = 100;
            reverb.enabled = false;
        }

        AudioSource NewSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = 0;
            return s;
        }

        float Master => bank ? bank.masterVolume : 0.7f;
        float AmbVol => bank ? bank.ambienceVolume : 0.55f;

        public void PlayClip(AudioClip c, float vol, float pitch, float delay)
        {
            if (!c) return;
            var s = pool[next]; next = (next + 1) % pool.Count;
            s.Stop();
            s.clip = c; s.volume = Mathf.Clamp01(vol * Master); s.pitch = pitch;
            if (delay > 0) s.PlayScheduled(AudioSettings.dspTime + delay); else s.Play();
        }

        public void SetAmbient(AudioClip main, float mainVol, AudioClip extra, float extraVol, bool isNight)
        {
            night = isNight;
            a.Set(main, mainVol); b.Set(extra, extraVol);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            // birds, wind and crickets belong above ground: underground only the cave bed (drips) is left
            surface = Mathf.MoveTowards(surface, 1f - Mathf.Clamp01(Music.CaveAmount * 1.6f), dt * 0.5f);
            a.Tick(dt, Master * AmbVol * surface); b.Tick(dt, Master * AmbVol * surface);
            if (reverb)
            {
                float cave = Mathf.Clamp01(Music.CaveAmount);
                reverb.enabled = cave > 0.02f;
                // millibels are logarithmic: ease the wet level in over the last part of the descent
                reverb.room = Mathf.Lerp(-10000f, CaveRoom, Mathf.Sqrt(cave));
            }
            if (night && surface > 0.5f)
            {
                cricketT += dt;
                if (cricketT > 1.4f) { cricketT = 0; if (Random.value >= 0.5f) Sfx.Cricket(); }
            }
        }

        /// <summary>Two sources playing the same clip, each fading in and out over 3 s so the loop point never shows.</summary>
        class Looper
        {
            readonly AudioSource[] s = new AudioSource[2];
            AudioClip clip; float vol; int cur; float t;
            public Looper(AudioHub h) { s[0] = h.NewSource(); s[1] = h.NewSource(); }

            public void Set(AudioClip c, float v)
            {
                if (c == clip && Mathf.Approximately(v, vol)) return;
                clip = c; vol = v; t = 0; cur = 0;
                foreach (var x in s) x.Stop();
                if (c) { s[0].clip = c; s[0].time = 0; s[0].Play(); }
            }

            public void Tick(float dt, float master)
            {
                if (!clip) return;
                float fade = Mathf.Min(3f, clip.length / 4f);
                t += dt;
                if (t >= clip.length - fade)
                {
                    t = 0; cur ^= 1;
                    s[cur].clip = clip; s[cur].time = 0; s[cur].Play();
                }
                for (int i = 0; i < 2; i++)
                {
                    if (!s[i].isPlaying) continue;
                    float p = s[i].time, k = Mathf.Min(1, p / fade) * Mathf.Min(1, (clip.length - p) / fade);
                    s[i].volume = Mathf.Clamp01(vol * master * k);
                }
            }
        }
    }
}
