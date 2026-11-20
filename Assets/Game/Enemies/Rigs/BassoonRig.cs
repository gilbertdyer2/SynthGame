using UnityEngine;
using static ActorDraw;
using static Anim;

// E-4 bassoon shooter: a bassoon body with steel bands and an ivory bell ring, the mouth tube
// pointing forward at chest height with the bocal curling under it, four tone holes in a line
// above the mouth (they light rose one by one as the charge meter), on two clarinet legs with
// a knee at the middle joint and bells for feet. 2.2 m tall and thin; springy but stiff.
// Ported from docs/enemy-rework/mock/models.js.
public class BassoonRig : ActorRig
{
    public enum Mode { Idle, Move, Shoot }

    public struct Pose
    {
        public float crouch, hop, lean, roll, mouthPulse;
        public float liftL, liftR, fwdL, fwdR;
        public int lit;
    }

    // `modeTime` in Shoot: seconds on the mock's timeline (inhale 0..1.1, fire at 1.1, recoil hop after)
    [System.NonSerialized] public Mode mode;
    [System.NonSerialized] public float modeTime;

    // Height of the mouth tube above the ground at rest (where shots leave from)
    public const float MouthHeight = 1.7f;

    protected override void Model(ActorDraw d) {
        Pose pose = mode == Mode.Move ? Move(Now) : mode == Mode.Shoot ? Shoot(Step(modeTime)) : Idle(Now);
        Draw(d, pose, Stage);
    }

    // ---------------------------------------------------------------- poses

    public static Pose Idle(float t) => new Pose {
        crouch = 0.05f + Mathf.Sin(t * 4f) * 0.03f, lean = Mathf.Sin(t * 2f) * 0.04f, roll = Mathf.Sin(t * 1.3f) * 0.03f,
    };

    // Springy hops: the body stays stiff and the knees bounce
    public static Pose Move(float t) {
        float ph = Fract(t / 0.62f), hop = Mathf.Abs(Mathf.Sin(ph * Tau));
        float l = ph < 0.5f ? Mathf.Sin(ph * Tau) : 0f, r = ph >= 0.5f ? Mathf.Sin((ph - 0.5f) * Tau) : 0f;
        return new Pose {
            crouch = 0.16f * (1f - hop), hop = 0.07f * hop, liftL = l * 0.16f, liftR = r * 0.16f,
            fwdL = ph < 0.5f ? Mathf.Lerp(-0.14f, 0.14f, ph * 2f) : Mathf.Lerp(0.14f, -0.14f, ph * 2f - 1f),
            fwdR = ph >= 0.5f ? Mathf.Lerp(-0.14f, 0.14f, ph * 2f - 1f) : Mathf.Lerp(0.14f, -0.14f, ph * 2f),
            lean = -0.1f + 0.06f * hop, roll = (l - r) * 0.06f,
        };
    }

    // Inhale for 13 frames (crouch, lean back, tone holes light up), fire, recoil hop
    public static Pose Shoot(float v) {
        float c = Ss(v, 0f, 0.5f) * (1f - Seg(v, 1.1f, 1.16f));
        float snap = v >= 1.1f ? Mathf.Exp(-(v - 1.1f) * 5f) : 0f, q = Seg(v, 1.1f, 1.45f);
        return new Pose {
            crouch = 0.3f * c, lean = 0.28f * Ss(v, 0f, 0.6f) * (1f - Seg(v, 1.1f, 1.16f)) - 0.3f * snap,
            lit = v < 1.25f ? Mathf.FloorToInt(Seg(v, 0.15f, 1f) * 4.99f) : 0, hop = 0.24f * 4f * q * (1f - q),
            mouthPulse = v < 1.1f ? 0.12f * Seg(v, 0.5f, 1.1f) * (Frame(v) % 2) : 0.25f * snap,
        };
    }

    // ---------------------------------------------------------------- model

