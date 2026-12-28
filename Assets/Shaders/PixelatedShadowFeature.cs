using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace ScrapSprawl
{
    public sealed class PixelatedShadowFeature : ScriptableRendererFeature
    {
        [SerializeField] private Shader shader;
        [SerializeField, Min(1f)] private float screenPixelSize = 4f;
        [SerializeField, Range(0f, 1f)] private float shadowStrength = 0.8f;
        [SerializeField, Range(0f, 1f)] private float ditherAmount = 0.9f;

        private Material material;
        private PixelatedShadowPass pass;

        public override void Create()
        {
            CoreUtils.Destroy(material);
            material = shader != null ? CoreUtils.CreateEngineMaterial(shader) : null;
            pass = new PixelatedShadowPass
            {
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (material == null || renderingData.cameraData.cameraType != CameraType.Game ||
                renderingData.cameraData.renderType != CameraRenderType.Base)
                return;

            material.SetFloat("_PixelSize", Mathf.Max(1f, Mathf.Round(screenPixelSize)));
            material.SetFloat("_ShadowStrength", Mathf.Clamp01(shadowStrength));
            material.SetFloat("_DitherAmount", Mathf.Clamp01(ditherAmount));
            pass.Material = material;
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material);
            material = null;
        }

        private sealed class PixelatedShadowPass : ScriptableRenderPass
        {
            public Material Material;

            private sealed class PassData
            {
                public TextureHandle source;
                public Material material;
            }

            public PixelatedShadowPass()
            {
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer || Material == null || !resources.cameraDepthTexture.IsValid())
                    return;

                TextureHandle source = resources.activeColorTexture;
                var descriptor = renderGraph.GetTextureDesc(source);
                descriptor.name = "Pixelated shadow overlay";
                descriptor.clearBuffer = false;
                TextureHandle destination = renderGraph.CreateTexture(descriptor);

                using (var builder = renderGraph.AddRasterRenderPass<PassData>("Pixelated shadows", out var data))
                {
                    data.source = source;
                    data.material = Material;
                    builder.UseTexture(source, AccessFlags.Read);
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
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
