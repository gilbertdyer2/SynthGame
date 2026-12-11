using UnityEngine;

// MB-1 trombone mech, the miniboss. Slow on its feet but its torso snaps round on the turret
// to follow the player. It walks into range and throws chain punches: the turret locks on,
// the arm ratchets up (a line and a disc warn where the fist will land), the fist is there
// almost at once, and the long reel-in is the opening to attack. Getting close avoids the
// punches, so a player who comes too close sets off the spin: a danger disc fills, both arms
// swing out on their chains, and it spins for about two and a half turns while striding
// slowly at the player, then winds down. At half health it enrages: steam vents from the
// boiler, it walks and idles faster (enrageSpeed), and it gains the barrage, used at once and
// then on a cooldown: a run of quick chain punches from both arms in turn at spots near the
// player, thrown while it keeps walking in. Attack timings are in seconds here; the rig's
// drawn timelines are stretched to fit them, so the balance menu can retime each attack.
public class MechEnemy : Enemy
{
    enum State { Advance, Hold, Punch, Spin, Barrage }

    // One arm's punch in a barrage
    struct Strike
    {
        public bool active, landed;
        public float start;
        // Seconds from start to the fist landing (fitted to the beat)
        public float windup;
        public Vector2 target;
        public Telegraph line, disc;
    }

    [Header("Spacing")]
    [Tooltip("It stops walking and punches from here")]
    [SerializeField] float holdDistance = 6f;

    [Header("Chain punch")]
    [SerializeField] float punchCooldownMin = 1.2f;
    [SerializeField] float punchCooldownMax = 2f;
    [Tooltip("Seconds from the turret locking on to the fist landing")]
    [SerializeField] float punchWindup = MechRig.PunchHit;
    [Tooltip("Seconds reeling the chain back in before it can act again: the opening")]
    [SerializeField] float punchRecover = PunchDone - MechRig.PunchHit;
    [SerializeField] float punchMinDistance = 2.4f;
    [SerializeField] float punchDamage = 22f;
    [Tooltip("Radius of the impact where the fist lands")]
    [SerializeField] float punchRadius = 1f;
    [Tooltip("Half-width of the fist's path, which also hurts")]
    [SerializeField] float punchLane = 0.4f;

    [Header("Spin")]
    [Tooltip("A player this close sets off the spin")]
    [SerializeField] float spinTrigger = 3.2f;
    [Tooltip("Seconds the danger disc fills before the arms sweep")]
    [SerializeField] float spinWindup = MechRig.SpinStart;
    [Tooltip("Seconds it spins (about two and a half turns)")]
    [SerializeField] float spinDuration = MechRig.SpinStop - MechRig.SpinStart;
    [SerializeField] float spinRadius = 3.5f;
    [SerializeField] float spinDamage = 14f;
    [SerializeField] float spinHitInterval = 0.45f;
    [Tooltip("About half its walking speed")]
    [SerializeField] float spinSpeed = 0.55f;
    [SerializeField] float spinCooldown = 7f;

    [Header("Enrage (phase 2)")]
    [SerializeField] bool hasPhaseTwo = true;
    [Tooltip("Health fraction at which it enrages")]
    [SerializeField] float phaseTwoHealth = 0.5f;
    [Tooltip("Enraged, walking speed and the idle / walk animation are multiplied by this")]
    [SerializeField] float enrageSpeed = 1.25f;

    [Header("Barrage (enraged)")]
    [SerializeField] int barrageCount = 5;
    [Tooltip("Seconds between one punch starting and the next")]
    [SerializeField] float barrageInterval = 0.7f;
    [Tooltip("Seconds of warning before each fist lands")]
    [SerializeField] float barrageWindup = 0.75f;
    [Tooltip("After the first, punches aim up to this far from the player")]
    [SerializeField] float barrageScatter = 1.6f;
    [SerializeField] float barrageDamage = 16f;
    [SerializeField] float barrageRadius = 0.9f;
    [SerializeField] float barrageCooldown = 8f;
    [Tooltip("It keeps walking at the player while it punches, slower than its normal walk")]
    [SerializeField] float barrageWalkSpeed = 0.6f;

    // When the punch gives up the turret and the mech can act again (rig timeline)
    const float PunchDone = 3.6f;
    // Where a barrage punch's arm is back at rest on the punch timeline
    const float StrikeDone = 3.5f;
    // Steam vents from about the top of the torso
    const float SteamHeight = 2.9f;

