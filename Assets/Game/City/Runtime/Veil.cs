using UnityEngine;
using UnityEngine.Rendering;

// A grief veil: a red curtain of light across one of a room's openings that seals it while the
// room's fight lasts (the generated city's replacement for exit doors). Raised, it is a solid
// obstacle for everything that walks and shoots; lowered, it fades away and lets you through.
public class Veil : MonoBehaviour
{
    const float Height = 2.6f;
    static readonly Color Red = new Color(0.886f, 0.314f, 0.298f);    // wr1, the warning red
    static Texture2D streaks;
    static Material material;

    BoxCollider2D blocker;
    MeshRenderer curtain;
    LineRenderer sill;
    MaterialPropertyBlock block;
    Mesh mesh;
    float amount;
    float length;

    public bool Raised { get; private set; }
    // The seal itself (a wave walking in passes through it)
    public Collider2D Blocker => blocker;

    // A veil across the opening from a to b (ground points) on a floor `height` metres up
    public static Veil Create(Transform parent, Vector2 a, Vector2 b, float height) {
        var go = new GameObject("Veil");
        go.transform.SetParent(parent, false);
        Vector2 mid = (a + b) * 0.5f, along = b - a;
        float len = along.magnitude;
        go.transform.position = new Vector3(mid.x, mid.y, 0f);
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg);
        var veil = go.AddComponent<Veil>();
        veil.length = len;
        veil.blocker = go.AddComponent<BoxCollider2D>();
        veil.blocker.size = new Vector2(len + 0.2f, 0.4f);
        veil.blocker.enabled = false;

        // The curtain: an upright quad along the opening, standing on the floor
        var quad = new GameObject("Curtain");
        quad.transform.SetParent(go.transform, false);
        quad.transform.localPosition = new Vector3(0f, 0f, -height);
        quad.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        veil.mesh = CurtainMesh(len);
        quad.AddComponent<MeshFilter>().sharedMesh = veil.mesh;
        veil.curtain = quad.AddComponent<MeshRenderer>();
        veil.curtain.sharedMaterial = Material;
        veil.curtain.shadowCastingMode = ShadowCastingMode.Off;
        veil.curtain.receiveShadows = false;
        veil.block = new MaterialPropertyBlock();

        // A glowing sill on the floor so the seal reads from any side
        veil.sill = RuntimeArt.CreateLine("Sill", Red, 0.08f, 6, go.transform);
        veil.sill.sharedMaterial = RuntimeArt.SceneryMaterial;
        veil.sill.useWorldSpace = false;
        veil.sill.positionCount = 2;
        veil.sill.SetPosition(0, new Vector3(-len * 0.5f, 0f, -height - 0.02f));
        veil.sill.SetPosition(1, new Vector3(len * 0.5f, 0f, -height - 0.02f));
        veil.Apply();
        return veil;
    }

    public void Raise(bool up) {
        Raised = up;
        blocker.enabled = up;
    }

    void Update() {
        float target = Raised ? 1f : 0f;
        if (Mathf.Approximately(amount, target) && !Raised)
            return;
        amount = Mathf.MoveTowards(amount, target, Time.deltaTime * (Raised ? 3f : 1.6f));
        Apply();
    }

    void Apply() {
        bool show = amount > 0.001f;
        curtain.enabled = show;
        sill.enabled = show;
        if (!show)
            return;
        float flicker = 0.85f + 0.15f * Mathf.Sin(Time.time * 7.3f + transform.position.x);
        Color c = Red;
        c.a = amount * 0.72f * flicker;
        block.SetColor("_Color", c);
        curtain.SetPropertyBlock(block);
        // the streaks drift: scroll the curtain's texture (the material's tiling offset is shared by every veil)
        float u = Mathf.Max(1f, length / 1.2f), su = Time.time * 0.11f, sv = -Time.time * 0.35f;
        uvs[0] = new Vector2(su, sv); uvs[1] = new Vector2(su + u, sv); uvs[2] = new Vector2(su + u, sv + 1f); uvs[3] = new Vector2(su, sv + 1f);
        mesh.SetUVs(0, uvs);
        Color s = Red;
        s.a = amount;
        sill.startColor = s;
        sill.endColor = s;
    }

    readonly Vector2[] uvs = new Vector2[4];

    void OnDestroy() {
        if (mesh != null)
            Destroy(mesh);
    }

    static Mesh CurtainMesh(float len) {
        // Quad in the model's XY: x along the opening, y up (rotated upright by its transform)
        var mesh = new Mesh { name = "Veil", hideFlags = HideFlags.HideAndDontSave };
        float h = len * 0.5f;
        mesh.SetVertices(new[] { new Vector3(-h, 0f, 0f), new Vector3(h, 0f, 0f), new Vector3(h, Height, 0f), new Vector3(-h, Height, 0f) });
        mesh.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
        mesh.SetColors(new[] { Color.white, Color.white, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0f) });
        mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 }, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    static Material Material {
        get {
            if (material == null) {
                // Leans with the doorway it fills (DepthLean); Sprites/Default if that shader is missing
                Shader shader = Resources.Load<Shader>("SynthGame/LeanSprite");
                if (shader == null || !shader.isSupported)
                    shader = Shader.Find("Sprites/Default");
                material = new Material(shader) { name = "Veil", hideFlags = HideFlags.HideAndDontSave };
                material.mainTexture = Streaks;
            }
            return material;
        }
    }

    // Vertical streaks of light, brighter at the foot
    static Texture2D Streaks {
        get {
            if (streaks == null) {
                const int w = 32, h = 32;
                streaks = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
                for (int x = 0; x < w; x++) {
                    float column = 0.35f + 0.65f * CityKit.Hash(x, 3, 11);
                    for (int y = 0; y < h; y++) {
                        float a = column * (0.55f + 0.45f * CityKit.Hash(x, y / 3, 7));
                        streaks.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                streaks.Apply();
            }
            return streaks;
        }
    }
}
