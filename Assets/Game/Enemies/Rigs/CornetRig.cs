using UnityEngine;
using static ActorDraw;
using static Anim;

// E-3 cornet swarmer: an upside-down U of two slim bells hinged at the top, which it walks
// on; the valve block hangs between them as the face (two spit-valve eyes), the mouthpiece
// curls up behind as a tail. 0.65 m tall, about 13 px in the wide view, so it has to read as
// two bright bells and two rose dots. Ported from docs/enemy-rework/mock/models.js.
public class CornetRig : ActorRig
{
    public enum Mode { Idle, Move, Retreat, Kick }

    public struct Pose
    {
        public float legL, legR, pitch, sway, hop;
        public float v0, v1, v2;
    }

    // What the enemy is doing; `modeTime` is seconds into a Kick (rear up, kick at 0.3, land)
    [System.NonSerialized] public Mode mode;
    [System.NonSerialized] public float modeTime;

    int seed;

    protected override void Awake() {
        base.Awake();
        seed = Random.Range(0, 1000);
    }

    protected override void Model(ActorDraw d) {
        Pose pose;
        switch (mode) {
            case Mode.Move: pose = Move(Now, seed); break;
            case Mode.Retreat:
                pose = Move(Now * 0.8f, seed);
                pose.pitch = 0.1f;
                break;
            case Mode.Kick: pose = Kick(Step(modeTime)); break;
            default: pose = Idle(Now, seed); break;
        }
        Draw(d, pose);
    }

    // ---------------------------------------------------------------- poses

    public static Pose Idle(float t, int seed) {
        float k = Hash(Mathf.FloorToInt(t * 1.8f), seed, 6);
        int f = Mathf.FloorToInt(t * 3f);
        return new Pose {
            legL = 0.12f, legR = -0.12f, hop = k < 0.2f ? 0.03f : 0f, sway = Mathf.Sin(t * 4f + seed) * 0.08f,
            v0 = Hash(f, seed, 2) < 0.3f ? 1f : 0f, v1 = Hash(f, 1 + seed, 2) < 0.3f ? 1f : 0f, v2 = Hash(f, 2 + seed, 2) < 0.3f ? 1f : 0f,
        };
    }

    // Scurry: the legs scissor about the hinge, about three strides a second
    public static Pose Move(float t, int seed) {
        float a = Mathf.Sin(t * 17f + seed) * 0.52f;
        return new Pose { legL = a, legR = -a, sway = -a * 0.3f, pitch = -0.12f };
    }

    // v = seconds from the start of the rear-up: back on one leg for 3 frames, the bell kick
    // at 0.3, then landing
    public static Pose Kick(float v) {
        float back = Ss(v, 0f, 0.22f) * (1f - Seg(v, 0.3f, 0.36f));
        float hit = Seg(v, 0.3f, 0.36f) * (1f - Ss(v, 0.5f, 0.75f));
        return new Pose {
            legL = -0.25f * back - 0.2f * hit, legR = -0.75f * back + 1.4f * hit, pitch = 0.32f * back - 0.25f * hit, hop = 0.05f * hit,
            v0 = 1f, v1 = 1f, v2 = 1f,
        };
    }

    // ---------------------------------------------------------------- model

    public static void Draw(ActorDraw d, in Pose p) {
        const float height = 0.64f;
        float top = height * Mathf.Max(Mathf.Cos(p.legL), Mathf.Cos(p.legR)) + p.hop;
        d.Push();
        d.T(0f, 0f, top);
        d.RX(p.pitch);

        if (d.Part("Hinge")) {
            d.Push();
            d.RY(Mathf.PI / 2f);
            d.T(0f, 0f, -0.075f);
            d.Tube(V(0f, 0f, 0f), V(0f, 0f, 0.15f), 0.047f, ActorMat.Steel, 3);
            d.Pop();
        }

        for (int side = -1; side <= 1; side += 2) {
            float s = side;
            d.Push();
            d.RX(side < 0 ? p.legL : p.legR);
            if (d.Part(side < 0 ? "LegL" : "LegR")) {
                d.Tube(new[] { V(s * 0.05f, 0f, 0f), V(s * 0.17f, 0f, -0.01f), V(s * 0.235f, 0f, -0.12f), V(s * 0.24f, 0f, -0.3f) },
                       new[] { 0.029f, 0.03f, 0.033f, 0.036f }, ActorMat.Brass, 5);
                d.Push();
                d.T(s * 0.24f, 0f, -0.3f);
                d.RX(Mathf.PI);
                d.Bell(0.34f, 0.036f, 0.145f, ActorMat.Brass, 2.5f);
                d.Pop();
            }
            d.Pop();
        }

        // The valve block hangs from the hinge and stays nearly level as the body pitches
        d.Push();
        d.T(0f, 0f, -0.08f);
        d.RX(-p.pitch * 0.6f + p.sway);
        if (d.Part("Block")) {
            for (int i = -1; i <= 1; i++) {
                d.Push();
                d.T(i * 0.078f, 0f, -0.26f);
                ActorParts.ValveCasing(d, 0.034f, 0.2f, ActorMat.BrassDark);
                d.Pop();
            }
            d.Tube(V(-0.12f, 0f, -0.09f), V(0.12f, 0f, -0.09f), 0.02f, ActorMat.Brass);
            d.Tube(V(-0.12f, 0f, -0.24f), V(0.12f, 0f, -0.24f), 0.02f, ActorMat.Brass);
            d.Tube(new[] { V(-0.078f, -0.03f, -0.1f), V(-0.078f, -0.11f, -0.1f), V(-0.078f, -0.11f, -0.23f), V(-0.078f, -0.03f, -0.23f) }, 0.015f, ActorMat.Brass, 4);
            // Spit-valve eyes
            for (int side = -1; side <= 1; side += 2) {
                d.Push();
                d.T(side * 0.078f, 0.036f, -0.13f);
                d.Ball(0.037f, ActorMat.Steel);
                d.T(0f, 0.026f, 0f);
                d.Ball(0.026f, ActorMat.Eye);
                d.Pop();
            }
            // Leadpipe and mouthpiece: the tail
            d.Tube(new[] { V(0f, -0.03f, -0.2f), V(0f, -0.15f, -0.22f), V(0f, -0.27f, -0.13f), V(0f, -0.32f, 0f) }, 0.016f, ActorMat.BrassDark, 5);
            d.Push();
            d.T(0f, -0.32f, 0f);
            d.RX(0.3f);
            d.Tube(V(0f, 0f, 0f), V(0f, 0f, 0.07f), 0.015f, 0.042f, ActorMat.Steel, 0, true);
            d.Pop();
        }
        for (int i = -1; i <= 1; i++) {
            d.Push();
            d.T(i * 0.078f, 0f, -0.26f);
            ActorParts.ValvePiston(d, "Piston", i + 1, 0.034f, 0.2f, i < 0 ? p.v0 : i == 0 ? p.v1 : p.v2);
            d.Pop();
        }
        d.Pop();
        d.Pop();
    }
}
