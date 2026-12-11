using UnityEngine;
using static ActorDraw;
using static Anim;

// MB-1 trombone mech, the miniboss, and it should read clearly as instrument parts. Legs are
// pairs of slide tubes with rotary-valve knees on copper-toned bell feet; a tube hip carries
// a turret of three coil rings; the torso is eight parallel tubes round a dark core, joined
// end to end by crooks and strapped with steel bands, with a flared bell at each shoulder;
// three large piston valves with wide flat caps are the head. Each arm hangs from a bolted
// rotary cap inside the shoulder bell: outer slide tubes, an inner pair that telescopes, a
// thin third tube with a tuning loop, and a block fist with three valve knuckles on a chain.
// Legs and torso turn separately: the torso snaps round on the turret while the feet stay
// planted. About 3.8 m to the valve caps. Ported from docs/enemy-rework/mock/models.js.
public class MechRig : ActorRig
{
    public enum Mode { Idle, Walk, Punch, Spin, Barrage }

    public struct Arm
    {
        public float outward, raise, extend, shot;
    }

    public struct Pose
    {
        public float bob, turret, roll, pitch;
        public float liftL, liftR, fwdL, fwdR;
        public Arm armL, armR;
        public float v0, v1, v2;
    }

    // Overall size, and how far each arm pivot sits from the centre line (model units)
    public const float Scale = 1.15f;
    public const float ShoulderX = 1.08f;
    const float ShoulderHeight = 2.22f;
    // Arm length to the fist with nothing paid out, and the chain it can pay out (model units)
    const float ArmReach = 2.1f;
    public const int ChainLinks = 26;
    const float LinkLength = 0.24f;
    public const float MaxChain = ChainLinks * LinkLength;

    // Punch timeline (seconds): the turret snaps to the target, the arm ratchets up and
    // draws back, fires at PunchFire, the fist lands at PunchHit, then the chain reels in
    public const float PunchLock = 0.42f, PunchFire = 1.3f, PunchHit = 1.42f, PunchReeled = 2.9f, PunchEnd = 4f;
    // Spin timeline: warning, then about two and a half turns while striding, then winding down
    public const float SpinStart = 1.2f, SpinStop = 3.6f, SpinEnd = 4.7f;
    public const float WalkCycle = 1.1f;

    [System.NonSerialized] public Mode mode;
    [System.NonSerialized] public float modeTime;
    // Ground direction the torso should look along (the legs follow Facing)
    [System.NonSerialized] public Vector2 look = Vector2.up;
    // Punch: which arm (-1 left, 1 right) and where the fist lands, as a ground offset from the mech
    [System.NonSerialized] public int punchArm = 1;
    [System.NonSerialized] public Vector2 punchTarget = Vector2.up * 5f;
    // Speeds up the idle and walk loops (the enrage modifier)
    [System.NonSerialized] public float tempo = 1f;
    // Barrage: each arm throws its own chain punch. Per arm (0 left, 1 right) the time on the
    // punch timeline (negative: at rest) and the target as a ground offset; `barrageLead` is
    // the arm (-1 left, 1 right) the turret is aiming for, `barrageStride` how much the legs walk
    [System.NonSerialized] public float[] barrageTime = { -1f, -1f };
    [System.NonSerialized] public Vector2[] barrageTarget = { Vector2.up * 5f, Vector2.up * 5f };
    [System.NonSerialized] public int barrageLead = 1;
    [System.NonSerialized] public float barrageStride;

    // Longest punch the chain allows, in metres from the mech's centre
    public static float MaxPunchRange => (ArmReach + MaxChain) * Scale * 0.92f;

    protected override void Model(ActorDraw d) {
        float v = Step(modeTime);
        Pose pose;
        switch (mode) {
            case Mode.Walk: pose = Walk(Now * tempo, LookAngle()); break;
            case Mode.Punch: pose = Punch(v, Now); break;
            case Mode.Spin: pose = Spin(v, Now); break;
            case Mode.Barrage: pose = Barrage(Now); break;
            default: pose = Idle(Now * tempo, LookAngle()); break;
        }
        Draw(d, pose, Stage);
    }

