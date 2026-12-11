using UnityEngine;

// E-3 cornet swarmer (the old "grunt"). Small, weak and fast, and it comes in packs. Scurries
// toward the player and loosely holds a short distance; when its attack is ready it runs in,
// rears back on one leg (small wedge telegraph), jabs with a bell kick and a short lunge, then
// backs off. It never runs from a player who walks up to it: being close just makes it
// attack sooner.
public class GruntEnemy : Enemy
{
    enum State { Approach, Hold, Close, Windup, Swing, Recover, BackOff }

    [Header("Spacing")]
    [SerializeField] float holdMin = 2f;
    [SerializeField] float holdMax = 3.6f;
    [SerializeField] float orbitSpeed = 1.6f;

    [Header("Jab")]
    [SerializeField] float attackCooldownMin = 1f;
    [SerializeField] float attackCooldownMax = 1.9f;
    [SerializeField] float closeSpeed = 5.6f;
    [SerializeField] float attackRange = 1.15f;
    [Tooltip("Rear-up before the kick: 3 frames at 12 fps, plus one to read it")]
    [SerializeField] float windupTime = 0.3f;
    [SerializeField] float swingRadius = 0.9f;
    [SerializeField] float swingAngle = 70f;
    [SerializeField] float damage = 5f;
    [SerializeField] float lungeSpeed = 3.5f;
    [SerializeField] float recoverTime = 0.35f;
    [SerializeField] float backOffTime = 0.6f;
    [SerializeField] float backOffSpeed = 3.2f;

    const float SwingTime = 0.1f;

    State state;
    float cooldown;
    float orbitSide = 1f;
    Vector2 aim = Vector2.right;
    Telegraph wedge;
    bool swung;
    float windup;
    CornetRig cornet;

    protected override void Awake() {
        base.Awake();
        cornet = rig as CornetRig;
    }

    void Start() {
        cooldown = Random.Range(0.6f, attackCooldownMax);
        orbitSide = Random.value < 0.5f ? -1f : 1f;
    }

    protected override void ShowWalking(Vector2 direction) { Show(CornetRig.Mode.Move); }

    protected override void Think(float dt) {
        float distance = PlayerDistance;
        // Close players make it attack sooner rather than flee
        cooldown -= dt * (distance < holdMin ? 2f : 1f);

        switch (state) {
            case State.Approach:
                Face(ToPlayer);
                Move(PathToPlayer() * moveSpeed);
                Show(CornetRig.Mode.Move);
                if (distance <= holdMax && HasClearPathTo(Player.transform.position))
                    SetState(ref state, State.Hold);
                else if (cooldown <= 0f && distance < holdMax + 2f)
                    SetState(ref state, State.Close);
                break;

            case State.Hold:
                Face(ToPlayer);
                // Drift sideways a little so it doesn't stand like a post
                Move(Steer(Perpendicular(ToPlayer.normalized) * orbitSide) * orbitSpeed);
                Show(CornetRig.Mode.Move);
                if (stateTime > 1.5f) {
                    orbitSide = -orbitSide;
                    stateTime = 0f;
                }
                if (cooldown <= 0f)
                    SetState(ref state, State.Close);
                else if (distance > holdMax + 1f || !HasClearPathTo(Player.transform.position))
                    SetState(ref state, State.Approach);
                break;

            case State.Close:
                Face(ToPlayer);
                Move(PathToPlayer() * closeSpeed);
                Show(CornetRig.Mode.Move);
                if (distance <= attackRange)
                    BeginWindup();
                else if (stateTime > 1.8f) {
                    cooldown = 0.5f;
                    SetState(ref state, State.Approach);
                }
                break;

            case State.Windup: {
                Stop();
                // Track for most of the windup, then commit so the jab can be dodged
                if (stateTime < windup * 0.6f)
                    aim = ToPlayer.normalized;
                FaceTowards(aim);
                wedge.SetWedge(Position, aim, swingAngle);
                wedge.SetProgress(stateTime / windup);
                Show(CornetRig.Mode.Kick, stateTime / windup * 0.3f);
                if (stateTime >= windup) {
                    Untrack(wedge);
                    swung = false;
                    SetState(ref state, State.Swing);
                }
                break;
            }

            case State.Swing:
                if (!swung) {
                    swung = true;
                    Launch(aim * lungeSpeed);
                    GameAudio.PlayEnemy(EnemyVoice.Cornet, Position);
                    if (PlayerInSwing())
                        HitPlayer(damage, Position + aim * swingRadius * 0.6f);
                    Fx.Burst(Position + aim * 0.55f, new Color(0.89f, 0.89f, 0.93f, 0.8f), 3, 1.2f, 0.14f, 0.2f);
                }
                Show(CornetRig.Mode.Kick, 0.3f + stateTime);
                if (stateTime >= SwingTime)
                    SetState(ref state, State.Recover);
                break;

            case State.Recover:
                Stop();
                Show(CornetRig.Mode.Kick, 0.3f + SwingTime + stateTime);
                if (stateTime >= recoverTime)
                    SetState(ref state, State.BackOff);
                break;

            case State.BackOff:
                Face(ToPlayer);
                Move(Steer(-ToPlayer.normalized) * backOffSpeed);
                Show(CornetRig.Mode.Retreat);
                if (stateTime >= backOffTime) {
                    cooldown = Random.Range(attackCooldownMin, attackCooldownMax);
                    SetState(ref state, State.Hold);
                }
                break;
        }
    }

    void BeginWindup() {
        aim = ToPlayer.normalized;
        // The kick lands at the end of the wind-up: on the beat with enemy quantize
        windup = EnemyBeat.Fit(windupTime);
        wedge = Track(Telegraph.Wedge(Position, aim, swingRadius, swingAngle, telegraphColor));
        SetState(ref state, State.Windup);
    }

    bool PlayerInSwing() {
        if (!PlayerWithin(Position, swingRadius))
            return false;
        Vector2 toPlayer = ToPlayer;
        return toPlayer.sqrMagnitude < 0.3f || Vector2.Angle(aim, toPlayer) <= swingAngle * 0.5f + 10f;
    }

    void Face(Vector2 direction) {
        if (direction.sqrMagnitude > 0.0001f)
            aim = direction.normalized;
        FaceTowards(aim);
    }

    void Show(CornetRig.Mode mode, float time = 0f) {
        if (cornet == null)
            return;
        cornet.mode = mode;
        cornet.modeTime = time;
    }
}
