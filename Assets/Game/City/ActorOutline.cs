using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Two render passes the pixel view adds to its world camera for actor models (CityActor.shader):
//   1. before the opaques, actors alone are drawn into _ActorDepthTex (their "ActorDepth"
//      pass). The actor shader reads it to darken a part where a nearer part overlaps it.
//   2. after the opaques, a full-screen pass turns every pixel that touches an actor but has
//      none on it into the one-pixel dark outline (ActorOutline.shader).
//   3. last, the player wherever the world hides it, as a jade checker (ActorHidden.shader):
//      buildings and walls of the climbing city can stand between you and the camera.
// Both work on the low-resolution target, so the outline is exactly one pixel of the pixel
// grid. Cameras without a pixel view (scene view, headless tests) get neither.
public sealed class ActorOutline
{
    static readonly int DepthTexture = Shader.PropertyToID("_ActorDepthTex");
    static readonly int DepthOn = Shader.PropertyToID("_ActorDepthOn");
    static readonly int OutlineColor = Shader.PropertyToID("_ActorOutlineColor");

    readonly DepthPass depthPass = new DepthPass();
    readonly OutlinePass outlinePass = new OutlinePass();
    readonly HiddenPass hiddenPass = new HiddenPass();
    Material material;
    Material hidden;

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
        if (hidden == null) {
            var shader = Resources.Load<Shader>("SynthGame/ActorHidden");
            if (shader != null)
                hidden = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
        if (hidden != null && hiddenPass.Collect()) {
            hiddenPass.material = hidden;
            renderer.EnqueuePass(hiddenPass);
        }
    }

    public void Dispose() {
        Shader.SetGlobalFloat(DepthOn, 0f);
        depthPass.Dispose();
        foreach (Material m in new[] { material, hidden }) {
            if (m == null) continue;
            if (Application.isPlaying)
                Object.Destroy(m);
            else
                Object.DestroyImmediate(m);
        }
        material = null;
        hidden = null;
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

    sealed class HiddenPass : ScriptableRenderPass
    {
        public Material material;
        readonly System.Collections.Generic.List<Renderer> renderers = new System.Collections.Generic.List<Renderer>();
        PlayerController owner;

        public HiddenPass() {
            renderPassEvent = RenderPassEvent.AfterRenderingOpaques + 1;
        }

        // The player's model parts (none = nothing to draw)
        public bool Collect() {
            PlayerController player = PlayerController.Instance;
            if (player == null || !Application.isPlaying)
                return false;
            if (player != owner || renderers.Count == 0) {
                owner = player;
                renderers.Clear();
                foreach (MeshRenderer r in player.GetComponentsInChildren<MeshRenderer>()) {
                    if (r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == "SynthGame/CityActor")
                        renderers.Add(r);
                }
            }
            return renderers.Count > 0;
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData) {
            if (material == null)
                return;
            CommandBuffer cmd = CommandBufferPool.Get("Player Behind Walls");
            foreach (Renderer r in renderers) {
                if (r != null && r.enabled && r.gameObject.activeInHierarchy)
                    cmd.DrawRenderer(r, material, 0, 0);
            }
            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }
    }
}
