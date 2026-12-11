using UnityEngine;

// E-2 nyatiti flyer (the old "flyer"). Weak and fast; weaves toward the player with the odd
// quick side-lunge and attacks with a curved swoop that is hard to predict: it stops and
// rears (the cue, with dots on the ground showing the curve), dives along the curve through
// where the player stood, brakes and is briefly still, then turns back. It only deals damage
// during the dive; the cue and the brake are the moments to hit it.
public class FlyerEnemy : Enemy
{
    enum State { Chase, Lunge, Cue, Dive, Brake, Turn }

    [Header("Chase")]
    [SerializeField] float weaveAmplitude = 0.6f;
    [SerializeField] float weaveFrequency = 1.3f;
    [SerializeField] float lungeIntervalMin = 1.1f;
    [SerializeField] float lungeIntervalMax = 2.4f;
    [SerializeField] float lungeSpeed = 9f;
    [SerializeField] float lungeTime = 0.2f;

    [Header("Swoop")]
    [SerializeField] float attackRange = 4.5f;
    [SerializeField] float attackCooldownMin = 1.2f;
    [SerializeField] float attackCooldownMax = 2f;
    [Tooltip("11 frames at 12 fps: stops, rears, wings snap up, claws unfold")]
    [SerializeField] float cueTime = 0.9f;
    [Tooltip("8 frames along the curve")]
    [SerializeField] float diveTime = 0.65f;
    [SerializeField] float brakeTime = 0.75f;
    [SerializeField] float turnTime = 0.6f;
    [SerializeField] float damage = 8f;
    [Tooltip("How far past the player the swoop ends, at least")]
    [SerializeField] float swoopThrough = 2.4f;
    [Tooltip("How far to the side of the straight line the swoop ends: the bend of the curve")]
    [SerializeField] float swoopBend = 2.2f;

    const int DotCount = 12;

    State state;
    float lungeTimer;
    float cooldown;
    float weavePhase;
    Vector2 lungeDirection;
    Vector2 from, through, to, control;
    float bendSide = 1f;
    bool diveHit;
    float cue;
    Telegraph dots;
    readonly Vector2[] dotPoints = new Vector2[DotCount];
    NyatitiRig nyatiti;

    protected override void Awake() {
        base.Awake();
        nyatiti = rig as NyatitiRig;
    }

    void Start() {
        lungeTimer = Random.Range(lungeIntervalMin, lungeIntervalMax);
        cooldown = Random.Range(0.5f, attackCooldownMax);
        weavePhase = Random.value * 10f;
    }

    protected override void ShowWalking(Vector2 direction) { Show(NyatitiRig.Mode.Move); }