    // Angle from the legs' heading to a ground direction, positive to the model's left
    // (the turret turns about +z in model space)
    float AngleTo(Vector2 direction) => Vector2.SignedAngle(Facing, direction) * Mathf.Deg2Rad;

    float LookAngle() => look.sqrMagnitude > 1e-4f ? AngleTo(look) : 0f;

    // ---------------------------------------------------------------- poses

    // Idle: the turret snaps to a new angle about the target every second or so, the slides
    // pump and the head valves press and pop
    public static Pose Idle(float t, float aim) {
        int k = Mathf.FloorToInt(t / 1.4f);
        float u = t - k * 1.4f;
        float a0 = (Hash(k - 1, 1, 8) - 0.5f) * 0.5f, a1 = (Hash(k, 1, 8) - 0.5f) * 0.5f;
        float over = u < 0.25f ? Mathf.Sin(Seg(u, 0.08f, 0.25f) * Mathf.PI) * 0.12f * Mathf.Sign(a1 - a0) : 0f;
        int f = Mathf.FloorToInt(t * 2.2f);
        return new Pose {
            turret = aim + Mathf.Lerp(a0, a1, Seg(u, 0f, 0.1f)) + over,
            armL = new Arm { extend = Pump(t, 0), raise = 0.05f }, armR = new Arm { extend = Pump(t, 1), raise = 0.05f },
            v0 = Hash(f, 0, 2) < 0.4f ? 1f : 0f, v1 = Hash(Mathf.FloorToInt(t * 2.2f + 0.3f), 1, 2) < 0.4f ? 1f : 0f, v2 = Hash(Mathf.FloorToInt(t * 2.2f + 0.6f), 2, 2) < 0.4f ? 1f : 0f,
        };
    }

    static float Pump(float t, int arm) {
        float x = t / 0.9f + arm * 0.5f;
        return Hash(Mathf.FloorToInt(x), arm, 4) < 0.4f ? Mathf.Sin(Seg(Fract(x), 0f, 0.5f) * Mathf.PI) : 0f;
    }

    static void Stride(ref Pose p, float phase, float half, float lift, out float l, out float r) {
        phase = Fract(phase);
        l = phase < 0.5f ? Anim.Stomp(phase * 2f) : 0f;
        r = phase >= 0.5f ? Anim.Stomp(phase * 2f - 1f) : 0f;
        p.liftL = l * lift;
        p.liftR = r * lift;
        p.fwdL = phase < 0.5f ? Mathf.Lerp(-half, half, Sm(phase * 2f)) : Mathf.Lerp(half, -half, phase * 2f - 1f);
        p.fwdR = phase >= 0.5f ? Mathf.Lerp(-half, half, Sm(phase * 2f - 1f)) : Mathf.Lerp(half, -half, phase * 2f);
    }

    public static Pose Walk(float t, float aim) {
        float ph = Fract(t / WalkCycle);
        var p = new Pose();
        Stride(ref p, ph, 0.24f, 0.26f, out float l, out float r);
        float impact = Mathf.Exp(-(ph >= 0.5f ? ph - 0.5f : ph + 0.5f) * WalkCycle * 10f) + Mathf.Exp(-ph * WalkCycle * 10f);
        float swing = Mathf.Sin(ph * Tau);
        p.bob = -0.09f * impact + 0.03f;
        p.roll = (l - r) * 0.05f;
        p.turret = aim + swing * 0.12f;
        p.armL = new Arm { raise = 0.1f + swing * 0.16f, extend = impact > 0.5f ? 0.6f : 0f };
        p.armR = new Arm { raise = 0.1f - swing * 0.16f, extend = impact > 0.5f ? 0.6f : 0f };
        p.v0 = p.v2 = impact > 0.4f ? 1f : 0f;
        return p;
    }

