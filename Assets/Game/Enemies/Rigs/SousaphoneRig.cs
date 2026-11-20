using UnityEngine;
using static ActorDraw;
using static Anim;

// E-1 sousaphone stomper: a blank bell for a head, tilted up and forward (its dark inside is
// the face), a belly wrapped in the big coil worn diagonally, two more pipe loops, four chest
// valves, short telescoping slide legs on upturned bell feet, hanging pipe arms with small
// bell hands, and a second, smaller bell on its back leaning away from the head: the air
// blast horn. Green patina, steel ferrules, rivets; the top of the head bell's rim sags very
// slightly, lower on one side, as a faint brow. About 2.1 m tall and 1.7 m wide.
// Ported from docs/enemy-rework/mock/models.js.
public class SousaphoneRig : ActorRig
{
    public enum Mode { Idle, Walk, Stomp, Blast }

    public struct Pose
    {
        public float hip, jump, roll, pitch, nod, armSwing, armUp;
        public float liftL, liftR, fwdL, fwdR;
        public float hornTilt, hornPulse;
        public bool hornGlow;
        public float v0, v1, v2, v3;
    }

    // Stomp: `modeTime` on the mock's timeline (rear up 0..0.72, hop to 1.05, slam, recover).
    // Blast: bow 0..0.72, charge 0.8..2.1, fire at 2.1, stand up 2.7..3.5.
    [System.NonSerialized] public Mode mode;
    [System.NonSerialized] public float modeTime;

    public const float StompRearUp = 0.72f, StompLand = 1.05f;
    public const float BlastFire = 2.1f, BlastEnd = 3.5f;
    // Seconds per pair of steps of the stomp walk (10 frames a step)
    public const float WalkCycle = 1.7f;

    // 0..1 through the current pair of steps; a foot lands at 0 and at 0.5
    public float WalkPhase => Fract(Now / WalkCycle);

    protected override void Model(ActorDraw d) {
        float v = Step(modeTime);
        Pose pose = mode == Mode.Walk ? Walk(Now) : mode == Mode.Stomp ? Stomp(v) : mode == Mode.Blast ? Blast(v, Now) : Idle(Now);
        Draw(d, pose, Stage);
    }

    // ---------------------------------------------------------------- poses

    public static Pose Idle(float t) {
        float b = Mathf.Sin(t * 1.6f);
        int f = Mathf.FloorToInt(t * 2.5f);
        return new Pose {
            hip = b * 0.012f, nod = b * 0.035f, armSwing = b * 0.04f, hornTilt = 0.55f,
            v0 = Hash(f, 0, 3) < 0.25f ? 1f : 0f, v1 = Hash(f, 1, 3) < 0.25f ? 1f : 0f, v2 = Hash(f, 2, 3) < 0.25f ? 1f : 0f, v3 = Hash(f, 3, 3) < 0.25f ? 1f : 0f,
        };
    }

    // Stomp walk: the foot lifts slowly and drops fast, the body rolls away from the lifted
    // foot and squashes on landing
    public static Pose Walk(float t) {
        float ph = Fract(t / WalkCycle);
        float l = ph < 0.5f ? Anim.Stomp(ph / 0.5f) : 0f, r = ph >= 0.5f ? Anim.Stomp((ph - 0.5f) / 0.5f) : 0f;
        float impact = Mathf.Exp(-(ph >= 0.5f ? ph - 0.5f : ph + 0.5f) * WalkCycle * 9f) + Mathf.Exp(-ph * WalkCycle * 9f);
        float press = impact > 0.5f ? 1f : 0f;
        return new Pose {
            liftL = l * 0.3f, liftR = r * 0.3f,
            fwdL = ph < 0.5f ? Mathf.Lerp(-0.16f, 0.16f, Sm(ph / 0.5f)) : Mathf.Lerp(0.16f, -0.16f, (ph - 0.5f) / 0.5f),
            fwdR = ph >= 0.5f ? Mathf.Lerp(-0.16f, 0.16f, Sm((ph - 0.5f) / 0.5f)) : Mathf.Lerp(0.16f, -0.16f, ph / 0.5f),
            roll = (l - r) * 0.11f, hip = -impact * 0.07f, nod = -impact * 0.1f, armSwing = Mathf.Sin(ph * Tau) * 0.28f, hornTilt = 0.55f,
            v0 = press, v1 = press, v2 = press, v3 = press,
        };
    }

