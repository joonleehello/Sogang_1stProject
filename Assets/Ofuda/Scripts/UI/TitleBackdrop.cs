using UnityEngine;
using Ofuda.Stages;

namespace Ofuda.UI
{
    /// <summary>
    /// Title screen background (prototype main.ts Menu): the game's own <see cref="Parallax"/>,
    /// with the camera panning right at 40 px/s and the time of day swaying between day and a
    /// little dusk. Put it on the title camera.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class TitleBackdrop : MonoBehaviour
    {
        public Parallax parallax;
        [Tooltip("Camera pan in units per second (prototype 40 px/s).")]
        public float panSpeed = 0.4f;

        float t;

        void Update()
        {
            t += Time.unscaledDeltaTime;
            // prototype cam.scrollX = t * 40 px: the 12.8 x 7.2 u view's left edge, the level top at y 0
            transform.position = new Vector3(6.4f + t * panSpeed, -3.6f, transform.position.z);
            if (parallax) parallax.theme = (Mathf.Sin(t * 0.05f) * 0.5f + 0.5f) * 0.4f;
        }
    }
}
