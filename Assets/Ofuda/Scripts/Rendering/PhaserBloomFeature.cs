using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Ofuda.Rendering
{
    /// <summary>
    /// URP renderer feature that draws <see cref="PhaserBloom"/> for the cameras carrying it.
    /// Tools/Ofuda/Build Materials adds it to Assets/Settings/PC_Renderer.
    /// </summary>
    public class PhaserBloomFeature : ScriptableRendererFeature
    {
        public Shader shader;
        Material mat;
        BloomPass pass;

        static readonly int OffsetId = Shader.PropertyToID("_Offset"), BlurId = Shader.PropertyToID("_BlurStrength"),
            TintId = Shader.PropertyToID("_Tint"), StrengthId = Shader.PropertyToID("_Strength");

        public override void Create()
        {
            pass = new BloomPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
            pass.requiresIntermediateTexture = true;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            if (data.cameraData.cameraType != CameraType.Game) return;
            var s = data.cameraData.camera.GetComponent<PhaserBloom>();
            if (!s || !s.isActiveAndEnabled) return;
            if (!mat)
            {
                if (!shader) shader = Shader.Find("Hidden/Ofuda/PhaserBloom");
                if (!shader) return;
                mat = CoreUtils.CreateEngineMaterial(shader);
            }
            var desc = data.cameraData.cameraTargetDescriptor;
            // Phaser steps 2 canvas px per unit of offset; scale from the 720 px tall prototype view
            float px = 2f * desc.height / 720f;
            mat.SetVector(OffsetId, new Vector4(px * s.offsetX / desc.width, px * s.offsetY / desc.height));
            mat.SetFloat(BlurId, s.blurStrength);
            mat.SetColor(TintId, s.color);
            mat.SetFloat(StrengthId, s.strength);
            pass.mat = mat; pass.steps = s.steps;
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(mat);

        class BloomPass : ScriptableRenderPass
        {
            public Material mat;
            public int steps;

            class Data { public TextureHandle src; public Material mat; public int pass; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>();
                if (res.isActiveTargetBackBuffer || !mat) return;
                var cam = res.activeColorTexture;
                var desc = graph.GetTextureDesc(cam);
                desc.clearBuffer = false;
                desc.name = "PhaserBloomA"; var a = graph.CreateTexture(desc);
                desc.name = "PhaserBloomB"; var b = graph.CreateTexture(desc);
                var src = cam;
                for (int i = 0; i < steps; i++)
                {
                    Blit(graph, src, a, 0, false);
                    Blit(graph, a, b, 1, false);
                    src = b;
                }
                Blit(graph, b, cam, 2, true);
            }

            void Blit(RenderGraph graph, TextureHandle src, TextureHandle dst, int shaderPass, bool keep)
            {
                using var builder = graph.AddRasterRenderPass<Data>("PhaserBloom", out var d);
                d.src = src; d.mat = mat; d.pass = shaderPass;
                builder.UseTexture(src, AccessFlags.Read);
                builder.SetRenderAttachment(dst, 0, keep ? AccessFlags.ReadWrite : AccessFlags.Write);
                builder.SetRenderFunc((Data p, RasterGraphContext ctx) => Blitter.BlitTexture(ctx.cmd, p.src, new Vector4(1, 1, 0, 0), p.mat, p.pass));
            }
        }
    }
}
