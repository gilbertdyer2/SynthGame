using UnityEngine;

// MB-1 trombone mech, the miniboss. Slow on its feet but its torso snaps round on the turret
// to follow the player. It walks into range and throws chain punches: the turret locks on,
// the arm ratchets up (a line and a disc warn where the fist will land), the fist is there
// almost at once, and the long reel-in is the opening to attack. Getting close avoids the
// punches, so below half health (phase 2) a player who comes too close sets off the spin:
// a danger disc fills, both arms swing out on their chains, and it spins for about two and a
// half turns while striding slowly at the player, then winds down.
public class MechEnemy : Enemy
{
    enum State { Advance, Hold, Punch, Spin }

    [Header("Spacing")]
    [Tooltip("It stops walking and punches from here")]
    [SerializeField] float holdDistance = 6f;

    [Header("Chain punch")]
    [SerializeField] float punchCooldownMin = 1.2f;
    [SerializeField] float punchCooldownMax = 2f;
    [SerializeField] float punchMinDistance = 2.4f;
    [SerializeField] float punchDamage = 22f;
    [Tooltip("Radius of the impact where the fist lands")]
    [SerializeField] float punchRadius = 1f;
    [Tooltip("Half-width of the fist's path, which also hurts")]
    [SerializeField] float punchLane = 0.4f;

    [Header("Spin (phase 2)")]
    [SerializeField] bool hasPhaseTwo = true;
    [Tooltip("Health fraction at which phase 2 begins")]
    [SerializeField] float phaseTwoHealth = 0.5f;
    [Tooltip("A player this close sets off the spin")]
    [SerializeField] float spinTrigger = 3.2f;
    [SerializeField] float spinRadius = 3.5f;
    [SerializeField] float spinDamage = 14f;
    [SerializeField] float spinHitInterval = 0.45f;
    [Tooltip("About half its walking speed")]
    [SerializeField] float spinSpeed = 0.55f;
    [SerializeField] float spinCooldown = 7f;

    // When the punch gives up the turret and the mech can act again
    const float PunchDone = 3.6f;

    State state;
    float punchTimer;
    float spinTimer;
    float spinHitTimer;
    int arm = 1;
    Vector2 target;
    Vector2 legs = Vector2.up;
    bool landed;
    Telegraph line, disc;
    MechRig mech;

    public bool InPhaseTwo => hasPhaseTwo && health != null && health.Current <= health.Max * phaseTwoHealth;

    protected override void Awake() {
        base.Awake();
        mech = rig as MechRig;
    }

    void Start() {
        punchTimer = Random.Range(0.8f, punchCooldownMax);
        if (ToPlayer.sqrMagnitude > 0.01f)
            legs = ToPlayer.normalized;
    }

    protected override void Think(float dt) {
        punchTimer -= dt;
        spinTimer -= dt;
        Vector2 toPlayer = ToPlayer;
        float distance = toPlayer.magnitude;
        Vector2 forward = distance > 0.001f ? toPlayer / distance : legs;

        switch (state) {
            case State.Advance: {
                Vector2 direction = PathToPlayer();
                Move(direction * moveSpeed);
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
        }
    }

    bool TryAttack(float distance) {
        if (InPhaseTwo && spinTimer <= 0f && distance <= spinTrigger) {
            disc = Track(Telegraph.Disc(Position, spinRadius, telegraphColor));
            spinHitTimer = 0f;
            SetState(ref state, State.Spin);
            return true;
        }
        if (punchTimer <= 0f && distance >= punchMinDistance && distance <= MechRig.MaxPunchRange && HasLineOfFire(Player.transform.position)) {
            landed = false;
            line = null;
            disc = null;
            target = Player.transform.position;
            SetState(ref state, State.Punch);
            return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- chain punch

    void Punch(Vector2 forward, float distance) {
        float u = stateTime;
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
        float u = stateTime;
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