    // Stomp attack: rear up with the arms raised, hop, slam, recover
    public static Pose Stomp(float v) {
        float q = Seg(v, StompRearUp, StompLand), impact = v > StompLand ? Mathf.Exp(-(v - StompLand) * 6f) : 0f;
        return new Pose {
            hip = 0.12f * Ss(v, 0f, 0.5f) * (1f - Seg(v, 0.95f, StompLand)) - 0.17f * impact,
            pitch = 0.2f * Ss(v, 0f, 0.55f) * (1f - Seg(v, 0.9f, StompLand)) - 0.16f * impact,
            armUp = 2.1f * Ss(v, 0.1f, 0.6f) * (1f - Ss(v, 0.95f, 1.08f)), jump = 0.32f * 4f * q * (1f - q), nod = -0.2f * impact, hornTilt = 0.55f,
            v0 = 1f, v1 = 1f, v2 = 1f, v3 = 1f,
        };
    }

    // Air blast: it bows forward until the back horn is level with the player, the horn
    // throbs and glows as it charges, fires with a kick, then it stands up slowly
    public static Pose Blast(float v, float t) {
        float bow = (Ss(v, 0f, 0.3f) * 0.45f + Ss(v, 0.4f, 0.72f) * 0.55f) * (1f - Ss(v, 2.7f, BlastEnd));
        float c = Seg(v, 0.8f, BlastFire);
        bool charging = c > 0f && c < 1f, firing = v >= BlastFire && v < 2.5f;
        float kick = v > BlastFire ? Mathf.Exp(-(v - BlastFire) * 7f) : 0f;
        int f = Frame(t);
        return new Pose {
            pitch = -1.1f * bow + 0.14f * kick + (charging ? Jitter(t, 3) * 0.03f : 0f), hip = -0.08f * bow,
            armUp = 1.05f * Ss(v, 0.1f, 0.6f) * (1f - Ss(v, 2.7f, 3.4f)),
            hornTilt = 0.55f - 0.9f * Ss(v, 0.5f, 0.8f) * (1f - Ss(v, 2.6f, 3.2f)),
            hornPulse = charging ? (0.04f + 0.14f * c) * (f % 2 != 0 ? 1f : 0.35f) : firing ? 0.3f * kick : 0f,
            hornGlow = c > 0.15f && v < 2.3f, nod = 0.1f * bow,
            v0 = charging ? f % 2 : 0f, v1 = charging ? (f + 1) % 2 : 0f, v2 = charging ? f % 2 : 0f, v3 = charging ? (f + 1) % 2 : 0f,
        };
    }

    // ---------------------------------------------------------------- model

    // The head bell's rim sags a little at the top, lower on one side: a faint brow
    static Vector2 Brow(float c, float sn, float s) {
        float top = Mathf.Max(0f, -sn), w = top * top * s * s * s * (1f + 0.45f * c);
        return new Vector2(1f - 0.12f * w, 0.075f * w);
    }

    // A steel sleeve round a pipe loop of radius R, at angle a
    static void Ferrule(ActorDraw d, float R, float a, float r) {
        d.Push();
        d.RZ(a);
        d.T(R, 0f, 0f);
        d.RX(Mathf.PI / 2f);
        d.Ring(r, r * 0.2f, ActorMat.Steel);
        d.Pop();
    }

