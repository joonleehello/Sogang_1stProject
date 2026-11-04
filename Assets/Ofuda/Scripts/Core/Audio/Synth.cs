using System.Collections.Generic;
using UnityEngine;

namespace Ofuda.Core
{
    /// <summary>
    /// The prototype's synthesized cues (the parry ring, the red-attack drum, seal tones, crickets)
    /// rendered once into AudioClips. Same formulas as the web build: an oscillator or filtered
    /// noise with a 4-5 ms attack and an exponential decay. Clips are cached by their parameters.
    /// </summary>
    public static class Synth
    {
        public enum Wave { Sine, Triangle, Square, Saw }
        public enum Filter { Lowpass, Highpass, Bandpass }

        const int Rate = 44100;
        static readonly Dictionary<string, AudioClip> cache = new();

        static float Env(float t, float attack, float dur)
        {
            // exponential ramps 0.0001 -> 1 over attack, then 1 -> 0.0001 over dur
            if (t < attack) return Mathf.Pow(10000f, t / attack) * 0.0001f;
            float k = (t - attack) / Mathf.Max(1e-4f, dur);
            return k >= 1 ? 0 : Mathf.Pow(0.0001f, k);
        }

        /// <summary>Oscillator from <paramref name="freq"/> (optionally sweeping to <paramref name="freqEnd"/>).</summary>
        public static AudioClip Tone(float freq, Wave type, float dur, float freqEnd = 0)
        {
            string key = $"t{freq}:{type}:{dur}:{freqEnd}";
            if (cache.TryGetValue(key, out var c)) return c;
            int n = Mathf.CeilToInt((dur + 0.05f) * Rate);
            var d = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float f = freqEnd > 0 ? freq * Mathf.Pow(freqEnd / freq, Mathf.Min(1, t / dur)) : freq;
                phase += f / Rate;
                float p = (float)(phase % 1.0);
                float s = type switch
                {
                    Wave.Sine => Mathf.Sin(p * Mathf.PI * 2),
                    Wave.Triangle => 1f - 4f * Mathf.Abs(p - 0.5f),
                    Wave.Square => p < 0.5f ? 1f : -1f,
                    _ => 2f * p - 1f,
                };
                d[i] = s * Env(t, 0.004f, dur);
            }
            c = AudioClip.Create(key, n, 1, Rate, false);
            c.SetData(d, 0);
            return cache[key] = c;
        }

        /// <summary>White noise through a biquad whose cutoff sweeps from <paramref name="f0"/> to <paramref name="f1"/>.</summary>
        public static AudioClip Noise(float dur, Filter filter, float f0, float f1 = 0, float q = 1)
        {
            string key = $"n{dur}:{filter}:{f0}:{f1}:{q}";
            if (cache.TryGetValue(key, out var c)) return c;
            int n = Mathf.CeilToInt((dur + 0.05f) * Rate);
            var d = new float[n];
            var rnd = new System.Random(key.GetHashCode());
            float x1 = 0, x2 = 0, y1 = 0, y2 = 0, b0 = 0, b1 = 0, b2 = 0, a1 = 0, a2 = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                if (i % 32 == 0)
                {
                    float fc = f1 > 0 ? f0 * Mathf.Pow(f1 / f0, Mathf.Min(1, t / dur)) : f0;
                    fc = Mathf.Clamp(fc, 10, Rate * 0.45f);
                    float w = 2 * Mathf.PI * fc / Rate, cs = Mathf.Cos(w), alpha = Mathf.Sin(w) / (2 * Mathf.Max(0.0001f, q));
                    float a0;
                    switch (filter)
                    {
                        case Filter.Lowpass: b0 = (1 - cs) / 2; b1 = 1 - cs; b2 = (1 - cs) / 2; break;
                        case Filter.Highpass: b0 = (1 + cs) / 2; b1 = -(1 + cs); b2 = (1 + cs) / 2; break;
                        default: b0 = alpha; b1 = 0; b2 = -alpha; break;
                    }
                    a0 = 1 + alpha; a1 = -2 * cs; a2 = 1 - alpha;
                    b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0;
                }
                float x = (float)(rnd.NextDouble() * 2 - 1);
                float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                d[i] = y * Env(t, 0.005f, dur);
            }
            c = AudioClip.Create(key, n, 1, Rate, false);
            c.SetData(d, 0);
            return cache[key] = c;
        }
    }
}
