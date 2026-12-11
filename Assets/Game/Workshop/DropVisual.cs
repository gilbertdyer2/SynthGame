using UnityEngine;
using UnityEngine.Rendering;

// The look of a part lying on the ground (DropArt draws it): the body bobs on the music (lowest on
// the beat, 3 px, posed in whole pixels), its shadow shrinks as it rises, a floor ring in the rarity
// colour pulses on each bar's first beat, and rarer parts add a beam (rising from the part's top,
// moving with it), a glint and motes. A new drop hops out before it starts to bob. Without music
// it keeps a fixed 1.33 s bob.
public class DropVisual : MonoBehaviour
{
    const float FallbackBeatMs = 2000f / 3f;
    const float BeamSink = 0.05f;   // beams sit just behind the body, glints just in front
    const int BeamGap = 1;          // screen pixels between the body's top and the beam's foot

    DropLook look;
    Transform body;
    SpriteRenderer shadow, ring, beam, motes, glint;
    Sprite[] shadowFrames, ringFrames, moteFrames, glintFrames;
    Vector2Int bodySize;
    float hop = -1f;

    public DropLook Look => look;
    public Transform Body => body;
    public int BobPose { get; private set; }
    public int RingFrame { get; private set; }
    // Screen height of the body's top above the ground, in metres (for labels)
    public float TopHeight => (bodySize.y + 4f) / PixelView.PixelsPerMetre;

    static float Px => 1f / PixelView.PixelsPerMetre;

    public void Init(DropLook look, bool landing) {
        this.look = look;
        CityKit kit = CityKit.Default;
        bodySize = DropArt.BodySize(look);

        shadowFrames = DropArt.Shadow(kit);
        ringFrames = DropArt.Ring(kit, look);
        ring = GroundSprite("Ring", ringFrames[0], 1);
        shadow = GroundSprite("Shadow", shadowFrames[0], 2);

        Sprite beamSprite = DropArt.Beam(kit, look);
        if (beamSprite != null)
            beam = Upright("Beam", beamSprite, transform, View.CameraForward * BeamSink);
        if (DropArt.HasMotes(look)) {
            moteFrames = DropArt.Motes(kit, look);
            motes = Upright("Motes", moteFrames[0], transform, Vector3.zero);
        }

        var go = new GameObject("Body");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = StretchWorld.SpriteQuad;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = DropArt.BodyMaterial(kit, look);
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        go.transform.rotation = View.UprightRotation;
        go.transform.localScale = new Vector3(bodySize.x * Px, bodySize.y * Px * View.UprightStretch, 1f);
        body = go.transform;

        if (DropArt.HasGlint(look)) {
            glintFrames = DropArt.Glint(kit);
            glint = Upright("Glint", glintFrames[0], transform, Vector3.zero);
            glint.enabled = false;
        }
        hop = landing ? 0f : -1f;
        Pose();
    }

    SpriteRenderer GroundSprite(string name, Sprite sprite, int order) {
        SpriteRenderer r = RuntimeArt.CreateSprite(name, sprite, Color.white, Vector2.one, order, transform);
        r.transform.localPosition = Vector3.zero;
        r.transform.rotation = View.GroundRotation;
        // 1 texel per pixel: ground depth draws at 0.6 of its length
        r.transform.localScale = new Vector3(Px, Px / 0.6f, 1f);
        return r;
    }

    SpriteRenderer Upright(string name, Sprite sprite, Transform parent, Vector3 offset) {
        SpriteRenderer r = RuntimeArt.CreateSprite(name, sprite, Color.white, Vector2.one, 6, parent);
        r.transform.rotation = View.UprightRotation;
        r.transform.localScale = new Vector3(Px, Px * View.UprightStretch, 1f);
        r.transform.position = transform.position + offset;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return r;
    }

    void Update() {
        Pose();
    }

    void Pose() {
        if (body == null)
            return;
        MusicConductor music = MusicConductor.Active;
        bool onMusic = music != null && music.Playing && music.BeatMs > 0f;
        double beatMs = onMusic ? music.BeatMs : FallbackBeatMs;
        double ms = onMusic ? music.TimeMs : Time.time * 1000.0;

        BobPose = DropArt.BobPose(ms, beatMs);
        int rise = DropArt.BobHeights[BobPose];
        if (hop >= 0f) {
            hop += Time.deltaTime;
            rise = Mathf.RoundToInt(HopHeight(hop));
            if (hop > 0.55f)
                hop = -1f;
        }
        Vector3 foot = transform.position + View.ScreenUp((1 + rise) * Px);
        body.position = foot;
        Vector3 crown = foot + View.ScreenUp((bodySize.y + BeamGap) * Px) + View.CameraForward * BeamSink;
        if (beam != null)
            beam.transform.position = crown;
        if (motes != null)
            motes.transform.position = crown;
        shadow.sprite = shadowFrames[Mathf.Clamp(rise, 0, DropArt.ShadowFrames - 1)];

        RingFrame = DropArt.RingFrame(ms, beatMs);
        ring.sprite = ringFrames[RingFrame];

        if (motes != null)
            motes.sprite = moteFrames[(int)(Time.time * 12f) % DropArt.MoteFrames];
        if (glint != null) {
            int g = DropArt.GlintFrame(ms, beatMs);
            glint.enabled = g >= 0;
            if (g >= 0) {
                Vector2 spot = DropArt.GlintSpot(look);
                glint.sprite = glintFrames[g];
                glint.transform.position = foot + (Vector3)(View.ScreenRight2D * (spot.x * Px)) + View.ScreenUp(spot.y * Px) - View.CameraForward * BeamSink;
            }
        }
    }

    // A drop hops out (14 px) and bounces once (4 px) before it bobs, in screen pixels
    public static float HopHeight(float t) {
        if (t < 0.32f) {
            float u = t / 0.32f;
            return 14f * 4f * u * (1f - u);
        }
        if (t < 0.5f) {
            float u = (t - 0.32f) / 0.18f;
            return 4f * 4f * u * (1f - u);
        }
        return 0f;
    }
}