    // One arm's side of a chain punch at time u on the punch timeline, thrown at a ground
    // offset: the arm's pose, and the turret angle that points that arm at the target
    Arm PunchArm(float u, Vector2 target, float side, out float aim) {
        float offset = ShoulderX * Scale, distance = Mathf.Max(target.magnitude, offset + 0.6f);
        // Turn so the arm, not the centre line, points at the target
        aim = AngleTo(target) + side * Mathf.Asin(offset / distance);
        float height = ShoulderHeight * Scale - 0.2f, ground = Mathf.Sqrt(distance * distance - offset * offset);
        float raiseTo = Mathf.PI / 2f - Mathf.Atan(height / ground);
        float chain = Mathf.Clamp((Mathf.Sqrt(ground * ground + height * height) - ArmReach * Scale) / Scale, 0f, MaxChain);
        return new Arm {
            raise = raiseTo * Stepped(Seg(u, 0.45f, 0.95f), 3) * (1f - Ss(u, 2.95f, 3.5f)),
            extend = u < PunchFire ? -0.5f * Ss(u, 0.95f, 1.25f) : 1f - Ss(u, PunchReeled, 3.3f),
            shot = chain * Seg(u, PunchFire, PunchHit) * (1f - Ss(u, 1.75f, PunchReeled)),
        };
    }

    // Chain punch at `punchTarget` with `punchArm`
    Pose Punch(float u, float t) {
        float side = punchArm >= 0 ? 1f : -1f;
        Arm arm = PunchArm(u, punchTarget, side, out float aim);

        float rest = LookAngle();
        float turret = Mathf.Lerp(rest, aim, Stepped(Seg(u, 0.05f, PunchLock), 2))
            + (u > PunchLock && u < 0.6f ? Mathf.Sin(Seg(u, PunchLock, 0.6f) * Mathf.PI) * 0.07f : 0f);
        if (u > 3.6f)
            turret = Mathf.Lerp(aim, rest, Stepped(Seg(u, 3.6f, PunchEnd), 2));
        float hit = u >= PunchHit ? Mathf.Exp(-(u - PunchHit) * 6f) : 0f;
        var other = new Arm { raise = 0.05f - 0.25f * Ss(u, 0.5f, 1.2f) * (1f - Ss(u, 1.3f, 1.5f)) };
        int f = Frame(t);
        var p = new Pose { turret = turret, pitch = -0.05f * hit, bob = -0.04f * hit, armR = side > 0f ? arm : other, armL = side > 0f ? other : arm };
        if (u < 0.45f)
            p.v0 = p.v1 = p.v2 = 0f;
        else if (u < PunchFire)
            p.v0 = p.v1 = p.v2 = 1f;
        else if (u < PunchReeled) {
            p.v0 = u > PunchHit ? 0f : 1f;
            p.v1 = u > PunchHit + 0.12f ? 0f : 1f;
            p.v2 = u > PunchHit + 0.24f ? 0f : 1f;
        }
        else {
            p.v0 = f % 3 == 0 ? 1f : 0f;
            p.v1 = (f + 1) % 3 == 0 ? 1f : 0f;
            p.v2 = (f + 2) % 3 == 0 ? 1f : 0f;
        }
        return p;
    }

    // Enraged barrage: both arms throw chain punches in turn, each on its own punch timeline.
    // The turret snaps from the arm that just fired to the one winding up, so a chain still
    // reeling in whips round with it; the legs keep striding while it walks.
    Pose Barrage(float t) {
        var p = new Pose();
        if (barrageStride > 0.01f) {
            Stride(ref p, t * tempo / WalkCycle, 0.2f * barrageStride, 0.2f * barrageStride, out float l, out float r);
            p.roll = (l - r) * 0.04f;
        }
        float rest = LookAngle();
        var aims = new float[2];
        float hit = 0f;
        for (int i = 0; i < 2; i++) {
            float u = Step(barrageTime[i]);
            Arm arm = new Arm { raise = 0.05f };
            aims[i] = rest;
            if (barrageTime[i] >= 0f) {
                arm = PunchArm(u, barrageTarget[i], i == 0 ? -1f : 1f, out aims[i]);
                if (u >= PunchHit)
                    hit = Mathf.Max(hit, Mathf.Exp(-(u - PunchHit) * 6f));
            }
            if (i == 0)
                p.armL = arm;
            else
                p.armR = arm;
        }
        int lead = barrageLead < 0 ? 0 : 1;
        p.turret = barrageTime[lead] >= 0f
            ? Mathf.Lerp(aims[1 - lead], aims[lead], Stepped(Seg(Step(barrageTime[lead]), 0.05f, PunchLock), 2))
            : aims[1 - lead];
        p.pitch = -0.05f * hit;
        p.bob += -0.04f * hit;
        int f = Frame(t);
        p.v0 = f % 2;
        p.v1 = (f + 1) % 2;
        p.v2 = f % 2;
        return p;
    }

