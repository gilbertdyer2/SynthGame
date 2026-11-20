using UnityEngine;

// The small curve vocabulary the enemy pose functions are written in (the concept mock's):
// clamped segments, smoothsteps, a per-frame jitter and a stomp curve.
public static class Anim
{
    public const float Tau = Mathf.PI * 2f;

    // 0 before a, 1 after b, linear between
    public static float Seg(float t, float a, float b) => Mathf.Clamp01((t - a) / (b - a));

    public static float Sm(float x) => x * x * (3f - 2f * x);

    // Seg with eased ends
    public static float Ss(float t, float a, float b) => Sm(Seg(t, a, b));

    public static int Frame(float t) => Mathf.FloorToInt(t * ActorRig.FrameRate + 1e-3f);

    // The lookbook's hash, 0..1
    public static float Hash(int a, int b, int c) => CityKit.Hash(a, b, c);

    // A new value in -0.5..0.5 every frame
    public static float Jitter(float t, int seed) => Hash(Frame(t), seed, 7) - 0.5f;

    // A foot lifted slowly and dropped fast: up over the first 72 % of the step
    public static float Stomp(float u) => u < 0.72f ? Mathf.Sin(u / 0.72f * Mathf.PI * 0.5f) : 1f - Mathf.Pow((u - 0.72f) / 0.28f, 2f);

    // x rounded up to n equal steps (ratchets, snapping turrets)
    public static float Stepped(float x, int n) => Mathf.Min(1f, Mathf.Ceil(x * n - 1e-4f) / n);

    public static float Fract(float x) => x - Mathf.Floor(x);
}

// Pieces several instruments share
public static class ActorParts
{
    // A piston valve along +z from the current origin: the casing. Emit inside the owning part.
    public static void ValveCasing(ActorDraw d, float r, float h, ActorMat body) =>
        d.Tube(ActorDraw.V(0f, 0f, 0f), ActorDraw.V(0f, 0f, h), r, body, 3);

    // Its stem and pearl button, a part of their own that sinks into the casing as `press`
    // goes from 0 (up) to 1
    public static void ValvePiston(ActorDraw d, string name, int n, float r, float h, float press, bool show = true, bool drop = false) {
        d.Push();
        d.T(0f, 0f, -r * 1.5f * press);
        if (d.Part(name, n, show, drop)) {
            float top = h + r * 1.9f;
            d.Tube(ActorDraw.V(0f, 0f, h - r * 1.2f), ActorDraw.V(0f, 0f, top), r * 0.32f, ActorMat.Steel);
            d.Push();
            d.T(0f, 0f, top);
            d.Ellip(r * 0.8f, r * 0.8f, Mathf.Max(r * 0.35f, ActorDraw.MinRadius * 0.8f), ActorMat.Ivory);
            d.Pop();
        }
        d.Pop();
    }
}
