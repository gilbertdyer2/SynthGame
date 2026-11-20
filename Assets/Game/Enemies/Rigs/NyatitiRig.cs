using UnityEngine;
using static ActorDraw;
using static Anim;

// E-2 nyatiti flyer: a bowl body with a skin face and two sound-hole eyes, two lyre arms up
// to an arched yoke, and the two fans of strings as its wings; small claws made of violin-bow
// parts. The yoke is split at a centre hinge so the wings can flap (an agreed liberty). It is
// flat, so it leans back and sweeps its wings to stay readable edge-on. Bug-like and jittery:
// the wings flick between two angles every frame and the strings alternate bright and dim.
// Ported from docs/enemy-rework/mock/models.js.
public class NyatitiRig : ActorRig
{
    public enum Mode { Hover, Move, Cue, Dive, Brake }

    public struct Pose
    {
        public float z, yaw, roll, tilt, flap, sweep, claw;
        public int frame;
    }

    // Cue: `modeTime` = seconds into the cue. Dive: `progress` 0..1 along the swoop.
    // Brake: `modeTime` = seconds since the dive ended.
    [System.NonSerialized] public Mode mode;
    [System.NonSerialized] public float modeTime;
    [System.NonSerialized] public float progress;

    protected override void Model(ActorDraw d) {
        Pose pose;
        float v = Step(modeTime);
        switch (mode) {
            case Mode.Move: pose = Move(Now); break;
            case Mode.Cue: pose = Cue(v, Now); break;
            case Mode.Dive: pose = Dive(progress, Now); break;
            case Mode.Brake: pose = Brake(v, Now); break;
            default: pose = Hover(Now); break;
        }
        Draw(d, pose, Stage);
    }

    // ---------------------------------------------------------------- poses

    public static Pose Hover(float t) {
        int f = Frame(t);
        return new Pose {
            z = 1.15f + Mathf.Sin(t * 3f) * 0.06f, flap = (f % 2 != 0 ? 0.13f : -0.1f) + Jitter(t, 1) * 0.05f, tilt = 0.55f + Jitter(t, 2) * 0.05f, sweep = 0.28f,
            claw = Hash(Mathf.FloorToInt(t * 1.5f), 2, 5) < 0.3f ? 0.22f : 0f, frame = f,
            yaw = Hash(Mathf.FloorToInt(t * 1.2f), 4, 4) < 0.3f ? Jitter(t, 9) * 0.25f : 0f,
        };
    }

    public static Pose Move(float t) {
        int f = Frame(t);
        return new Pose { z = 1.1f + Mathf.Sin(t * 5f) * 0.05f, flap = f % 2 != 0 ? 0.2f : -0.16f, tilt = 0.15f + Jitter(t, 2) * 0.05f, sweep = 0.18f, claw = 0.1f, frame = f };
    }

    // The swoop's cue: it stops, rears, the wings snap up and the claws unfold
    public static Pose Cue(float v, float t) {
        int f = Frame(t);
        float c = Ss(v, 0f, 0.35f);
        return new Pose {
            z = 1.2f + c * 0.15f, tilt = Mathf.Lerp(0.55f, 1f, c), flap = Mathf.Lerp(0f, -0.42f, c) + (f % 2 != 0 ? 0.07f : -0.07f), sweep = 0.28f,
            claw = 0.55f * c, frame = f,
        };
    }

    // The dive: down to waist height at the middle of the curve, wings swept back, claws out
    public static Pose Dive(float s, float t) {
        float arc = Mathf.Sin(Mathf.PI * s);
        return new Pose {
            z = 1.35f - 0.8f * arc, tilt = Mathf.Lerp(1f, -0.75f, Ss(s, 0f, 0.25f)) + 0.5f * Seg(s, 0.8f, 1f), flap = 0.28f, sweep = 0.75f * arc,
            claw = s > 0.25f && s < 0.75f ? 1f : 0.55f, frame = Frame(t),
        };
    }

    // Braking: it rears up flapping hard, then is briefly still
    public static Pose Brake(float v, float t) {
        int f = Frame(t);
        float b = Seg(v, 0f, 0.75f);
        return new Pose {
            z = 1.2f + Mathf.Sin(t * 3f) * 0.05f, tilt = Mathf.Lerp(1.15f, 0.55f, Sm(b)), sweep = 0.28f,
            flap = b < 1f ? Mathf.Sin(v * 16f) * 0.4f * (1f - b) : (f % 2 != 0 ? 0.13f : -0.1f), frame = f,
        };
    }

    // ---------------------------------------------------------------- model

    static float YokeZ(float x) => 0.96f - 0.17f * Mathf.Pow(Mathf.Abs(x) / 0.86f, 2f);

