using UnityEngine;

// Weak, fast flyer. Weaves toward the player with the odd quick side-lunge, and attacks
// by winding up (pulling back, glowing, with a line telegraph) then dashing through the
// player's position. It only deals damage during the dash.
public class FlyerEnemy : Enemy
{
    enum State { Chase, Lunge, Windup, Dash, Recover }

    [Header("Chase")]
    [SerializeField] float weaveAmplitude = 0.6f;
    [SerializeField] float weaveFrequency = 1.3f;
    [SerializeField] float lungeIntervalMin = 1.1f;
    [SerializeField] float lungeIntervalMax = 2.4f;
    [SerializeField] float lungeSpeed = 9f;
    [SerializeField] float lungeTime = 0.2f;

    [Header("Dash attack")]
    [SerializeField] float attackRange = 4f;
    [SerializeField] float attackCooldownMin = 1.2f;
    [SerializeField] float attackCooldownMax = 2f;
    [SerializeField] float windupTime = 0.45f;
    [SerializeField] float dashSpeed = 13f;
    [SerializeField] float dashTime = 0.32f;
    [SerializeField] float damage = 8f;
    [SerializeField] float recoverTime = 0.55f;

    [SerializeField] Transform[] wings;

    State state;
    float lungeTimer;
    float cooldown;
    float weavePhase;
    Vector2 lungeDirection;
    Vector2 dashDirection;
    bool dashHit;
    Telegraph line;

    void Start() {
        lungeTimer = Random.Range(lungeIntervalMin, lungeIntervalMax);
        cooldown = Random.Range(0.5f, attackCooldownMax);
        weavePhase = Random.value * 10f;
    }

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
                // Hover at the edge of dash range rather than flying into the player
                float speed = distance < attackRange * 0.6f ? moveSpeed * 0.4f : moveSpeed;
                Move(direction * speed);

                if (cooldown <= 0f && distance <= attackRange && HasClearPathTo(Player.transform.position))
                    BeginWindup();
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
                if (stateTime >= lungeTime)
                    SetState(ref state, State.Chase);
                break;

            case State.Windup: {
                // Pull back slightly; aim locks at the end of the windup
                Move(-forward * 1.5f);
                float t = stateTime / windupTime;
                dashDirection = forward;
                line.SetLine(Position, Position + forward * dashSpeed * dashTime);
                line.SetProgress(t);
                if (stateTime >= windupTime) {
                    Untrack(line);
                    dashHit = false;
                    Launch(dashDirection * dashSpeed);
                    SetState(ref state, State.Dash);
                }
                break;
            }

            case State.Dash:
                Move(dashDirection * dashSpeed);
                if (!dashHit && PlayerWithin(Position, radius + 0.1f))
                    dashHit = HitPlayer(damage, Position);
                if (stateTime >= dashTime) {
                    Move(dashDirection * 2f);
                    SetState(ref state, State.Recover);
                }
                break;

            case State.Recover:
                Move(Vector2.MoveTowards(rb.velocity, Vector2.zero, dt * 10f));
                if (stateTime >= recoverTime) {
                    cooldown = Random.Range(attackCooldownMin, attackCooldownMax);
                    SetState(ref state, State.Chase);
                }
                break;
        }

        if (body != null && Mathf.Abs(rb.velocity.x) > 0.2f)
            body.flipX = rb.velocity.x < 0f;
        FlapWings();
    }

    void BeginWindup() {
        line = Track(Telegraph.Line(Position, Position + ToPlayer.normalized * dashSpeed * dashTime, telegraphColor, 0.14f));
        SetState(ref state, State.Windup);
    }

    void FlapWings() {
        if (wings == null)
            return;
        float rate = state == State.Windup ? 30f : 18f;
        float flap = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * rate));
        foreach (var wing in wings) {
            if (wing != null)
                wing.localScale = new Vector3(wing.localScale.x, Mathf.Abs(wing.localScale.x) * flap * 0.6f, 1f);
        }
    }

    protected override Vector3 VisualScale() {
        // Bob, and jitter while winding up
        Vector3 scale = visualBaseScale;
        if (state == State.Windup)
            scale *= 1f + 0.12f * Mathf.Sin(stateTime * 60f);
        return scale;
    }

    protected override Color TintedBodyColor() =>
        state == State.Windup || state == State.Dash ? Color.Lerp(BaseBodyColor, telegraphColor, 0.6f) : BaseBodyColor;
}