    protected override void Think(float dt) {
        cooldown -= dt;
        Vector2 toPlayer = ToPlayer;
        float distance = toPlayer.magnitude;
        Vector2 forward = distance > 0.001f ? toPlayer / distance : Vector2.right;

        switch (state) {
            case State.Chase: {
                lungeTimer -= dt;
                Vector2 weave = Perpendicular(forward) * Mathf.Sin((Time.time + weavePhase) * weaveFrequency * Mathf.PI * 2f) * weaveAmplitude;
                Vector2 direction = (PathToPlayer() + weave).normalized;
                // Hover at the edge of swoop range rather than flying into the player
                bool near = distance < attackRange * 0.6f;
                Move(direction * (near ? moveSpeed * 0.4f : moveSpeed));
                FaceTowards(near ? forward : direction);
                Show(near ? NyatitiRig.Mode.Hover : NyatitiRig.Mode.Move);

                if (cooldown <= 0f && distance <= attackRange && HasClearPathTo(Player.transform.position))
                    BeginCue();
                else if (lungeTimer <= 0f) {
                    lungeDirection = Steer(Perpendicular(forward) * (Random.value < 0.5f ? -1f : 1f));
                    if (lungeDirection.sqrMagnitude > 0f) {
                        Launch(lungeDirection * lungeSpeed);
                        SetState(ref state, State.Lunge);
                    }
                    lungeTimer = Random.Range(lungeIntervalMin, lungeIntervalMax);
                }
                break;
            }

            case State.Lunge:
                Move(lungeDirection * lungeSpeed);
                Show(NyatitiRig.Mode.Move);
                if (stateTime >= lungeTime)
                    SetState(ref state, State.Chase);
                break;

            case State.Cue:
                Stop();
                // The curve follows the player for most of the cue, then is set
                if (stateTime < cue * 0.65f)
                    PlanSwoop();
                dots.SetDots(dotPoints);
                dots.SetProgress(Mathf.Clamp01((stateTime - 0.1f) / (cue - 0.15f)));
                FaceTowards(Tangent(0f));
                Show(NyatitiRig.Mode.Cue, stateTime / cue * cueTime);
                if (stateTime >= cue) {
                    Untrack(dots);
                    diveHit = false;
                    GameAudio.PlayEnemy(EnemyVoice.Nyatiti, Position);
                    SetState(ref state, State.Dive);
                }
                break;

            case State.Dive: {
                float x = Mathf.Clamp01(stateTime / diveTime), s = Anim.Sm(x);
                // Ride the curve: its own speed plus a pull back onto it (walls can knock it off)
                Vector2 along = Derivative(s) * (6f * x * (1f - x) / diveTime);
                Launch(along + (Point(s) - Position) * 8f);
                FaceTowards(Tangent(s));
                Show(NyatitiRig.Mode.Dive, stateTime, s);
                if (!diveHit && PlayerWithin(Position, radius + 0.1f))
                    diveHit = HitPlayer(damage, Position);
                if (stateTime >= diveTime) {
                    Move(Tangent(1f) * 2f);
                    SetState(ref state, State.Brake);
                }
                break;
            }

            case State.Brake:
                Move(Vector2.MoveTowards(rb.velocity, Vector2.zero, dt * 10f));
                Show(NyatitiRig.Mode.Brake, stateTime);
                if (stateTime >= brakeTime)
                    SetState(ref state, State.Turn);
                break;

            case State.Turn: {
                Stop();
                // Round to face the player again in three jerks
                float turn = Anim.Stepped(Mathf.Clamp01(stateTime / (turnTime * 0.85f)), 3);
                Vector2 was = Tangent(1f);
                FaceTowards(Rotate(was, Vector2.SignedAngle(was, forward) * turn));
                Show(NyatitiRig.Mode.Hover);
                if (stateTime >= turnTime) {
                    cooldown = Random.Range(attackCooldownMin, attackCooldownMax);
                    SetState(ref state, State.Chase);
                }
                break;
            }
        }
    }

    void BeginCue() {
        bendSide = Random.value < 0.5f ? -1f : 1f;
        // It passes through the player halfway along the dive: on the beat with enemy quantize
        cue = Mathf.Max(0.2f, EnemyBeat.Fit(cueTime + diveTime * 0.5f) - diveTime * 0.5f);
        PlanSwoop();
        dots = Track(Telegraph.Dots(DotCount, 0.13f, telegraphColor));
        dots.SetDots(dotPoints);
        SetState(ref state, State.Cue);
    }

    // A quadratic curve from here through the player to a point beyond and to one side
    void PlanSwoop() {
        from = Position;
        through = Player.transform.position;
        Vector2 line = through - from;
        float length = line.magnitude;
        Vector2 direction = length > 0.01f ? line / length : Vector2.right;
        Vector2 beyond = direction * Mathf.Max(length, swoopThrough) + Perpendicular(direction) * bendSide * swoopBend;
        // Stop short of walls
        float clear = Obstacles.CircleCast(through, radius * 0.9f, beyond.normalized, beyond.magnitude);
        to = through + beyond.normalized * Mathf.Max(0.5f, clear - 0.1f);
        control = 2f * through - (from + to) * 0.5f;
        for (int k = 0; k < DotCount; k++)
            dotPoints[k] = Point((k + 1) / (DotCount + 0.5f));
    }

    Vector2 Point(float s) => (1f - s) * (1f - s) * from + 2f * s * (1f - s) * control + s * s * to;
    Vector2 Derivative(float s) => 2f * (1f - s) * (control - from) + 2f * s * (to - control);
    Vector2 Tangent(float s) {
        Vector2 d = Derivative(s);
        return d.sqrMagnitude > 1e-6f ? d.normalized : Vector2.right;
    }

    void Show(NyatitiRig.Mode mode, float time = 0f, float progress = 0f) {
        if (nyatiti == null)
            return;
        nyatiti.mode = mode;
        nyatiti.modeTime = time;
        nyatiti.progress = progress;
    }
}