    // Spin: the arms swing out and pay out chain, then the torso spins about two and
    // a half turns while the legs take slow strides, and winds down
    public static Pose Spin(float u, float t) {
        float q = Seg(u, SpinStart, SpinStop);
        bool spinning = u > SpinStart && u < SpinStop;
        float walk = Seg(u, SpinStart, 3.7f), amp = Ss(u, SpinStart, 1.45f) * (1f - Ss(u, 3.5f, 3.7f));
        var p = new Pose();
        Stride(ref p, walk * 1.5f, 0.2f * amp, 0.22f * amp, out float l, out float r);
        float impact = amp * Mathf.Exp(-Mathf.Repeat(walk * 1.5f, 0.5f) * 14f);
        p.turret = 30f * (q - 0.5f * q * q) + (spinning ? Mathf.Sin(u * 11f) * 0.35f * (1f - q) : 0f)
            + (u >= SpinStop ? Mathf.Sin((u - SpinStop) * 9f) * 0.3f * Mathf.Exp(-(u - SpinStop) * 2.5f) : 0f);
        float reach = Ss(u, 0.5f, 1.15f) * (1f - Ss(u, 3.7f, 4.4f));
        var arm = new Arm { outward = 0.7f * Ss(u, 0.1f, 0.7f) * (1f - Ss(u, 3.9f, SpinEnd)), extend = reach, shot = 0.65f * reach };
        p.armL = p.armR = arm;
        p.roll = (spinning ? Mathf.Sin(u * 13f) * 0.05f : 0f) + (l - r) * 0.04f;
        p.bob = (spinning ? -0.05f : 0f) - 0.05f * impact;
        int f = Frame(t);
        if (spinning) {
            p.v0 = f % 2;
            p.v1 = (f + 1) % 2;
            p.v2 = f % 2;
        }
        else if (u < SpinStart)
            p.v0 = p.v1 = p.v2 = 1f;
        else {
            int g = Frame(t * 0.5f);
            p.v0 = g % 3 == 0 ? 1f : 0f;
            p.v1 = (g + 1) % 3 == 0 ? 1f : 0f;
            p.v2 = (g + 2) % 3 == 0 ? 1f : 0f;
        }
        return p;
    }

    // How far from the centre the fists sweep during the spin, in metres
    public static float SpinReach => (ShoulderX + (1.6f + 0.5f + 0.65f) * Mathf.Sin(0.7f)) * Scale + 0.3f;

    // ---------------------------------------------------------------- model

    static readonly float[] ValveHeights = { 0.3f, 0.42f, 0.34f };
    const float HeadValveRadius = 0.125f;
    const int Tubes = 8;
    const float TubeRing = 0.29f, TubeRadius = 0.112f;

