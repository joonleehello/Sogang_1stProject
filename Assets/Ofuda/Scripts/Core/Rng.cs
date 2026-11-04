using UnityEngine;

namespace Ofuda.Core
{
    /// <summary>
    /// Random numbers for gameplay decisions (enemy choices, timings, evades). Effects and audio
    /// keep using UnityEngine.Random. Tests set <see cref="Fixed"/> so a run plays out the same
    /// every time, and the same as the web prototype with Math.random pinned to that value.
    /// </summary>
    public static class Rng
    {
        /// <summary>When set, every call returns this value instead of a random one.</summary>
        public static float? Fixed;

        /// <summary>[0, 1), like Math.random.</summary>
        public static float Value => Fixed ?? Random.value;
    }
}
