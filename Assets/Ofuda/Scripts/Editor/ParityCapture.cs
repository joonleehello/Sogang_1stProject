using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ofuda.EditorTools
{
    /// <summary>
    /// Renders the game view to a 1280 x 720 PNG for side-by-side checks against the web prototype:
    /// the world through the main camera (with its bloom), then the overlay canvases through the same
    /// camera on a clear background, composited on top. Used by the frame-stepped comparison runs
    /// driven over Unity MCP; play mode only.
    /// </summary>
    public static class ParityCapture
    {
        const int W = 1280, H = 720;

        public static void Capture(string path)
        {
            var cam = Camera.main;
            if (!cam) { Debug.LogWarning("[Ofuda] ParityCapture: no main camera"); return; }
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
            var world = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var ui = new Texture2D(W, H, TextureFormat.RGBA32, false);

            Render(cam, rt, world);

            var canvases = new List<Canvas>();
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas && c.isActiveAndEnabled && c.renderMode == RenderMode.ScreenSpaceOverlay) canvases.Add(c);
            if (canvases.Count > 0)
            {
                var bloom = cam.GetComponent<Rendering.PhaserBloom>();
                bool bloomOn = bloom && bloom.enabled;
                if (bloom) bloom.enabled = false;
                int mask = cam.cullingMask; var flags = cam.clearFlags; var bg = cam.backgroundColor;
                cam.cullingMask = 1 << LayerMask.NameToLayer("UI");
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
                var saved = new List<(CanvasScaler s, CanvasScaler.ScaleMode m, float k)>();
                foreach (var c in canvases)
                {
                    c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1;
                    var s = c.GetComponent<CanvasScaler>();
                    if (s) { saved.Add((s, s.uiScaleMode, s.scaleFactor)); s.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; s.scaleFactor = W / s.referenceResolution.x; }
                }
                Canvas.ForceUpdateCanvases();
                Render(cam, rt, ui);
                foreach (var c in canvases) c.renderMode = RenderMode.ScreenSpaceOverlay;
                foreach (var (s, m, k) in saved) { s.uiScaleMode = m; s.scaleFactor = k; }
                cam.cullingMask = mask; cam.clearFlags = flags; cam.backgroundColor = bg;
                if (bloom) bloom.enabled = bloomOn;

                var w = world.GetPixels32(); var u = ui.GetPixels32();
                for (int i = 0; i < w.Length; i++)
                {
                    int a = u[i].a; if (a == 0) continue;
                    w[i] = new Color32((byte)((u[i].r * a + w[i].r * (255 - a)) / 255), (byte)((u[i].g * a + w[i].g * (255 - a)) / 255),
                        (byte)((u[i].b * a + w[i].b * (255 - a)) / 255), 255);
                }
                world.SetPixels32(w); world.Apply();
            }
            System.IO.File.WriteAllBytes(path, world.EncodeToPNG());
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(world); Object.DestroyImmediate(ui);
        }

        static void Render(Camera cam, RenderTexture rt, Texture2D into)
        {
            var prev = cam.targetTexture;
            cam.targetTexture = rt; cam.aspect = (float)W / H;
            cam.Render();
            // the aspect stays 16:9: set it before stepping too (cam.aspect = 16f / 9f), so the
            // background is laid out for the captured width; call cam.ResetAspect() when done
            cam.targetTexture = prev;
            var act = RenderTexture.active;
            RenderTexture.active = rt; into.ReadPixels(new Rect(0, 0, W, H), 0, 0); into.Apply();
            RenderTexture.active = act;
        }
    }
}