    State state;
    float punchTimer;
    float spinTimer;
    float spinHitTimer;
    float barrageTimer;
    float steamTimer;
    int launched;
    bool enraged;
    readonly Strike[] strikes = new Strike[2];
    int arm = 1;
    Vector2 target;
    Vector2 legs = Vector2.up;
    bool landed;
    float punchFit, spinFit;
    Telegraph line, disc;
    MechRig mech;

    public bool InPhaseTwo => hasPhaseTwo && health != null && health.Current <= health.Max * phaseTwoHealth;
    public bool Enraged => enraged;
    public bool InBarrage => state == State.Barrage;

    float Tempo => enraged ? Mathf.Max(0.1f, enrageSpeed) : 1f;

    protected override void Awake() {
        base.Awake();
        mech = rig as MechRig;
    }

    void Start() {
        punchTimer = Random.Range(0.8f, punchCooldownMax);
        if (ToPlayer.sqrMagnitude > 0.01f)
            legs = ToPlayer.normalized;
    }

    protected override void ShowWalking(Vector2 direction) { Show(MechRig.Mode.Walk, 0f, direction); }

    protected override void Think(float dt) {
        punchTimer -= dt;
        spinTimer -= dt;
        barrageTimer -= dt;
        if (!enraged && InPhaseTwo)
            Enrage();
        if (enraged)
            Steam(dt);
        if (mech != null)
            mech.tempo = Tempo;
        Vector2 toPlayer = ToPlayer;
        float distance = toPlayer.magnitude;
        Vector2 forward = distance > 0.001f ? toPlayer / distance : legs;

        switch (state) {
            case State.Advance: {
                Vector2 direction = PathToPlayer();
                Move(direction * moveSpeed * Tempo);
                if (direction.sqrMagnitude > 0.01f)
                    legs = direction;
                FaceTowards(legs);
                Show(MechRig.Mode.Walk, 0f, forward);
                if (!TryAttack(distance) && distance <= holdDistance && HasLineOfFire(Player.transform.position))
                    SetState(ref state, State.Hold);
                break;
            }

            case State.Hold:
                Stop();
                Show(MechRig.Mode.Idle, 0f, forward);
                if (!TryAttack(distance) && stateTime > 0.5f && (distance > holdDistance + 1.5f || !HasLineOfFire(Player.transform.position)))
                    SetState(ref state, State.Advance);
                break;

            case State.Punch:
                Punch(forward, distance);
                break;

            case State.Spin:
                Spin(forward);
                break;

            case State.Barrage:
                Barrage(forward, distance);
                break;
        }
    }

    // Half health: the barrage is owed at once, and it vents
    void Enrage() {
        enraged = true;
        barrageTimer = 0f;
        steamTimer = 0f;
        Fx.Steam(Position, SteamHeight, 8, 0.7f);
        if (PlayerDistance < 12f)
            FollowCamera.Shake(0.1f, 0.2f);
    }

    // A little steam keeps leaking while it is enraged
    void Steam(float dt) {
        steamTimer -= dt;
        if (steamTimer > 0f)
            return;
        steamTimer = Random.Range(0.12f, 0.28f);
        Fx.Steam(Position, SteamHeight, 1, 0.45f);
    }

