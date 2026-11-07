using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Game.Rendering
{
    /// <summary>
    /// How far the pause menu's grey has spread over the game view (0 = none, 1 = all of it).
    /// The pause menu drives it; <see cref="PauseGreyFeature"/> draws it.
    /// </summary>
    public static class PauseGrey
    {
        public static float Progress;
    }

    /// <summary>
    /// URP renderer feature that turns the game view to grey ink from the screen edges inward, as far
    /// as <see cref="PauseGrey.Progress"/>. The front is broken up with noise and drawn a little
    /// darker, like ink soaking into paper. Does nothing while Progress is 0.
    /// Tools/Game/Build Materials adds it to Assets/Settings/PC_Renderer.
    /// </summary>
    public class PauseGreyFeature : ScriptableRendererFeature
    {
        public Shader shader;
        Material mat;
        GreyPass pass;
        static readonly int ProgressId = Shader.PropertyToID("_Progress");

        public override void Create()
        {
            pass = new GreyPass { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing };
            pass.requiresIntermediateTexture = true;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            if (data.cameraData.cameraType != CameraType.Game || PauseGrey.Progress <= 0.001f) return;
            if (!mat)
            {
                if (!shader) shader = Shader.Find("Hidden/Game/PauseGrey");
                if (!shader) return;
                mat = CoreUtils.CreateEngineMaterial(shader);
            }
            mat.SetFloat(ProgressId, PauseGrey.Progress);
            pass.mat = mat;
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(mat);

        class GreyPass : ScriptableRenderPass
        {
            public Material mat;

            class Data { public TextureHandle src; public Material mat; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>();
                if (res.isActiveTargetBackBuffer || !mat) return;
                var cam = res.activeColorTexture;
                var desc = graph.GetTextureDesc(cam);
                desc.clearBuffer = false;
                desc.name = "PauseGreyCopy";
                var copy = graph.CreateTexture(desc);
                Blit(graph, cam, copy, null, false);
                Blit(graph, copy, cam, mat, true);
            }

            void Blit(RenderGraph graph, TextureHandle src, TextureHandle dst, Material m, bool keep)
            {
                using var builder = graph.AddRasterRenderPass<Data>("PauseGrey", out var d);
                d.src = src; d.mat = m;
                builder.UseTexture(src, AccessFlags.Read);
                builder.SetRenderAttachment(dst, 0, keep ? AccessFlags.ReadWrite : AccessFlags.Write);
                builder.SetRenderFunc((Data p, RasterGraphContext ctx) =>
                {
                    if (p.mat) Blitter.BlitTexture(ctx.cmd, p.src, new Vector4(1, 1, 0, 0), p.mat, 0);
                    else Blitter.BlitTexture(ctx.cmd, p.src, new Vector4(1, 1, 0, 0), 0, false);
                });
            }
        }
    }
}
