using UnityEngine;
using static ActorDraw;
using static Anim;

// The music box: a bare hand-crank movement that drives itself about on its own drum. Two rails
// and a bedplate, the pinned drum between them as its wheel (rubber tyres on the ends), the
// comb's root plate tilted up at the front as a face with its two screws for eyes, the comb's
// teeth running back over the drum, and the crank low on its right side like a little arm.
// About 0.7 m long and 0.45 m tall: low enough that shots pass over it. It has no voice but its
// comb (CompanionVoice), so everything it feels is in how it moves: see Mode.
public class MusicBoxRig : ActorRig
{
    public const float Scale = 1.8f;
    // The drum's rolling radius (metres, scaled)
    public const float WheelRadius = 0.1f * Scale;

    public enum Mode { Off, Idle, Drive, Joy, Fear }

    public struct Pose
    {
        public float roll, crank, pitch, hop, shake, squash, eye;
        public bool awake;
    }

    [System.NonSerialized] public Mode mode;
    // Radians the drum has rolled (the companion adds distance / WheelRadius)
    [System.NonSerialized] public float roll;
    // Turns of the crank wound by hand while it is Off
    [System.NonSerialized] public float wound;
    // Notes it has sung, and seconds since the last one (a little kick on each)
    [System.NonSerialized] public int notes;
    [System.NonSerialized] public float sinceNote = 10f;

    int seed;

    protected override void Awake() {
        base.Awake();
        seed = Random.Range(0, 1000);
    }

    void Update() => sinceNote += Time.deltaTime;

    protected override void Model(ActorDraw d) => Draw(d, PoseNow());

    public Pose PoseNow() {
        float t = Now;
        float kick = 1f - Seg(Step(sinceNote), 0f, 0.17f);
        switch (mode) {
            case Mode.Off:
                return new Pose { awake = false, pitch = 0.1f, squash = 1f, crank = 2.2f + wound * Tau, roll = roll, shake = wound > 0f ? Jitter(t, seed) * 0.006f : 0f };
            case Mode.Drive:
                return new Pose { awake = true, squash = 1f, pitch = -0.1f, roll = roll, crank = roll * 0.5f, hop = Mathf.Abs(Jitter(t, seed)) * 0.012f, eye = notes * 0.785f };
            case Mode.Joy:
                return new Pose { awake = true, squash = 1.12f, pitch = -0.16f * Mathf.Sin(t * 11f), roll = roll, crank = t * 15f, hop = Mathf.Abs(Mathf.Sin(t * 10.5f)) * 0.13f, eye = t * 8f };
            case Mode.Fear:
                return new Pose { awake = true, squash = 0.5f, pitch = 0.16f, roll = roll, crank = 0.6f + Mathf.Sin(t * 31f) * 0.22f, shake = Jitter(t, seed) * 0.022f, eye = 0.785f };
            default: {
                // idle: an occasional look about, a kick on every note it sings
                float blip = Hash(Mathf.FloorToInt(t * 1.4f), seed, 4) < 0.22f ? 0.012f : 0f;
                return new Pose { awake = true, squash = 1f + 0.1f * kick, pitch = -0.05f * kick, roll = roll, crank = Mathf.Floor(t * 2f) * 0.5f + notes * 0.9f, hop = blip + 0.04f * kick, eye = notes * 0.785f };
            }
        }
    }