    bool TryAttack(float distance) {
        bool inReach = distance >= punchMinDistance && distance <= MechRig.MaxPunchRange && HasLineOfFire(Player.transform.position);
        if (spinTimer <= 0f && distance <= spinTrigger) {
            disc = Track(Telegraph.Disc(Position, spinRadius, telegraphColor));
            spinHitTimer = 0f;
            // The arms start sweeping when the warning is full: on the beat with enemy quantize
            spinFit = EnemyBeat.Fit(Mathf.Max(0.05f, spinWindup));
            SetState(ref state, State.Spin);
            return true;
        }
        if (enraged && barrageTimer <= 0f && inReach) {
            launched = 0;
            strikes[0] = strikes[1] = default;
            SetState(ref state, State.Barrage);
            return true;
        }
        if (punchTimer <= 0f && distance >= punchMinDistance && distance <= MechRig.MaxPunchRange && HasLineOfFire(Player.transform.position)) {
            landed = false;
            line = null;
            disc = null;
            target = Player.transform.position;
            // The fist lands at the end of the wind-up: on the beat with enemy quantize
            punchFit = EnemyBeat.Fit(punchWindup);
            SetState(ref state, State.Punch);
            return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- chain punch

    // Time on a rig timeline for an attack retimed to `windup` seconds up to `mark` and
    // `rest` seconds from there to `end`
    static float Retime(float time, float windup, float mark, float rest, float end) {
        windup = Mathf.Max(0.05f, windup);
        return time < windup ? time / windup * mark : mark + (time - windup) / Mathf.Max(0.05f, rest) * (end - mark);
    }

    void Punch(Vector2 forward, float distance) {
        float u = Retime(stateTime, punchFit, MechRig.PunchHit, punchRecover, PunchDone);
        Stop();
        // It aims for an area while the turret locks on, then that is the impact zone
        if (u < MechRig.PunchLock)
            target = Position + forward * Mathf.Clamp(distance, punchMinDistance, MechRig.MaxPunchRange);
        Vector2 offset = target - Position;
        Show(MechRig.Mode.Punch, u, offset.normalized);
        if (mech != null) {
            mech.punchArm = arm;
            mech.punchTarget = offset;
        }

        if (!landed && u >= 0.5f) {
            Vector2 start = Position + offset.normalized * 1.3f;
            if (line == null) {
                line = Track(Telegraph.Line(start, target, telegraphColor, 0.22f));
                disc = Track(Telegraph.Disc(target, punchRadius, telegraphColor));
            }
            float fill = Anim.Seg(u, 0.5f, MechRig.PunchFire);
            line.SetProgress(fill);
            disc.SetProgress(fill);
        }
        if (!landed && u >= MechRig.PunchHit) {
            landed = true;
            Untrack(line);
            Untrack(disc);
            if (PlayerWithin(target, punchRadius) || PlayerInLane(offset))
                HitPlayer(punchDamage, target);
            Fx.Ring(target, punchRadius * 1.2f, new Color(1f, 0.82f, 0.6f, 0.9f), 0.3f, 0.13f);
            Fx.Burst(target, new Color(0.6f, 0.55f, 0.5f, 0.8f), 6, 3f, 0.22f, 0.3f);
            GameAudio.PlayEnemy(EnemyVoice.Mech, target);
            if (PlayerDistance < 12f)
                FollowCamera.Shake(0.14f, 0.15f);
        }
        if (u >= PunchDone) {
            arm = -arm;
            punchTimer = Random.Range(punchCooldownMin, punchCooldownMax);
            SetState(ref state, State.Hold);
        }
    }

    // On the straight line the fist flies along
    bool PlayerInLane(Vector2 offset) {
        if (Player == null || Player.IsDead)
            return false;
        Vector2 direction = offset.normalized, toPlayer = ToPlayer;
        float along = Vector2.Dot(toPlayer, direction);
        return along > 1.3f && along < offset.magnitude && Mathf.Abs(Vector2.Dot(toPlayer, Perpendicular(direction))) <= punchLane + PlayerRadius * 0.6f;
    }

    // ---------------------------------------------------------------- spin

    void Spin(Vector2 forward) {
        // Rig time: the warning and the spin are retimed, the wind-down plays as drawn
        float windup = Mathf.Max(0.05f, spinFit), duration = Mathf.Max(0.1f, spinDuration);
        float u = stateTime < windup + duration
            ? Retime(stateTime, windup, MechRig.SpinStart, duration, MechRig.SpinStop)
            : MechRig.SpinStop + (stateTime - windup - duration);
        bool spinning = u >= MechRig.SpinStart && u < MechRig.SpinStop;
        if (spinning) {
            // Slow strides at the player, the danger disc moving with it
            Vector2 direction = PathToPlayer();
            Move(direction * spinSpeed);
            if (direction.sqrMagnitude > 0.01f)
                legs = direction;
            spinHitTimer -= Time.deltaTime;
            if (spinHitTimer <= 0f && PlayerWithin(Position, spinRadius - PlayerRadius)) {
                HitPlayer(spinDamage, Position);
                spinHitTimer = spinHitInterval;
            }
        }
        else
            Stop();
        FaceTowards(legs);
        Show(MechRig.Mode.Spin, u, forward);

        if (disc != null) {
            disc.transform.position = Ground.On(Position);
            disc.SetProgress(Anim.Seg(u, 0.1f, MechRig.SpinStart));
            if (u >= MechRig.SpinStop + 0.1f) {
                Untrack(disc);
                disc = null;
            }
        }
        if (u >= MechRig.SpinEnd) {
            spinTimer = spinCooldown;
            punchTimer = Mathf.Max(punchTimer, 0.6f);
            barrageTimer = Mathf.Max(barrageTimer, 0.6f);
            SetState(ref state, State.Hold);
        }
    }

    // ---------------------------------------------------------------- barrage

    void Barrage(Vector2 forward, float distance) {
        float t = stateTime;
        float interval = Mathf.Max(0.1f, barrageInterval);

        // It keeps coming, but not right on top of the player
        Vector2 direction = distance > punchMinDistance + 0.6f ? PathToPlayer() : Vector2.zero;
        Move(direction * barrageWalkSpeed);
        if (direction.sqrMagnitude > 0.01f)
            legs = direction;
        FaceTowards(legs);

        int next = arm > 0 ? 1 : 0;
        if (launched < barrageCount && t >= launched * interval && !strikes[next].active) {
            // The first goes for the player, the rest for spots round them
            Vector2 aim = (Vector2)Player.transform.position + (launched == 0 ? Vector2.zero : Random.insideUnitCircle * barrageScatter);
            Vector2 offset = aim - Position;
            float reach = Mathf.Clamp(offset.magnitude, punchMinDistance, MechRig.MaxPunchRange);
            offset = (offset.sqrMagnitude > 0.01f ? offset.normalized : forward) * reach;
            Vector2 target = Position + offset;
            strikes[next] = new Strike {
                active = true, start = t, target = target, windup = EnemyBeat.Fit(Mathf.Max(0.1f, barrageWindup)),
                line = Track(Telegraph.Line(Position + offset.normalized * 1.3f, target, telegraphColor, 0.22f)),
                disc = Track(Telegraph.Disc(target, barrageRadius, telegraphColor)),
            };
            if (mech != null)
                mech.barrageLead = arm;
            launched++;
            arm = -arm;
        }

        for (int i = 0; i < 2; i++) {
            ref Strike strike = ref strikes[i];
            if (!strike.active) {
                if (mech != null)
                    mech.barrageTime[i] = -1f;
                continue;
            }
            float age = t - strike.start;
            float windup = strike.windup;
            // Each arm punches every other time, so it has to be back before its next turn
            float reel = Mathf.Max(0.25f, 2f * interval - windup - 0.05f);
            Vector2 offset = strike.target - Position;
            if (mech != null) {
                mech.barrageTime[i] = Retime(age, windup, MechRig.PunchHit, reel, StrikeDone);
                mech.barrageTarget[i] = offset;
            }
            if (!strike.landed) {
                float fill = Mathf.Clamp01(age / windup);
                strike.line.SetProgress(fill);
                strike.disc.SetProgress(fill);
            }
            if (!strike.landed && age >= windup) {
                strike.landed = true;
                Untrack(strike.line);
                Untrack(strike.disc);
                if (PlayerWithin(strike.target, barrageRadius) || PlayerInLane(offset))
                    HitPlayer(barrageDamage, strike.target);
                Fx.Ring(strike.target, barrageRadius * 1.2f, new Color(1f, 0.82f, 0.6f, 0.9f), 0.25f, 0.11f);
                Fx.Burst(strike.target, new Color(0.6f, 0.55f, 0.5f, 0.8f), 5, 3f, 0.2f, 0.25f);
                GameAudio.PlayEnemy(EnemyVoice.Mech, strike.target);
                if (PlayerDistance < 12f)
                    FollowCamera.Shake(0.09f, 0.12f);
            }
            if (age >= windup + reel)
                strike.active = false;
        }

        Show(MechRig.Mode.Barrage, t, forward);
        if (mech != null)
            mech.barrageStride = direction.sqrMagnitude > 0.01f && barrageWalkSpeed > 0.05f ? 1f : 0f;

        if (launched >= barrageCount && !strikes[0].active && !strikes[1].active) {
            barrageTimer = barrageCooldown;
            punchTimer = Mathf.Max(punchTimer, 0.8f);
            SetState(ref state, State.Hold);
        }
    }

    void Show(MechRig.Mode mode, float time, Vector2 look) {
        if (mech == null)
            return;
        mech.mode = mode;
        mech.modeTime = time;
        mech.look = look;
    }
}
