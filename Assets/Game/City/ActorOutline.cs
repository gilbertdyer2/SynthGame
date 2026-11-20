using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Two render passes the pixel view adds to its world camera for actor models (CityActor.shader):
//   1. before the opaques, actors alone are drawn into _ActorDepthTex (their "ActorDepth"
//      pass). The actor shader reads it to darken a part where a nearer part overlaps it.
//   2. after the opaques, a full-screen pass turns every pixel that touches an actor but has
//      none on it into the one-pixel dark outline (ActorOutline.shader).
// Both work on the low-resolution target, so the outline is exactly one pixel of the pixel
// grid. Cameras without a pixel view (scene view, headless tests) get neither.
public sealed class ActorOutline
{
    static readonly int DepthTexture = Shader.PropertyToID("_ActorDepthTex");
    static readonly int DepthOn = Shader.PropertyToID("_ActorDepthOn");
    static readonly int OutlineColor = Shader.PropertyToID("_ActorOutlineColor");

    readonly DepthPass depthPass = new DepthPass();
    readonly OutlinePass outlinePass = new OutlinePass();
    Material material;

    // Call from RenderPipelineManager.beginCameraRendering for every camera
    public void Enqueue(Camera camera, bool pixelWorld) {
        Shader.SetGlobalFloat(DepthOn, pixelWorld ? 1f : 0f);
        if (!pixelWorld)
            return;
        if (material == null) {
            var shader = Resources.Load<Shader>("SynthGame/ActorOutline");
            if (shader == null)
                return;
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            // The palette's darkest twilight (tw0)
            material.SetColor(OutlineColor, new Color(0x12 / 255f, 0x0e / 255f, 0x1c / 255f));
        }
        outlinePass.material = material;
        ScriptableRenderer renderer = camera.GetUniversalAdditionalCameraData().scriptableRenderer;
        renderer.EnqueuePass(depthPass);
        renderer.EnqueuePass(outlinePass);
    }

    public void Dispose() {
        Shader.SetGlobalFloat(DepthOn, 0f);
        depthPass.Dispose();
        if (material != null) {
            if (Application.isPlaying)
                Object.Destroy(material);
            else
                Object.DestroyImmediate(material);
        }
        material = null;
    }

    sealed class DepthPass : ScriptableRenderPass
    {
        static readonly ShaderTagId Tag = new ShaderTagId("ActorDepth");
        RTHandle colour, depth;

        public DepthPass() {
            renderPassEvent = RenderPassEvent.BeforeRenderingOpaques;
        }

        public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData) {
            RenderTextureDescriptor target = renderingData.cameraData.cameraTargetDescriptor;
            target.msaaSamples = 1;
            RenderTextureDescriptor colourTarget = target;
            colourTarget.depthBufferBits = 0;
            colourTarget.graphicsFormat = GraphicsFormat.R32_SFloat;
            RenderingUtils.ReAllocateIfNeeded(ref colour, colourTarget, FilterMode.Point, TextureWrapMode.Clamp, name: "_ActorDepthTex");
            RenderTextureDescriptor depthTarget = target;
            depthTarget.graphicsFormat = GraphicsFormat.None;
            depthTarget.depthBufferBits = 32;
            RenderingUtils.ReAllocateIfNeeded(ref depth, depthTarget, FilterMode.Point, TextureWrapMode.Clamp, name: "_ActorDepthBuffer");
            ConfigureTarget(colour, depth);
            // "No actor here" is the far plane
            float far = SystemInfo.usesReversedZBuffer ? 0f : 1f;
            ConfigureClear(ClearFlag.All, new Color(far, far, far, far));
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData) {
            CommandBuffer cmd = CommandBufferPool.Get("Actor Depth");
            context.ExecuteCommandBuffer(cmd);
            cmd.Clear();
            DrawingSettings drawing = CreateDrawingSettings(Tag, ref renderingData, SortingCriteria.CommonOpaque);
            var filtering = new FilteringSettings(RenderQueueRange.opaque);
            context.DrawRenderers(renderingData.cullResults, ref drawing, ref filtering);
            cmd.SetGlobalTexture(DepthTexture, colour.nameID);
            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }

        public void Dispose() {
            colour?.Release();
            depth?.Release();
            colour = null;
            depth = null;
        }
    }

    sealed class OutlinePass : ScriptableRenderPass
    {
        public Material material;

        public OutlinePass() {
            renderPassEvent = RenderPassEvent.AfterRenderingOpaques;
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData) {
            if (material == null)
                return;
            CommandBuffer cmd = CommandBufferPool.Get("Actor Outline");
            cmd.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3);
            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }
    }
}
