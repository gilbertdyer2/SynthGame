using System.Collections.Generic;
using UnityEngine;

// The oscilloscope trace a note draws behind itself: a flat ribbon at shot height that the
// WaveTrace shader fills with the patch's waveform. Each point glows for the patch's
// persistence and decays like phosphor, so the trace outlives the note briefly. Kept faint,
// and dimmed further when many traces are alive so multishot doesn't wash out the screen.
public class NoteTrace : MonoBehaviour
{
    struct Point
    {
        public Vector2 position;
        public float z;
        public float distance;
        public float time;
    }

    const float PointSpacing = 0.24f;
    const float GlowMargin = 0.22f;
    const float BaseIntensity = 0.55f;

    static Shader shader;
    static Material material;
    static int alive;

    readonly List<Point> points = new List<Point>();
    readonly List<Vector3> vertices = new List<Vector3>();
    readonly List<Vector2> uvs = new List<Vector2>();
    readonly List<Color> colors = new List<Color>();
    readonly List<int> indices = new List<int>();
    Mesh mesh;
    float halfWidth;
    float persistence;
    float travelled;
    bool released;

    public static int Alive => alive;

    // Null when the shader isn't available (callers fall back to a plain trail)
    public static Material SharedMaterial {
        get {
            if (material == null) {
                if (shader == null)
                    shader = Resources.Load<Shader>("SynthGame/WaveTrace");
                if (shader == null || !shader.isSupported)
                    return null;
                material = new Material(shader) { name = "WaveTrace (shared)" };
            }
            return material;
        }
    }

    // Overlapping traces share the glow: fewer than ~6 at full strength, then fade toward 40%
    public static float Density => Mathf.Clamp(Mathf.Sqrt(6f / Mathf.Max(1, alive)), 0.4f, 1f);

    public static NoteTrace Create(Vector2 start, TraceStyle style, float amplitude, Color color, float intensity, bool dashed) {
        Material shared = SharedMaterial;
        if (shared == null)
            return null;

        var go = new GameObject("Note Trace");
        // Drawn at full resolution over the pixel world (see PixelView)
        go.layer = PixelView.OverlayLayer;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = shared;
        renderer.sortingOrder = View.ActorOrder - 1;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var block = new MaterialPropertyBlock();
        Apply(block, style, color, BaseIntensity * intensity, amplitude);
        block.SetFloat("_Mode", 0f);
        block.SetFloat("_Dash", dashed ? 1f : 0f);

        var trace = go.AddComponent<NoteTrace>();
        trace.mesh = new Mesh { name = "Note Trace" };
        trace.mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = trace.mesh;
        trace.halfWidth = BandHalfWidth(amplitude);
        block.SetFloat("_Edge", trace.halfWidth);
        renderer.SetPropertyBlock(block);
        trace.persistence = Mathf.Max(0.05f, style.persistence);
        trace.Feed(start);
        return trace;
    }

    // How far either side of the centre line a trace of this amplitude (plus its glow) reaches
    public static float BandHalfWidth(float amplitude) => amplitude * 1.25f + GlowMargin;

    // Shader parameters shared by trails and rings
    public static void Apply(MaterialPropertyBlock block, TraceStyle style, Color color, float intensity, float amplitude) {
        block.SetColor("_Color", new Color(color.r, color.g, color.b, 1f));
        block.SetFloat("_Intensity", intensity);
        block.SetFloat("_Wave1", (int)style.osc1);
        block.SetFloat("_Wave2", (int)style.osc2);
        block.SetFloat("_PulseWidth", style.pulseWidth);
        block.SetFloat("_Cycles", style.cyclesPerMetre);
        block.SetFloat("_Beat", style.beat);
        block.SetFloat("_Sharpness", style.sharpness);
        block.SetFloat("_Drive", style.drive);
        block.SetFloat("_Jitter", style.jitter);
        block.SetFloat("_Amp", amplitude);
        block.SetFloat("_Seed", Random.value * 100f);
    }

    // The note's current ground position; extends the trace
    public void Feed(Vector2 position, float z = float.NaN) {
        if (released)
            return;
        var head = new Point { position = position, time = Time.time, z = float.IsNaN(z) ? View.Lift(position, View.ShotHeight).z : z };
        int count = points.Count;
        if (count == 0) {
            points.Add(head);
            return;
        }
        Point last = points[count - 1];
        travelled = last.distance + Vector2.Distance(last.position, position);
        head.distance = travelled;
        // Keep a fixed point every PointSpacing; the newest point follows the head
        if (count < 2 || Vector2.Distance(points[count - 2].position, position) >= PointSpacing)
            points.Add(head);
        else
            points[count - 1] = head;
    }

    // The note is gone: stop extending and let the trace fade out
    public void Release() {
        released = true;
    }

    void OnEnable() => alive++;
    void OnDisable() => alive--;

    void OnDestroy() {
        if (mesh != null)
            Destroy(mesh);
    }

    void LateUpdate() {
        float now = Time.time;
        int expired = 0;
        while (expired < points.Count - 1 && now - points[expired].time > persistence)
            expired++;
        if (expired > 0)
            points.RemoveRange(0, expired);

        if (released && (points.Count == 0 || now - points[points.Count - 1].time > persistence)) {
            Destroy(gameObject);
            return;
        }
        Rebuild(now);
    }

    void Rebuild(float now) {
        vertices.Clear();
        uvs.Clear();
        colors.Clear();
        indices.Clear();
        mesh.Clear();
        int count = points.Count;
        if (count < 2)
            return;

        float density = Density;
        for (int i = 0; i < count; i++) {
            Point p = points[i];
            float z = p.z;
            Vector2 tangent = points[Mathf.Min(i + 1, count - 1)].position - points[Mathf.Max(i - 1, 0)].position;
            tangent = tangent.sqrMagnitude > 1e-8f ? tangent.normalized : Vector2.right;
            Vector2 side = new Vector2(-tangent.y, tangent.x) * halfWidth;

            // Fade in from the muzzle and out just behind the head so overlapping traces don't seam
            float ends = Mathf.SmoothStep(0f, 1f, p.distance / 0.35f)
                       * Mathf.SmoothStep(0f, 1f, (travelled - p.distance) / 0.1f + 0.15f);
            float alpha = Phosphor((now - p.time) / persistence) * density * ends;
            var color = new Color(1f, 1f, 1f, alpha);

            vertices.Add(new Vector3(p.position.x - side.x, p.position.y - side.y, z));
            vertices.Add(new Vector3(p.position.x + side.x, p.position.y + side.y, z));
            uvs.Add(new Vector2(p.distance, -halfWidth));
            uvs.Add(new Vector2(p.distance, halfWidth));
            colors.Add(color);
            colors.Add(color);

            if (i > 0) {
                int b = i * 2;
                indices.Add(b - 2); indices.Add(b - 1); indices.Add(b);
                indices.Add(b - 1); indices.Add(b + 1); indices.Add(b);
            }
        }
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateBounds();
    }

    // Fast initial drop, then a long dim tail, like a scope's phosphor
    public static float Phosphor(float t) {
        if (t >= 1f)
            return 0f;
        t = Mathf.Max(0f, t);
        float tail = 1f - t;
        return 0.55f * Mathf.Exp(-t * 6f) + 0.45f * tail * tail;
    }
}
