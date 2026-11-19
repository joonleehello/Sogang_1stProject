using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Game.Rendering
{
    /// <summary>
    /// Draws water bodies after everything else in the frame: first copies the camera colour into
    /// _WaterGrabTex, then draws every renderer whose shader has a "GameWater" pass (Game/WaterBody),
    /// which refracts and mirrors that copy. Water is therefore drawn over the actors that stand in
    /// it, bending their submerged part. Tools/Game/Build Game Map Scene adds it to the PC renderer.
    /// It asks for an intermediate colour texture: without one (WebGL renders straight to the back
    /// buffer) there is nothing to copy and the water would not be drawn at all.
    /// </summary>
    public class WaterFeature : ScriptableRendererFeature
    {
        WaterPass pass;

        public override void Create() => pass = new WaterPass { renderPassEvent = RenderPassEvent.AfterRenderingTransparents, requiresIntermediateTexture = true };

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            var t = data.cameraData.cameraType;
            if (t == CameraType.Game || t == CameraType.SceneView) renderer.EnqueuePass(pass);
        }

        class WaterPass : ScriptableRenderPass
        {
            static readonly ShaderTagId[] Tags = { new("GameWaterTop"), new("GameWater") };
            static readonly ShaderTagId Mark = new("GameStencilMark");
            static readonly int GrabId = Shader.PropertyToID("_WaterGrabTex");
            class CopyData { public TextureHandle src; }
            class DrawData { public RendererListHandle list; }
            class MarkData { public RendererListHandle list; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>();
                if (res.isActiveTargetBackBuffer) return;
                var rd = frame.Get<UniversalRenderingData>();
                var cam = frame.Get<UniversalCameraData>();
                var light = frame.Get<UniversalLightData>();

                var drawing = RenderingUtils.CreateDrawingSettings(new System.Collections.Generic.List<ShaderTagId>(Tags), rd, cam, light, SortingCriteria.CommonTransparent);
                var list = graph.CreateRendererList(new RendererListParams(rd.cullResults, drawing, new FilteringSettings(RenderQueueRange.all)));
                var markDraw = RenderingUtils.CreateDrawingSettings(Mark, rd, cam, light, SortingCriteria.CommonTransparent);
                var markList = graph.CreateRendererList(new RendererListParams(rd.cullResults, markDraw, new FilteringSettings(RenderQueueRange.all)));
                var depth = res.activeDepthTexture;
                bool hasDepth = depth.IsValid();

                var color = res.activeColorTexture;
                var desc = graph.GetTextureDesc(color);
                desc.name = "WaterGrab"; desc.clearBuffer = false;
                var grab = graph.CreateTexture(desc);

                using (var b = graph.AddRasterRenderPass<CopyData>("Water Grab", out var d))
                {
                    d.src = color;
                    b.UseTexture(color, AccessFlags.Read);
                    b.SetRenderAttachment(grab, 0, AccessFlags.Write);
                    b.SetGlobalTextureAfterPass(grab, GrabId);
                    b.SetRenderFunc((CopyData p, RasterGraphContext ctx) => Blitter.BlitTexture(ctx.cmd, p.src, new Vector4(1, 1, 0, 0), 0, true));
                }

                if (hasDepth)
                {
                    using var mb = graph.AddRasterRenderPass<MarkData>("Water Actor Mark", out var md);
                    md.list = markList;
                    mb.UseRendererList(markList);
                    mb.SetRenderAttachment(color, 0, AccessFlags.ReadWrite);
                    mb.SetRenderAttachmentDepth(depth, AccessFlags.ReadWrite);
                    mb.SetRenderFunc((MarkData p, RasterGraphContext ctx) => ctx.cmd.DrawRendererList(p.list));
                }

                using (var b = graph.AddRasterRenderPass<DrawData>("Water Draw", out var d))
                {
                    d.list = list;
                    b.UseRendererList(list);
                    b.UseTexture(grab, AccessFlags.Read);
                    b.SetRenderAttachment(color, 0, AccessFlags.ReadWrite);
                    if (hasDepth) b.SetRenderAttachmentDepth(depth, AccessFlags.Read);
                    b.AllowGlobalStateModification(true);
                    b.SetRenderFunc((DrawData p, RasterGraphContext ctx) => ctx.cmd.DrawRendererList(p.list));
                }
            }
        }
    }
}