    public static void Draw(ActorDraw d, in Pose p) {
        const float cz = 0.1f, cv = -0.06f;
        d.Push();
        d.S(Scale);
        d.T(p.shake, 0f, p.hop);
        // it pitches about the drum's axle
        d.T(0f, cv, cz);
        d.RX(p.pitch);
        d.T(0f, -cv, -cz);

        if (d.Part("Frame")) {
            for (int s = -1; s <= 1; s += 2) {
                d.Push(); d.T(s * 0.118f, 0f, 0.07f); d.Box(0.03f, 0.4f, 0.05f, ActorMat.Steel); d.Pop();
            }
            d.Push(); d.T(0f, 0.13f, 0.065f); d.Box(0.21f, 0.14f, 0.04f, ActorMat.Iron); d.Pop();
            d.Push(); d.T(0f, -0.185f, 0.07f); d.Box(0.21f, 0.03f, 0.05f, ActorMat.Iron); d.Pop();
            d.Push(); d.T(0f, 0.15f, 0.024f); d.Box(0.05f, 0.05f, 0.046f, ActorMat.Iron); d.Pop();
            // the crank's bracket and axle, the governor's rod along the other rail
            d.Push(); d.T(0.138f, 0.03f, 0.12f); d.Box(0.02f, 0.07f, 0.07f, ActorMat.Iron); d.Pop();
            d.Tube(V(0.146f, 0.03f, 0.12f), V(0.2f, 0.03f, 0.12f), 0.014f, ActorMat.Steel);
            d.Tube(V(-0.118f, -0.16f, 0.128f), V(-0.118f, 0.03f, 0.128f), 0.012f, ActorMat.Steel);
            // the comb: teeth running back from the face over the drum, long to short
            for (int k = 0; k < 6; k++) {
                float u = -0.08f + k * 0.032f, len = 0.125f - k * 0.011f;
                d.Push(); d.T(u, 0.07f - len / 2f, 0.21f - len * 0.05f); d.Box(0.024f, len, 0.01f, (k & 1) == 1 ? ActorMat.Steel : ActorMat.Ivory); d.Pop();
            }
        }

        // the drum is the wheel: it rolls
        d.Push();
        d.T(0f, cv, cz);
        d.RX(-p.roll);
        if (d.Part("Drum")) {
            d.Tube(V(-0.068f, 0f, 0f), V(0.068f, 0f, 0f), 0.083f, ActorMat.Steel, 3);
            d.Tube(V(-0.096f, 0f, 0f), V(-0.068f, 0f, 0f), 0.1f, ActorMat.Dark, 3);
            d.Tube(V(0.068f, 0f, 0f), V(0.096f, 0f, 0f), 0.1f, ActorMat.Dark, 3);
            d.Tube(V(0.096f, 0f, 0f), V(0.108f, 0f, 0f), 0.03f, ActorMat.Steel, 2);
            // the pins: its tune
            for (int k = 0; k < 18; k++) {
                float an = Hash(k, 1, 201) * Tau, u = -0.056f + Hash(k, 2, 202) * 0.112f;
                d.Push(); d.T(u, Mathf.Cos(an) * 0.084f, Mathf.Sin(an) * 0.084f); d.Ball(0.013f, ActorMat.Brass); d.Pop();
            }
        }
        d.Pop();

        // the face: the comb's root plate tilted up; it flattens when it is afraid
        d.Push();
        d.T(0f, 0.132f, 0.152f);
        d.RX(-0.76f * p.squash);
        if (d.Part("Face")) {
            d.Box(0.2f, 0.178f, 0.03f, ActorMat.Steel);
            d.Push(); d.T(0f, -0.03f, -0.05f); d.Box(0.19f, 0.1f, 0.08f, ActorMat.Iron); d.Pop();
        }
        // two screws for eyes: pale and crossed awake (they turn as it sings), dull and slotted off
        for (int s = -1; s <= 1; s += 2) {
            d.Push();
            d.T(s * 0.048f, 0.004f, 0.016f);
            d.RZ(p.eye * s);
            if (d.Part(s < 0 ? "EyeL" : "EyeR", -1, p.awake)) {
                d.Ellip(0.034f, 0.034f, 0.014f, ActorMat.Ivory);
                d.Push();
                d.T(0f, 0f, 0.012f);
                d.Box(0.05f, 0.013f, 0.007f, ActorMat.Void);
                d.Box(0.013f, 0.05f, 0.007f, ActorMat.Void);
                d.Pop();
            }
            if (d.Part(s < 0 ? "EyeLOff" : "EyeROff", -1, !p.awake)) {
                d.Ellip(0.034f, 0.034f, 0.014f, ActorMat.Iron);
                d.Push();
                d.T(0f, 0f, 0.012f);
                d.Box(0.05f, 0.013f, 0.007f, ActorMat.Void);
                d.Pop();
            }
            d.Pop();
        }
        d.Pop();

        // the crank: a low arm on its right side with a wooden knob
        d.Push();
        d.T(0.19f, 0.03f, 0.12f);
        d.RX(p.crank);
        if (d.Part("Crank")) {
            d.Tube(V(0f, 0f, 0f), V(0f, 0.09f, 0f), 0.013f, ActorMat.Steel);
            d.Tube(V(-0.006f, 0.09f, 0f), V(0.082f, 0.09f, 0f), 0.027f, ActorMat.WoodLight, 3);
        }
        d.Pop();
        d.Pop();
    }
}
