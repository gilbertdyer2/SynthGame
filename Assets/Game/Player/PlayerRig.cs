using UnityEngine;
using static ActorDraw;
using static Anim;

// The player: a small, squat cloaked figure carrying the synth, built from rigid parts like
// the enemies (see ActorRig) so it shares their lighting, outline and stepped posing. It is
// meant to read as a moving cloak more than a person: about 1.05 m tall, no face (the hood
// opens on a dark void), no arms, and a cloak down to the ankles with only the boot tips
// showing. Semi-placeholder: a bell of cloth with a cape flap at the back that lifts with
// speed, a bowed bell-shaped hood, two short legs underneath, and the keyboard slung across
// the front with its jade key strip (jade is the player's colour).
public class PlayerRig : ActorRig
{
    public enum Mode { Idle, Run, Dash, Down }

    public struct Pose
    {
        // Leg swing about the hip (+ forward) and how far the hips sink
        public float legL, legR, drop;
        // Upper body: pitch (- forward) and roll; the hood's own pitch on top
        public float lean, roll, nod;
        // Cape flap swung out behind, radians
        public float cape;
        // Keyboard: 0 slung low .. 1 raised to play; how it rocks with the stride; keys lit
        public float raise, swing;
        public bool lit;
    }

    // What the player is doing; `modeTime` is seconds into Down (the collapse)
    [System.NonSerialized] public Mode mode;
    [System.NonSerialized] public float modeTime;
    // A note is held (or was a moment ago): the keyboard comes up and its keys flicker
    [System.NonSerialized] public bool playing;

    // The boot: an ellipsoid this far below and in front of the hip, with these half sizes
    const float BootZ = 0.25f, BootY = 0.03f, BootLength = 0.085f, BootHeight = 0.045f;
    // The cloak's hem, below the hip: low enough to hide the legs, with the boots under it
    // when standing and their tips showing in a stride
    const float Hem = 0.18f;

    protected override void Model(ActorDraw d) {
        Pose pose;
        switch (mode) {
            case Mode.Run: pose = Run(Now); break;
            case Mode.Dash: pose = Dash(); break;
            case Mode.Down: pose = Down(Step(modeTime)); break;
            default: pose = Idle(Now); break;
        }
        if (playing && mode != Mode.Down) {
            pose.raise = 1f;
            pose.lit = FrameIndex % 2 == 0;
        }
        Draw(d, pose);
    }

    // ---------------------------------------------------------------- poses

    // Breathing: the whole cloak sinks a pixel and comes back, the cape and hood drift
    public static Pose Idle(float t) => new Pose {
        legL = 0.07f, legR = -0.07f, drop = 0.015f + 0.02f * Mathf.Sin(t * 2.4f), roll = 0.03f * Mathf.Sin(t * 1.2f),
        cape = 0.1f + 0.07f * Mathf.Sin(t * 1.7f), nod = 0.05f * Mathf.Sin(t * 1.2f),
    };

    // Three strides a second, so the cycle is four pose frames: pass, left, pass, right.
    // With the legs hidden the run reads from the waddle, the bob and the cape.
    public static Pose Run(float t) {
        float phase = t * 3f * Tau, a = Mathf.Sin(phase) * 0.8f;
        return new Pose {
            legL = a, legR = -a, lean = -0.15f, roll = a * 0.15f, nod = 0.06f,
            cape = 0.4f + 0.14f * Mathf.Cos(phase * 2f), swing = a,
        };
    }

    // One held pose: a low leap, thrown forward with the cape out behind
    public static Pose Dash() => new Pose {
        legL = 0.95f, legR = -0.75f, drop = -0.06f, lean = -0.45f, nod = 0.2f, cape = 0.9f,
    };

    // v = seconds since the fall began: pitches forward onto the ground
    public static Pose Down(float v) {
        float k = Ss(v, 0f, 0.35f);
        return new Pose { legL = -1.25f * k, legR = -1.1f * k, drop = 0.04f * k, lean = -1.45f * k, nod = 0.4f * k, cape = 0.1f };
    }

    // ---------------------------------------------------------------- model

    // How far below the hip a leg swung by `a` reaches (to the lowest point of its boot), so
    // the lower foot stands on the ground whatever the stride
    static float Reach(float a) {
        float c = Mathf.Cos(a), s = Mathf.Sin(a);
        return BootZ * c - BootY * s + Mathf.Sqrt(BootLength * BootLength * s * s + BootHeight * BootHeight * c * c);
    }

