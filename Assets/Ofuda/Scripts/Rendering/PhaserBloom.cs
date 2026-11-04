using UnityEngine;

namespace Ofuda.Rendering
{
    /// <summary>
    /// Turns on the prototype's bloom for this camera (Phaser addBloom(color, offsetX, offsetY,
    /// blurStrength, strength, steps)). Drawn by <see cref="PhaserBloomFeature"/> on the URP renderer;
    /// cameras without this component (the title screen) get none, and the HUD canvas is not affected.
    /// The look: half of the frame is mixed with a faint blur, so the picture comes out at about 60%
    /// brightness with soft light around bright areas. The background art was tuned with it on.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class PhaserBloom : MonoBehaviour
    {
        public Color color = Color.white;
        [Tooltip("Blur tap spacing in prototype pixels (1280 x 720 view).")]
        public float offsetX = 1, offsetY = 1;
        [Tooltip("Weight of the centre tap in each blur pass.")]
        public float blurStrength = 1;
        [Tooltip("How much of the blurred picture goes back in.")]
        public float strength = 0.18f;
        [Range(1, 8)] public int steps = 4;
    }
}