    public static void Draw(ActorDraw d, in Pose p, int stage) {
        float hz = 0.6f + p.hip;
        d.Push();
        d.T(0f, 0f, p.jump);

        // Legs: an upturned bell foot, a steel inner slide and a brass outer one that telescope
        for (int i = 0; i < 2; i++) {
            float s = i == 0 ? -1f : 1f;
            bool left = i == 0;
            Vector3 foot = V(s * 0.5f, left ? p.fwdL : p.fwdR, left ? p.liftL : p.liftR);
            Vector3 hip = V(s * 0.38f, 0f, hz + 0.14f), ankle = foot + V(0f, 0f, 0.27f), mid = Vector3.Lerp(ankle, hip, 0.55f);

            d.Push();
            d.T(foot);
            if (d.Part(left ? "FootL" : "FootR")) {
                d.Push();
                d.T(0f, 0f, 0.3f);
                d.RX(Mathf.PI);
                d.Bell(0.3f, 0.13f, 0.31f, ActorMat.BrassDarkPatina, 2.1f);
                d.Pop();
                d.T(0f, 0f, 0.32f);
                d.Ring(0.14f, 0.024f, ActorMat.BrassDark);
            }
            d.Pop();

            d.Push();
            d.Aim(hip, ankle);
            if (d.Part(left ? "LegInnerL" : "LegInnerR"))
                d.Tube(V(0f, 0f, 0f), V(0f, 0f, 1f), 0.075f, ActorMat.Steel);
            d.Pop();

            d.Push();
            d.Aim(ankle, mid);
            if (d.Part(left ? "LegOuterL" : "LegOuterR"))
                d.Tube(V(0f, 0f, 0f), V(0f, 0f, 1f), 0.135f, ActorMat.BrassPatina, 2);
            d.Pop();

            d.Push();
            d.T(mid);
            if (d.Part(left ? "LegBandL" : "LegBandR"))
                d.Ring(0.138f, 0.026f, ActorMat.Steel);
            d.Pop();
        }

        d.Push();
        d.T(0f, 0f, hz);
        d.RY(p.roll);
        d.RX(p.pitch);

        if (d.Part("Body")) {
            d.Push();
            d.T(0f, 0f, 0.34f);
            d.Ellip(0.55f, 0.46f, 0.4f, ActorMat.BrassDarkPatina);
            d.Pop();
            for (int k = 0; k < 10; k++) {
                float a = k * Tau / 10f + 0.2f;
                d.Push();
                d.T(Mathf.Cos(a) * 0.555f, Mathf.Sin(a) * 0.465f, 0.345f);
                d.Ball(0.03f, ActorMat.Steel);
                d.Pop();
            }
            // Two pipe loops round the belly
            d.Push();
            d.T(0f, 0f, 0.2f);
            d.Ring(0.6f, 0.085f, ActorMat.BrassPatina);
            for (int k = 0; k < 5; k++)
                Ferrule(d, 0.6f, k * Tau / 5f + 0.5f, 0.094f);
            d.Pop();
            d.Push();
            d.T(0f, 0.02f, 0.48f);
            d.RX(0.12f);
            d.Ring(0.55f, 0.075f, ActorMat.BrassPatina);
            for (int k = 0; k < 4; k++)
                Ferrule(d, 0.55f, k * Tau / 4f + 1.1f, 0.084f);
            d.Pop();
            // Chest valves (the fourth is a part of its own: it comes off at stage 1)
            for (int i = 0; i < 3; i++)
                ChestValve(d, i);
            d.Tube(V(-0.3f, 0.5f, 0.38f), V(0.3f, 0.5f, 0.38f), 0.028f, ActorMat.BrassDark);
            // The back horn's neck, stowed leaning back clear of the gooseneck
            d.Tube(new[] { V(0f, -0.36f, 0.38f), V(0f, -0.58f, 0.44f), V(0f, -0.66f, 0.62f) }, 0.09f, ActorMat.BrassDarkPatina, 4);
            // Gooseneck up to the head
            d.Tube(new[] { V(0f, -0.28f, 0.6f), V(0f, -0.36f, 0.88f), V(0f, -0.26f, 1.08f), V(0f, -0.1f, 1.14f) }, 0.12f, ActorMat.BrassPatina, 6);
        }
        for (int i = 0; i < 3; i++) {
            d.Push();
            d.T(-0.24f + i * 0.16f, 0.5f, 0.2f);
            ActorParts.ValvePiston(d, "Piston", i, 0.055f, 0.3f, i == 0 ? p.v0 : i == 1 ? p.v1 : p.v2);
            d.Pop();
        }
        if (d.Part("Valve3", -1, stage < 1, true))
            ChestValve(d, 3);
        d.Push();
        d.T(-0.24f + 3 * 0.16f, 0.5f, 0.2f);
        ActorParts.ValvePiston(d, "Piston", 3, 0.055f, 0.3f, p.v3, stage < 1, true);
        d.Pop();

        // The big coil worn diagonally; at stage 2 it snaps open
        d.Push();
        d.T(0f, -0.06f, 0.62f);
        d.RY(0.42f);
        d.RX(0.2f);
        if (d.Part("Coil", -1, stage < 2)) {
            d.Ring(0.74f, 0.115f, ActorMat.BrassPatina);
            foreach (float a in new[] { 0.2f, 1.5f, 2.6f, 3.7f, 4.7f })
                Ferrule(d, 0.74f, a, 0.126f);
        }
        if (d.Part("CoilOpen", -1, stage >= 2)) {
            d.Arc(0.74f, 0.115f, 1f, 4.9f, ActorMat.BrassPatina, 3);
            foreach (float a in new[] { 1.5f, 2.6f, 3.7f, 4.7f })
                Ferrule(d, 0.74f, a, 0.126f);
        }
        d.Pop();

        // Hanging pipe arms with small bell hands (the left hand comes off at stage 1)
        for (int side = -1; side <= 1; side += 2) {
            float s = side;
            d.Push();
            d.T(s * 0.8f, 0f, 0.72f);
            d.RX(p.armSwing * s + p.armUp);
            if (d.Part(side < 0 ? "ArmL" : "ArmR")) {
                d.Ball(0.16f, ActorMat.BrassDarkPatina);
                d.Tube(V(0f, 0f, 0f), V(s * 0.06f, 0f, -0.42f), 0.095f, ActorMat.BrassPatina);
                d.Push();
                d.T(s * 0.03f, 0f, -0.21f);
                d.Ring(0.1f, 0.022f, ActorMat.Steel);
                d.Pop();
                d.Tube(new[] { V(s * 0.02f, -0.1f, -0.06f), V(s * 0.05f, -0.14f, -0.22f), V(s * 0.06f, -0.09f, -0.38f) }, 0.028f, ActorMat.BrassDark, 3);
                if (side > 0)
                    Hand(d, s);
            }
            if (side < 0 && d.Part("HandL", -1, stage < 1, true))
                Hand(d, s);
            d.Pop();
        }

        // The back horn: swings level with the target for the air blast and throbs as it charges
        d.Push();
        d.T(0f, -0.66f, 0.62f);
        d.RX(p.hornTilt);
        d.S(1f + p.hornPulse);
        if (d.Part("Horn")) {
            d.Push();
            d.T(0f, 0f, 0.03f);
            d.Ring(0.098f, 0.024f, ActorMat.Steel);
            d.Pop();
            d.Bell(0.36f, 0.09f, 0.29f, ActorMat.BrassDarkPatina, 2.2f);
        }
        if (d.Part("HornGlow", -1, p.hornGlow)) {
            d.Push();
            d.T(0f, 0f, 0.17f);
            d.Disc(0.15f, ActorMat.Eye);
            d.Pop();
        }
        d.Pop();

        // The blank bell head; knocked askew at stage 2
        d.Push();
        d.T(0f, -0.1f, 1.14f);
        if (stage >= 2)
            d.RY(0.3f);
        d.RX(-(Mathf.PI / 2f - (0.5f + p.nod)));
        if (d.Part("Head")) {
            d.Push();
            d.T(0f, 0f, 0.02f);
            d.Ring(0.128f, 0.026f, ActorMat.Steel);
            d.Pop();
            d.Bell(0.5f, 0.12f, 0.56f, ActorMat.BrassPatina, 2.3f, 0.034f, Brow);
            d.Push();
            d.T(0f, 0f, 0.1f);
            d.Disc(0.15f, ActorMat.Void);
            d.Pop();
        }
        d.Pop();

        d.Pop();
        d.Pop();
    }

    static void ChestValve(ActorDraw d, int i) {
        float x = -0.24f + i * 0.16f;
        d.Push();
        d.T(x, 0.5f, 0.2f);
        ActorParts.ValveCasing(d, 0.055f, 0.3f, ActorMat.Brass);
        d.Pop();
        d.Tube(new[] { V(x - 0.03f, 0.53f, 0.22f), V(x - 0.03f, 0.61f, 0.1f), V(x - 0.03f, 0.61f, -0.04f), V(x - 0.03f, 0.5f, -0.1f) }, 0.026f, ActorMat.BrassDark, 4);
    }

    static void Hand(ActorDraw d, float s) {
        d.Push();
        d.T(s * 0.06f, 0f, -0.42f);
        d.RX(Mathf.PI);
        d.Bell(0.27f, 0.09f, 0.21f, ActorMat.BrassPatina, 2f);
        d.Pop();
    }
}