    public static void Draw(ActorDraw d, in Pose p, int stage) {
        float hipZ = 0.84f - p.crouch + p.hop;
        for (int i = 0; i < 2; i++) {
            float s = i == 0 ? -1f : 1f;
            float lift = (i == 0 ? p.liftL : p.liftR) + p.hop, fwd = i == 0 ? p.fwdL : p.fwdR;
            Vector3 hip = V(s * 0.07f, 0f, hipZ);
            Vector3 knee = Ik2(hip, V(s * 0.2f, fwd, lift + 0.1f), 0.32f, 0.5f, V(s, 0.25f, 0.3f), out Vector3 foot);

            d.Push();
            d.Aim(hip, knee, false);
            if (d.Part(i == 0 ? "ThighL" : "ThighR"))
                d.Tube(V(0f, 0f, 0f), V(0f, 0f, 0.32f), 0.014f, 0.038f, ActorMat.Ebony);
            d.Pop();

            // Clarinet: knee joint, shin with the middle ferrule
            d.Push();
            d.Aim(knee, foot, false);
            if (d.Part(i == 0 ? "ShinL" : "ShinR")) {
                d.Ball(0.045f, ActorMat.Steel);
                d.Tube(V(0f, 0f, 0f), V(0f, 0f, 0.5f), 0.04f, ActorMat.Ebony);
                d.Push();
                d.T(0f, 0f, 0.25f);
                d.Ball(0.047f, ActorMat.Steel);
                d.Pop();
            }
            d.Pop();

            d.Push();
            d.T(foot);
            if (d.Part(i == 0 ? "FootL" : "FootR")) {
                d.RX(Mathf.PI);
                d.Bell(0.1f, 0.04f, 0.095f, ActorMat.Ebony, 1.8f, 0.012f);
            }
            d.Pop();
        }

        d.Push();
        d.T(0f, 0f, hipZ);
        d.RX(p.lean);
        d.RY(p.roll);
        const float topZ = 1.2f;
        if (d.Part("Body")) {
            // Boot joint, long joint, bands
            d.Tube(V(0f, 0f, -0.03f), V(0f, 0f, 0.26f), 0.105f, ActorMat.WoodRed, 1);
            d.Ring(0.105f, 0.018f, ActorMat.Steel);
            d.Tube(V(0f, 0f, 0.2f), V(0f, 0f, topZ), 0.08f, ActorMat.WoodRed, 2);
            foreach (float z in new[] { 0.27f, 0.62f, 1f }) {
                d.Push();
                d.T(0f, 0f, z);
                d.Ring(0.083f, 0.014f, ActorMat.Steel);
                d.Pop();
            }
            // The face plate and the unlit tone holes
            d.Push();
            d.T(0f, 0.074f, 1.07f);
            d.Box(0.07f, 0.02f, 0.26f, ActorMat.Steel);
            d.Pop();
            for (int i = 0; i < 4; i++) {
                d.Push();
                d.T(0f, 0.082f, 0.98f + i * 0.06f);
                d.Ball(0.026f, ActorMat.Dark);
                d.Pop();
            }
        }
        if (d.Part("WingJoint", -1, stage < 2, true))
            d.Tube(V(0f, -0.1f, 0.22f), V(0f, -0.1f, 0.86f), 0.052f, ActorMat.WoodLight, 2);
        if (d.Part("BellJoint", -1, stage < 1, true)) {
            d.Push();
            d.T(0f, 0f, topZ);
            d.Tube(V(0f, 0f, 0f), V(0f, 0f, 0.2f), 0.08f, 0.1f, ActorMat.WoodRed, 0, true);
            d.T(0f, 0f, 0.2f);
            d.Ring(0.102f, 0.018f, ActorMat.Ivory);
            d.T(0f, 0f, -0.05f);
            d.Disc(0.086f, ActorMat.Void);
            d.Pop();
        }
        if (d.Part("TopHole", -1, stage >= 1)) {
            d.Push();
            d.T(0f, 0f, topZ + 0.005f);
            d.Disc(0.06f, ActorMat.Void);
            d.Pop();
        }

        // Mouth tube: throbs as it charges
        d.Push();
        d.T(0f, 0.06f, 0.9f);
        d.RX(-Mathf.PI / 2f + 0.06f);
        d.S(1f + p.mouthPulse);
        if (d.Part("Mouth")) {
            d.Tube(V(0f, 0f, 0f), V(0f, 0f, 0.34f), 0.045f, 0.055f, ActorMat.WoodLight, 0, true);
            d.Push();
            d.T(0f, 0f, 0.34f);
            d.Ring(0.057f, 0.013f, ActorMat.Steel);
            d.T(0f, 0f, -0.06f);
            d.Disc(0.045f, ActorMat.Void);
            d.Pop();
        }
        d.Pop();

        if (d.Part("Bocal", -1, stage < 2, true)) {
            d.Tube(new[] { V(0f, 0.07f, 0.78f), V(0f, 0.2f, 0.76f), V(0f, 0.29f, 0.66f), V(0f, 0.31f, 0.54f) },
                   new[] { 0.014f, 0.012f, 0.011f, 0.01f }, ActorMat.Steel, 4);
            d.Push();
            d.T(0f, 0.31f, 0.5f);
            d.Box(0.03f, 0.012f, 0.08f, ActorMat.Ivory);
            d.Pop();
        }
        // The charge meter: lit tone holes, bottom up
        for (int i = 0; i < 4; i++) {
            d.Push();
            d.T(0f, 0.086f, 0.98f + i * 0.06f);
            if (d.Part("Lit", i, i < p.lit))
                d.Ball(0.03f, ActorMat.Eye);
            d.Pop();
        }
        if (d.Part("Keys", -1, stage < 2, true)) {
            d.Tube(V(0.086f, 0f, 0.3f), V(0.086f, 0f, 0.9f), 0.009f, ActorMat.Steel);
            foreach (float z in new[] { 0.4f, 0.56f, 0.74f }) {
                d.Push();
                d.T(0.096f, 0.02f, z);
                d.Ellip(0.02f, 0.03f, 0.03f, ActorMat.Steel);
                d.Pop();
            }
        }
        d.Pop();
    }
}
