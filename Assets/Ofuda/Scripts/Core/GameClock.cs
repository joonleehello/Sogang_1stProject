using UnityEngine;

namespace Ofuda.Core
{
    /// <summary>
    /// Game time separate from Unity time (spec 2-1). Hitstop and slow motion only touch
    /// game time; the camera and UI keep running on real time.
    /// </summary>
    public static class GameClock
    {
        /// <summary>Seconds of game time since the scene started.</summary>
        public static float Now { get; private set; }
        /// <summary>Real seconds since the scene started (keeps running through hitstop).</summary>
        public static float Real { get; private set; }
        /// <summary>Game delta this frame. 0 during hitstop, pause and execution cinematics.</summary>
        public static float Dt { get; private set; }
        /// <summary>Real delta this frame, capped at 1/30 s.</summary>
        public static float RealDt { get; private set; }

        /// <summary>Debug time scale (F2 toggles 0.25).</summary>
        public static float TimeScale = 1f;
        /// <summary>Menus (bag, result screen) stop game time.</summary>
        public static bool Paused;
        /// <summary>Set by the execution cinematic: game time stops while it plays on real time.</summary>
        public static bool Cinematic;

        static float hitstopUntil, slowUntil, slowFactor = 0.3f;

        public static bool Frozen => Real < hitstopUntil;

        /// <summary>Freeze game time for the given real seconds. Only ever extends.</summary>
        public static void HitStop(float seconds) => hitstopUntil = Mathf.Max(hitstopUntil, Real + seconds);

        /// <summary>Slow game time to <paramref name="factor"/> for the given real seconds.</summary>
        public static void Slow(float realSeconds, float factor = 0.3f)
        {
            slowUntil = Mathf.Max(slowUntil, Real + realSeconds);
            slowFactor = factor;
        }

        public static void Reset()
        {
            Now = 0; Real = 0; Dt = 0; RealDt = 0; hitstopUntil = 0; slowUntil = 0;
            Paused = false; Cinematic = false; TimeScale = 1f;
        }

        /// <summary>Called once per frame by <see cref="GameLoop"/>.</summary>
        public static void Advance(float unscaledDelta)
        {
            RealDt = Mathf.Min(unscaledDelta, 1f / 30f);
            Real += RealDt;
            bool stopped = Paused || Cinematic || Frozen;
            Dt = stopped ? 0f : RealDt * TimeScale * (Real < slowUntil ? slowFactor : 1f);
            Now += Dt;
        }
    }
}
