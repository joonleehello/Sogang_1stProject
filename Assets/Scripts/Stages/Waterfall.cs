using UnityEngine;

namespace Game.Stages
{
    /// <summary>
    /// A waterfall on a painted map (Game/Waterfall sheet, mist and spray at its foot). The ranges are
    /// editable in the scene: change them and press Rebake on the level's MapLook. While playing it keeps
    /// rippling the pool it falls into.
    /// </summary>
    public class Waterfall : MonoBehaviour
    {
        [Tooltip("World x of the sheet's centre and its width (u).")]
        public float x, width = 1.2f;
        [Tooltip("World y where the water leaves the rock, and where it lands.")]
        public float top, bottom;
        public WaterZone pool;
        public float rippleEvery = 1.2f; // pool ripples live ~5 s in four slots: slower keeps them travelling far
        float next;

        void Update()
        {
            if (!pool || !Application.isPlaying || Time.time < next) return;
            next = Time.time + rippleEvery * Random.Range(0.8f, 1.25f);
            pool.Disturb(x + Random.Range(-width * 0.35f, width * 0.35f), Random.value < 0.3f);
        }
    }
}