    public static void Draw(ActorDraw d, in Pose p, int stage) {
        float hipZ = 1.05f + p.bob;
        d.Push();
        d.S(Scale);

        for (int i = 0; i < 2; i++) {
            float s = i == 0 ? -1f : 1f;
            bool left = i == 0;
            Vector3 hip = V(s * 0.4f, 0f, hipZ);
            Vector3 knee = Ik2(hip, V(s * 0.52f, left ? p.fwdL : p.fwdR, (left ? p.liftL : p.liftR) + 0.3f), 0.52f, 0.5f, V(s * 0.25f, 1f, 0.15f), out Vector3 foot);

            // Thigh: a pair of slide tubes and a thin line behind
            d.Push();
            d.Aim(hip, knee, false);
            if (d.Part(left ? "ThighL" : "ThighR")) {
                d.Tube(V(-0.06f, 0f, 0f), V(-0.06f, 0f, 0.52f), 0.058f, ActorMat.Brass);
                d.Tube(V(0.06f, 0f, 0f), V(0.06f, 0f, 0.52f), 0.058f, ActorMat.Brass);
                d.Tube(V(0f, 0.08f, 0.04f), V(0f, 0.09f, 0.47f), 0.026f, ActorMat.BrassDark);
            }
            d.Pop();

            // Rotary-valve knee
            d.Push();
            d.T(knee);
            if (d.Part(left ? "KneeL" : "KneeR")) {
                d.Tube(V(-0.13f, 0f, 0f), V(0.13f, 0f, 0f), 0.105f, ActorMat.Steel, 3);
                d.Push();
                d.T(-0.14f, 0f, 0f);
                d.Ball(0.04f, ActorMat.Ivory);
                d.T(0.28f, 0f, 0f);
                d.Ball(0.04f, ActorMat.Ivory);
                d.Pop();
            }
            d.Pop();

            d.Push();
            d.Aim(knee, foot, false);
            if (d.Part(left ? "ShinL" : "ShinR")) {
                d.Tube(V(0f, 0f, 0f), V(0f, 0f, 0.5f), 0.065f, 0.08f, ActorMat.BrassDark);
                d.Tube(V(0f, -0.09f, 0.08f), V(0f, -0.1f, 0.44f), 0.026f, ActorMat.Brass);
                d.Push();
                d.T(0f, 0f, 0.275f);
                d.Ring(0.085f, 0.02f, ActorMat.Steel);
                d.Pop();
            }
            d.Pop();

            // Feet: copper-brass bells, mouth down
            d.Push();
            d.T(foot);
            if (d.Part(left ? "FootL" : "FootR")) {
                d.Ring(0.1f, 0.026f, ActorMat.Steel);
                d.RX(Mathf.PI);
                d.Bell(0.3f, 0.085f, 0.3f, ActorMat.Copper, 2.1f, 0.024f);
            }
            d.Pop();
        }

        // Tube hip and the turret of three coil rings
        d.Push();
        d.T(0f, 0f, hipZ);
        if (d.Part("Hip")) {
            d.Tube(V(-0.5f, 0f, 0.08f), V(0.5f, 0f, 0.08f), 0.17f, ActorMat.BrassShade, 3);
            for (int side = -1; side <= 1; side += 2) {
                d.Push();
                d.T(side * 0.22f, 0f, 0.08f);
                d.RY(Mathf.PI / 2f);
                d.Ring(0.176f, 0.024f, ActorMat.Steel);
                d.Pop();
            }
            d.Tube(new[] { V(-0.3f, 0.15f, 0.1f), V(-0.3f, 0.27f, 0.02f), V(0.3f, 0.27f, 0.02f), V(0.3f, 0.15f, 0.1f) }, 0.035f, ActorMat.Brass, 4);
            d.Push();
            d.T(0f, 0f, 0.2f);
            d.Tube(V(0f, 0f, 0f), V(0f, 0f, 0.5f), 0.25f, ActorMat.Iron);
            for (int i = 0; i < 3; i++) {
                d.Push();
                d.T(0f, 0f, 0.12f + i * 0.14f);
                d.Ring(0.33f, 0.07f, i % 2 != 0 ? ActorMat.BrassDark : ActorMat.Brass);
                d.Pop();
            }
            d.Pop();
        }
        d.Pop();

        d.Push();
        d.T(0f, 0f, hipZ + 0.72f);
        d.RZ(p.turret);
        d.RY(p.roll);
        d.RX(p.pitch);

        // Torso: eight parallel tubes round a dark core, joined end to end by crooks like one
        // long wrapped horn. Stage 1 tears out two tubes and a shoulder bell, stage 2 two
        // more, the other bell and a band.
        if (d.Part("Torso")) {
            d.Tube(V(-0.62f, 0f, 0.45f), V(0.62f, 0f, 0.45f), 0.2f, ActorMat.BrassShade, 3);
            foreach (int k in new[] { 0, 3, 4, 7 })
                TorsoTube(d, k);
            Crook(d, 3);
            Crook(d, 7);
            d.Push();
            d.T(-0.3f, 0f, 0.45f);
            d.RY(Mathf.PI / 2f);
            d.Ring(0.41f, 0.026f, ActorMat.Steel);
            d.Pop();
            Shoulder(d, -1f);
            Shoulder(d, 1f);
        }
        if (d.Part("TubesA", -1, stage < 1, true)) {
            TorsoTube(d, 1);
            TorsoTube(d, 2);
            Crook(d, 0);
            Crook(d, 1);
            Crook(d, 2);
        }
        if (d.Part("TubesB", -1, stage < 2, true)) {
            TorsoTube(d, 5);
            TorsoTube(d, 6);
            Crook(d, 4);
            Crook(d, 5);
            Crook(d, 6);
        }
        if (d.Part("Band", -1, stage < 2, true)) {
            d.Push();
            d.T(0.3f, 0f, 0.45f);
            d.RY(Mathf.PI / 2f);
            d.Ring(0.41f, 0.026f, ActorMat.Steel);
            d.Pop();
        }
        if (d.Part("ShoulderBellL", -1, stage < 1, true))
            ShoulderBell(d, -1f);
        if (d.Part("ShoulderBellR", -1, stage < 2, true))
            ShoulderBell(d, 1f);

        // Head: three big piston valves on a plate, linked by ports, each with its slide
        // looping out the back. Stage 2 knocks it askew and shears one valve to a stump.
        d.Push();
        d.T(0f, 0f, 0.84f);
        d.RY(stage >= 2 ? 0.14f : 0f);
        if (d.Part("Head")) {
            d.Push();
            d.T(0f, 0f, 0.03f);
            d.Box(0.96f, 0.34f, 0.06f, ActorMat.Iron);
            d.Pop();
            d.Tube(V(-0.3f, 0f, 0.2f), V(0.3f, 0f, 0.2f), 0.05f, ActorMat.BrassDark);
            for (int i = -1; i <= 1; i++) {
                float r = HeadValveRadius, h = ValveHeights[i + 1];
                d.Push();
                d.T(i * 0.3f, 0f, 0.06f);
                d.Tube(V(0f, 0f, 0f), V(0f, 0f, h), r, ActorMat.Brass, 3);
                d.Push();
                d.T(0f, 0f, h * 0.2f);
                d.Ring(r * 1.02f, r * 0.13f, ActorMat.BrassDark);
                d.Pop();
                d.Push();
                d.T(0f, 0f, h - r * 0.12f);
                d.Ring(r * 1.04f, r * 0.16f, ActorMat.Steel);
                d.Pop();
                d.Pop();
                float zs = 0.13f + (i + 1) * 0.05f, ln = 0.2f + (i + 1) * 0.06f;
                d.Tube(new[] { V(i * 0.3f - 0.05f, -0.1f, zs), V(i * 0.3f - 0.05f, -0.12f - ln, zs), V(i * 0.3f + 0.05f, -0.12f - ln, zs + 0.1f), V(i * 0.3f + 0.05f, -0.1f, zs + 0.1f) },
                       0.034f, ActorMat.Brass, 4);
            }
        }
        for (int i = -1; i <= 1; i++) {
            float r = HeadValveRadius, h = ValveHeights[i + 1];
            float press = i < 0 ? p.v0 : i == 0 ? p.v1 : p.v2;
            bool sheared = stage >= 2 && i == 1;
            d.Push();
            d.T(i * 0.3f, 0f, 0.06f - r * 1.3f * press);
            if (d.Part("HeadPiston", i + 1, !sheared, i == 1)) {
                // Stem, wide flat cap and pearl
                float top = h + r * 1.65f;
                d.Tube(V(0f, 0f, h - r * 1.2f), V(0f, 0f, top), r * 0.34f, ActorMat.Steel);
                d.Push();
                d.T(0f, 0f, top);
                d.Tube(V(0f, 0f, 0f), V(0f, 0f, r * 0.34f), r * 1.24f, ActorMat.Steel, 3);
                d.T(0f, 0f, r * 0.34f);
                d.Ellip(r * 0.82f, r * 0.82f, r * 0.2f, ActorMat.Ivory);
                d.Pop();
            }
            d.Pop();
        }
        d.Push();
        d.T(0.3f, 0f, 0.06f);
        if (d.Part("HeadStump", -1, stage >= 2))
            d.Tube(V(0f, 0f, ValveHeights[2]), V(HeadValveRadius * 0.6f, HeadValveRadius * 0.3f, ValveHeights[2] + HeadValveRadius * 0.9f), HeadValveRadius * 0.3f, ActorMat.Steel);
        d.Pop();
        d.Pop();

        DrawArm(d, -1f, p.armL);
        DrawArm(d, 1f, p.armR);
        d.Pop();
        d.Pop();
    }

