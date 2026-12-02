using System.Collections.Generic;
using UnityEngine;

// Impact ripple: the note's waveform wrapped around a circle on the floor (a square becomes a
// cog, a saw a sawblade, a sine a soft ripple) that expands and fades. Same shader as the trace.
// Rate-limited per target so a stream of hits rings once in a while instead of piling up.
public class WaveRing : MonoBehaviour
{
    const float Lifetime = 0.32f;
    const float BaseIntensity = 0.4f;
    const float TargetCooldown = 0.15f;

    static readonly Dictionary<int, float> lastRingAt = new Dictionary<int, float>();

    MeshRenderer meshRenderer;
    MaterialPropertyBlock block;
    Mesh mesh;
    float radius;
    float amplitude;
    float intensity;
    float age;

    // target: what was hit (rings on the same target are rate-limited); may be null
    public static WaveRing Spawn(Vector2 position, Object target, TraceStyle style, Color color, float intensity, float radius) {
        Material shared = NoteTrace.SharedMaterial;
        if (shared == null)
            return null;
        if (target != null) {
            int id = target.GetInstanceID();
            if (lastRingAt.TryGetValue(id, out float last) && Time.time - last < TargetCooldown)
                return null;
            if (lastRingAt.Count > 256)
                lastRingAt.Clear();
            lastRingAt[id] = Time.time;
        }

        var go = new GameObject("Wave Ring");
        // Drawn at full resolution over the pixel world (see PixelView)
        go.layer = PixelView.OverlayLayer;
        go.transform.position = new Vector3(position.x, position.y, Ground.ZAt(position) - 0.03f);
        var ring = go.AddComponent<WaveRing>();
        ring.radius = radius;
        ring.amplitude = Mathf.Clamp(radius * 0.12f, 0.04f, 0.09f);
        ring.intensity = BaseIntensity * intensity * NoteTrace.Density;

        // Whole cycles around the ring so the wave closes on itself; the beat would leave a seam
        float circumference = 2f * Mathf.PI * radius;
        style.cyclesPerMetre = Mathf.Clamp(Mathf.Round(style.cyclesPerMetre * circumference * 0.5f), 3f, 10f);
        style.beat = 0f;

        float band = NoteTrace.BandHalfWidth(ring.amplitude);
        float extent = radius + band;
        ring.mesh = Quad(extent);
        go.AddComponent<MeshFilter>().sharedMesh = ring.mesh;
        ring.meshRenderer = go.AddComponent<MeshRenderer>();
        ring.meshRenderer.sharedMaterial = shared;
        ring.meshRenderer.sortingOrder = 2;
        ring.meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.meshRenderer.receiveShadows = false;

        ring.block = new MaterialPropertyBlock();
        NoteTrace.Apply(ring.block, style, color, ring.intensity, ring.amplitude);
        ring.block.SetFloat("_Mode", 1f);
        ring.block.SetFloat("_Dash", 0f);
        ring.block.SetFloat("_Edge", band);
        ring.Animate(0f);
        return ring;
    }

    void Update() {
        age += Time.deltaTime;
        float t = age / Lifetime;
        if (t >= 1f) {
            Destroy(gameObject);
            return;
        }
        Animate(t);
    }

    void Animate(float t) {
        float grow = 1f - (1f - t) * (1f - t);
        block.SetFloat("_Radius", Mathf.Lerp(0.25f, 1f, grow) * radius);
        block.SetFloat("_Amp", amplitude * (1f - 0.5f * t));
        block.SetFloat("_Intensity", intensity * NoteTrace.Phosphor(t));
        meshRenderer.SetPropertyBlock(block);
    }

    void OnDestroy() {
        if (mesh != null)
            Destroy(mesh);
    }

    // Flat square on the ground plane, uv in metres from its centre
    static Mesh Quad(float extent) {
        var mesh = new Mesh { name = "Wave Ring" };
        mesh.SetVertices(new[] {
            new Vector3(-extent, -extent, 0f), new Vector3(extent, -extent, 0f),
            new Vector3(-extent, extent, 0f), new Vector3(extent, extent, 0f),
        });
        mesh.SetUVs(0, new[] {
            new Vector2(-extent, -extent), new Vector2(extent, -extent),
            new Vector2(-extent, extent), new Vector2(extent, extent),
        });
        mesh.SetColors(new[] { Color.white, Color.white, Color.white, Color.white });
        mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}