    public static void Draw(ActorDraw d, in Pose p, int stage) {
        d.Push();
        d.T(0f, 0f, p.z);
        d.RZ(p.yaw);
        d.RY(p.roll);
        d.RX(p.tilt);

        if (d.Part("Body")) {
            d.Ellip(0.25f, 0.19f, 0.23f, ActorMat.WoodRed);
            d.Push();
            d.T(0f, 0.1f, 0f);
            d.Ellip(0.215f, 0.07f, 0.2f, ActorMat.Skin);
            d.Pop();
            // Sound-hole eyes with rose pupils
            for (int side = -1; side <= 1; side += 2) {
                d.Push();
                d.T(side * 0.09f, 0.155f, -0.045f);
                d.Ellip(0.062f, 0.03f, 0.066f, ActorMat.Dark);
                d.T(0f, 0.024f, -0.004f);
                d.Ball(0.03f, ActorMat.Eye);
                d.Pop();
            }
            d.Push();
            d.T(0f, 0.16f, 0.1f);
            d.Box(0.19f, 0.03f, 0.03f, ActorMat.WoodBrown);
            d.Pop();
        }

        for (int side = -1; side <= 1; side += 2) {
            float s = side;
            bool right = side > 0, broken = stage >= 2 && right;
            d.Push();
            d.T(s * 0.12f, 0f, 0.08f);
            d.RY(s * p.flap);
            d.RZ(-s * p.sweep);
            d.T(-s * 0.12f, 0f, -0.08f);

            // Lyre arm; the left wing keeps its half of the yoke for good
            if (d.Part(right ? "WingR" : "WingL")) {
                d.Tube(V(s * 0.14f, 0f, 0.1f), V(s * 0.82f, 0f, YokeZ(0.82f) - 0.02f), 0.036f, 0.026f, ActorMat.WoodBrown);
                d.Push();
                d.T(s * 0.86f, 0f, YokeZ(0.86f));
                d.Ball(0.046f, ActorMat.WoodRed);
                d.Pop();
                if (!right)
                    Yoke(d, s, 0.03f, true);
            }
            if (right) {
                if (d.Part("YokeR", -1, !broken, true))
                    Yoke(d, s, 0.03f, true);
                if (d.Part("YokeRBroken", -1, broken))
                    Yoke(d, s, 0.44f, false);
            }

            // The string fan, in two versions so alternate strings swap bright and dim each frame.
            // Stage 1 snaps three strings on the right wing; stage 2 loses its inner half.
            int cut = right ? Mathf.Clamp(stage, 0, 2) : 0;
            for (int version = 0; version <= (right ? 2 : 0); version++) {
                for (int parity = 0; parity < 2; parity++) {
                    bool show = version == cut && (p.frame & 1) == parity;
                    if (d.Part(right ? (parity == 0 ? "StringsRA" : "StringsRB") : (parity == 0 ? "StringsLA" : "StringsLB"), right ? version : -1, show))
                        Strings(d, s, version, parity);
                }
            }
            d.Pop();
        }

        // Claws made of bow parts: frog, stick and hair, tip
        for (int side = -1; side <= 1; side += 2) {
            float s = side;
            bool on = !(stage >= 2 && side < 0);
            d.Push();
            d.T(s * 0.15f, 0.1f, -0.16f);
            d.RZ(-s * 0.25f);
            d.RX(Mathf.Lerp(-0.5f, 1.25f, p.claw));
            if (d.Part(side < 0 ? "ClawUpperL" : "ClawUpperR", -1, on, true)) {
                d.Push();
                d.T(0f, 0f, -0.09f);
                d.Box(0.065f, 0.07f, 0.18f, ActorMat.Ebony);
                d.Pop();
            }
            d.T(0f, 0f, -0.18f);
            d.RX(Mathf.Lerp(2.3f, 0.25f, p.claw));
            if (d.Part(side < 0 ? "ClawLowerL" : "ClawLowerR", -1, on, true)) {
                d.Tube(V(0f, 0f, 0f), V(0f, 0f, -0.42f), 0.026f, 0.016f, ActorMat.WoodBrown);
                d.Wire(V(0f, 0.035f, -0.02f), V(0f, 0.035f, -0.4f), ActorMat.String);
                d.Push();
                d.T(0f, 0f, -0.42f);
                d.Tube(new[] { V(0f, 0f, 0f), V(0f, 0.035f, -0.045f), V(0f, 0.09f, -0.03f) }, new[] { 0.015f, 0.013f, 0.005f }, ActorMat.Steel, 3);
                d.Pop();
            }
            d.Pop();
        }
        d.Pop();
    }

    static void Yoke(ActorDraw d, float s, float inner, bool hinge) {
        var path = new Vector3[7];
        for (int k = 0; k <= 6; k++) {
            float x = Mathf.Lerp(0.86f, inner, k / 6f);
            path[k] = V(s * x, 0f, YokeZ(x));
        }
        d.Tube(path, 0.028f, ActorMat.WoodRed, 0, 2);
        if (hinge) {
            d.Push();
            d.T(s * 0.03f, 0f, 0.96f);
            d.Ball(0.038f, ActorMat.Steel);
            d.Pop();
        }
    }

    static void Strings(ActorDraw d, float s, int version, int parity) {
        for (int i = 0; i < 7; i++) {
            float x = Mathf.Lerp(0.13f, 0.76f, i / 6f);
            Vector3 top = V(s * x, 0.02f, YokeZ(x)), bottom = V(s * (0.02f + 0.012f * i), 0.18f, 0.1f);
            bool gone = version >= 2 && x < 0.46f;
            bool snapped = version >= 1 && (i == 2 || i == 4 || i == 5);
            if (gone)
                continue;
            if (snapped)
                d.Wire(top, V(top.x + s * 0.05f, 0.05f, top.z - 0.22f), ActorMat.StringDim);
            else
                d.Wire(top, bottom, (i + parity) % 2 != 0 ? ActorMat.String : ActorMat.StringDim);
        }
    }
}