    static Vector3 OnTorso(float angle, float x) => V(x, Mathf.Cos(angle) * TubeRing, 0.45f + Mathf.Sin(angle) * TubeRing);

    static void TorsoTube(ActorDraw d, int k) {
        float b = (k + 0.5f) / Tubes * Tau;
        d.Tube(OnTorso(b, -0.68f), OnTorso(b, 0.68f), TubeRadius, k % 2 != 0 ? ActorMat.BrassDark : ActorMat.Brass, 3);
    }

    // The crook joining tube k to the next, at alternating ends
    static void Crook(ActorDraw d, int k) {
        float s = k % 2 != 0 ? -1f : 1f, b0 = (k + 0.5f) / Tubes * Tau, b1 = (k + 1.5f) / Tubes * Tau;
        d.Tube(new[] { OnTorso(b0, s * 0.68f), OnTorso(b0, s * 0.76f), OnTorso((b0 + b1) / 2f, s * 0.83f), OnTorso(b1, s * 0.76f), OnTorso(b1, s * 0.68f) },
               TubeRadius * 0.9f, ActorMat.Brass, 4);
    }

    static void ShoulderBell(ActorDraw d, float s) {
        d.Push();
        d.T(s * 0.64f, 0f, 0.45f);
        d.RY(s * Mathf.PI / 2f);
        d.Bell(0.3f, 0.41f, 0.53f, ActorMat.Brass, 1.7f, 0.036f);
        d.Pop();
    }

