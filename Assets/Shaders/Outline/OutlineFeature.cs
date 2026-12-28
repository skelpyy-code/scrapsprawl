using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace ScrapSprawl
{
    public sealed class OutlineFeature : ScriptableRendererFeature
    {
        [SerializeField] private Material material;
        private PixelPass pass;

        public void SetMaterial(Material value) => material = value;

        public override void Create()
        {
            pass = new PixelPass { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (material == null || renderingData.cameraData.cameraType != CameraType.Game ||
                renderingData.cameraData.renderType != CameraRenderType.Base) return;
            pass.Material = material;
            renderer.EnqueuePass(pass);
        }

        private sealed class PixelPass : ScriptableRenderPass
        {
            public Material Material;

            private sealed class PassData
            {
                public TextureHandle source;
                public Material material;
            }

            public PixelPass()
            {
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer || Material == null) return;

                TextureHandle source = resources.activeColorTexture;
                var descriptor = renderGraph.GetTextureDesc(source);
                descriptor.name = "Retro pixel color";
                descriptor.clearBuffer = false;
                TextureHandle destination = renderGraph.CreateTexture(descriptor);
                using (var builder = renderGraph.AddRasterRenderPass<PassData>("Retro pixels and outlines", out var data))
                {
                    data.source = source;
                    data.material = Material;
                    builder.UseTexture(source, AccessFlags.Read);
                    if (resources.cameraDepthTexture.IsValid())
                        builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    if (resources.cameraNormalsTexture.IsValid())
                        builder.UseTexture(resources.cameraNormalsTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(destination, 0, AccessFlags.Write);
                    builder.SetRenderFunc(static (PassData passData, RasterGraphContext context) =>
                    {
                        Blitter.BlitTexture(context.cmd, passData.source, new Vector4(1, 1, 0, 0), passData.material, 0);
                    });
                }
                resources.cameraColor = destination;
            }
        }
    }
}