    public static void Draw(ActorDraw d, in Pose p) {
        float hipZ = Mathf.Max(Reach(p.legL), Reach(p.legR)) - p.drop;

        // Short legs, almost all of them under the cloak
        for (int i = 0; i < 2; i++) {
            float s = i == 0 ? -1f : 1f;
            d.Push();
            d.T(s * 0.075f, 0f, hipZ);
            d.RX(i == 0 ? p.legL : p.legR);
            if (d.Part(i == 0 ? "LegL" : "LegR")) {
                d.Tube(V(0f, 0f, 0.04f), V(0f, 0f, -0.24f), 0.055f, 0.048f, ActorMat.Dark, 1);
                d.T(0f, BootY, -BootZ);
                d.Ellip(0.058f, BootLength, BootHeight, ActorMat.WoodBrown);
            }
            d.Pop();
        }

        d.Push();
        d.T(0f, 0f, hipZ);
        d.RX(p.lean);
        d.RY(p.roll);

        if (d.Part("Cloak")) {
            d.Tube(new[] { V(0f, 0f, 0.5f), V(0f, 0f, 0.41f), V(0f, -0.01f, 0.12f), V(0f, -0.02f, -Hem) },
                   new[] { 0.07f, 0.14f, 0.21f, 0.27f }, ActorMat.Cloth, 4, 1, true);
            // The cowl: the hood's cloth runs down over where shoulders would be
            d.Tube(V(0f, 0f, 0.5f), V(0f, 0f, 0.36f), 0.1f, 0.19f, ActorMat.ClothDark);
        }

        // The back of the cloak hangs loose and lifts with speed
        d.Push();
        d.T(0f, -0.13f, 0.38f);
        d.RX(-p.cape);
        if (d.Part("Cape")) {
            d.T(0f, -0.05f, -0.28f);
            d.Ellip(0.18f, 0.04f, 0.31f, ActorMat.Cloth);
        }
        d.Pop();

        // The hood is a bell lying on its side, mouth forward and bowed a little; where a face
        // would be there is only the dark inside
        d.Push();
        d.T(0f, 0.02f, 0.57f);
        d.RX(p.nod - 0.1f);
        if (d.Part("Hood")) {
            d.Push();
            d.T(0f, 0.005f, -0.005f);
            d.Ball(0.115f, ActorMat.Void);
            d.Pop();
            d.Push();
            d.T(0f, -0.16f, 0.02f);
            d.RX(-Mathf.PI / 2f);
            d.Bell(0.3f, 0.045f, 0.18f, ActorMat.ClothDark, 0.55f, 0.016f);
            d.Pop();
            d.Tube(new[] { V(0f, -0.13f, 0.03f), V(0f, -0.22f, 0f), V(0f, -0.27f, -0.08f) }, new[] { 0.065f, 0.042f, 0.02f }, ActorMat.ClothDark, 3, 3);
        }
        d.Pop();

        // The keyboard is slung across the front of the cloak, left end high; playing swings
        // it up and level
        float sway = p.swing * 0.03f;
        Vector3 endL = Vector3.Lerp(V(-0.18f, 0.2f, 0.33f), V(-0.22f, 0.27f, 0.33f), p.raise) + V(0f, sway, 0f);
        Vector3 endR = Vector3.Lerp(V(0.22f, 0.26f, 0.12f), V(0.23f, 0.29f, 0.27f), p.raise) - V(0f, sway, 0f);
        d.Push();
        d.Aim(endL, endR, false, V(0f, 1f, 0f));
        d.T(0f, 0f, 0.23f);
        if (d.Part("Synth")) {
            d.Box(0.07f, 0.14f, 0.46f, ActorMat.Iron);
            d.Push();
            d.T(0.04f, 0f, 0f);
            d.Box(0.02f, 0.06f, 0.38f, ActorMat.Jade);
            d.Pop();
        }
        // The whole key strip lights while a note sounds
        d.T(0.045f, 0f, 0f);
        if (d.Part("Keys", show: p.lit))
            d.Box(0.03f, 0.11f, 0.42f, ActorMat.Jade);
        d.Pop();
        d.Pop();
    }
}