    // Shoulder: a rotary-valve cap bolted into the bell mouth, with a stop lever
    static void Shoulder(ActorDraw d, float s) {
        d.Push();
        d.T(s * 0.98f, 0f, 0.45f);
        d.Tube(V(-s * 0.22f, 0f, 0f), V(s * 0.02f, 0f, 0f), 0.2f, ActorMat.Steel, 3);
        for (int k = 0; k < 6; k++) {
            float b = k * Tau / 6f + 0.3f;
            d.Push();
            d.T(s * 0.03f, Mathf.Cos(b) * 0.145f, Mathf.Sin(b) * 0.145f);
            d.Ball(0.034f, ActorMat.BrassDark);
            d.Pop();
        }
        d.Tube(V(s * 0.02f, 0f, 0f), V(s * 0.1f, 0f, 0f), 0.09f, ActorMat.BrassDark, 3);
        d.Tube(V(0f, -0.1f, 0.14f), V(s * 0.02f, -0.24f, 0.3f), 0.02f, ActorMat.Steel);
        d.Push();
        d.T(s * 0.02f, -0.24f, 0.3f);
        d.Ball(0.045f, ActorMat.Ivory);
        d.Pop();
        d.Pop();
    }

    static void DrawArm(ActorDraw d, float s, in Arm a) {
        bool left = s < 0f;
        d.Push();
        d.T(s * 1.08f, 0f, 0.45f);
        d.RY(-s * a.outward);
        d.RX(a.raise);
        // The arm hangs from a pinned yoke: outer slide tubes, braces, the third tube and its tuning loop
        if (d.Part(left ? "ArmL" : "ArmR")) {
            d.Box(0.14f, 0.2f, 0.2f, ActorMat.BrassDark);
            d.Tube(V(0f, -0.14f, 0f), V(0f, 0.14f, 0f), 0.05f, ActorMat.Steel, 3);
            d.Tube(V(0f, 0f, -0.05f), V(0f, 0f, -0.22f), 0.06f, ActorMat.BrassDark);
            for (int side = -1; side <= 1; side += 2) {
                float o = side * 0.085f;
                d.Tube(V(o, 0f, -0.14f), V(o, 0f, -1f), 0.045f, ActorMat.Brass, 2);
                foreach (float z in new[] { -0.17f, -0.97f }) {
                    d.Push();
                    d.T(o, 0f, z);
                    d.Ring(0.05f, 0.017f, ActorMat.Steel);
                    d.Pop();
                }
            }
            foreach (float z in new[] { -0.22f, -0.58f, -0.93f })
                d.Tube(V(-0.085f, 0f, z), V(0.085f, 0f, z), 0.022f, ActorMat.BrassDark);
            d.Tube(V(0f, -0.07f, -0.24f), V(0f, -0.07f, -0.9f), 0.02f, ActorMat.BrassDark);
            d.Tube(new[] { V(0f, -0.07f, -0.3f), V(0f, -0.18f, -0.36f), V(0f, -0.18f, -0.5f), V(0f, -0.07f, -0.56f) }, 0.024f, ActorMat.Brass, 4);
            d.Push();
            d.T(0.085f, 0.05f, -0.58f);
            d.Ball(0.03f, ActorMat.Ivory);
            d.Pop();
        }

        // The inner pair telescopes
        float extend = a.extend * 0.5f;
        d.Push();
        d.T(0f, 0f, -extend);
        if (d.Part(left ? "SlideL" : "SlideR")) {
            d.Tube(V(-0.085f, 0f, -0.6f), V(-0.085f, 0f, -1.3f), 0.028f, ActorMat.Steel);
            d.Tube(V(0.085f, 0f, -0.6f), V(0.085f, 0f, -1.3f), 0.028f, ActorMat.Steel);
        }
        d.Pop();

        // The chain pays out between the slide and the fist, two crossed links to a piece
        int links = a.shot > 0.06f ? Mathf.Min(ChainLinks, Mathf.CeilToInt(a.shot / LinkLength)) : 0;
        for (int k = 0; k < ChainLinks; k++) {
            d.Push();
            if (k < links)
                d.T(0f, 0f, -1.3f - extend - (k + 0.5f) * a.shot / links);
            if (d.Part(left ? "ChainL" : "ChainR", k, k < links)) {
                d.Push();
                d.T(0f, 0f, 0.06f);
                d.Box(0.08f, 0.03f, 0.1f, ActorMat.Iron);
                d.T(0f, 0f, -0.12f);
                d.Box(0.03f, 0.08f, 0.1f, ActorMat.Iron);
                d.Pop();
            }
            d.Pop();
        }

        // Block fist with three valve knuckles
        d.Push();
        d.T(0f, 0f, -1.3f - extend - a.shot);
        if (d.Part(left ? "FistL" : "FistR")) {
            d.Tube(new[] { V(-0.085f, 0f, 0f), V(-0.085f, 0f, -0.07f), V(0f, 0f, -0.14f), V(0.085f, 0f, -0.07f), V(0.085f, 0f, 0f) }, 0.028f, ActorMat.Steel, 4);
            d.T(0f, 0f, -0.3f);
            d.Box(0.3f, 0.28f, 0.28f, ActorMat.Brass);
            d.Push();
            d.T(0f, 0f, 0.16f);
            d.Ring(0.1f, 0.03f, ActorMat.Steel);
            d.Pop();
            d.Tube(new[] { V(-0.09f, -0.14f, 0.08f), V(-0.09f, -0.215f, 0f), V(0.09f, -0.215f, 0f), V(0.09f, -0.14f, 0.08f) }, 0.028f, ActorMat.BrassDark, 4);
            for (int i = -1; i <= 1; i++) {
                d.Push();
                d.T(i * 0.095f, 0f, -0.14f);
                d.RX(Mathf.PI);
                d.Tube(V(0f, 0f, 0f), V(0f, 0f, 0.07f), 0.042f, ActorMat.BrassDark, 2);
                d.T(0f, 0f, 0.085f);
                d.Ellip(0.037f, 0.037f, 0.022f, ActorMat.Ivory);
                d.Pop();
            }
        }
        d.Pop();
        d.Pop();
    }
}
