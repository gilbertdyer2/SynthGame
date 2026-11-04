using UnityEngine;

// "Normal" melee enemy. Paths toward the player and loosely holds a short distance;
// when its attack is ready it walks in, winds up (wedge telegraph), swings, then backs
// off a little. It never runs from a player who walks up to it: being close just makes
// it attack sooner.
public class GruntEnemy : Enemy
{
    enum State { Approach, Hold, Close, Windup, Swing, Recover, BackOff }

    [Header("Spacing")]
    [SerializeField] float holdMin = 2.5f;
    [SerializeField] float holdMax = 4.5f;
    [SerializeField] float orbitSpeed = 1.1f;

    [Header("Attack")]
    [SerializeField] float attackCooldownMin = 1.3f;
    [SerializeField] float attackCooldownMax = 2.3f;
    [SerializeField] float closeSpeed = 4.6f;
    [SerializeField] float attackRange = 1.3f;
    [SerializeField] float windupTime = 0.45f;
    [SerializeField] float swingRadius = 1.75f;
    [SerializeField] float swingAngle = 110f;
    [SerializeField] float damage = 12f;
    [SerializeField] float lungeSpeed = 4f;
    [SerializeField] float recoverTime = 0.4f;
    [SerializeField] float backOffTime = 0.6f;
    [SerializeField] float backOffSpeed = 2.6f;

    [Tooltip("Pivot of the club sprite, rotated to show the swing")]
    [SerializeField] Transform weaponPivot;

    State state;
    float cooldown;
    float orbitSide = 1f;
    Vector2 aim = Vector2.right;
    Telegraph wedge;
    bool swung;

    void Start() {
        cooldown = Random.Range(0.6f, attackCooldownMax);
        orbitSide = Random.value < 0.5f ? -1f : 1f;
    }

    protected override void Think(float dt) {
        float distance = PlayerDistance;
        // Close players make it attack sooner rather than flee
        cooldown -= dt * (distance < holdMin ? 2f : 1f);

        switch (state) {
            case State.Approach:
                Face(ToPlayer);
                Move(PathToPlayer() * moveSpeed);
                if (distance <= holdMax && HasClearPathTo(Player.transform.position))
                    SetState(ref state, State.Hold);
                else if (cooldown <= 0f && distance < holdMax + 2f)
                    SetState(ref state, State.Close);
                break;

            case State.Hold:
                Face(ToPlayer);
                // Drift sideways a little so it doesn't stand like a post
                Move(Steer(Perpendicular(ToPlayer.normalized) * orbitSide) * orbitSpeed);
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
                if (distance <= attackRange)
                    BeginWindup();
                else if (stateTime > 1.8f) {
                    cooldown = 0.5f;
                    SetState(ref state, State.Approach);
                }
                break;

            case State.Windup: {
                Stop();
                // Track for most of the windup, then commit so the swing can be dodged
                if (stateTime < windupTime * 0.6f)
                    aim = ToPlayer.normalized;
                float t = stateTime / windupTime;
                wedge.SetWedge(Position, aim, swingAngle);
                wedge.SetProgress(t);
                PoseWeapon(-70f * EaseOut(t));
                if (stateTime >= windupTime) {
                    Untrack(wedge);
                    swung = false;
                    SetState(ref state, State.Swing);
                }
                break;
            }

            case State.Swing: {
                if (!swung) {
                    swung = true;
                    Launch(aim * lungeSpeed);
                    if (PlayerInSwing())
                        HitPlayer(damage, Position + aim * swingRadius * 0.6f);
                    Fx.Ring(Position + aim * 0.8f, 0.5f, new Color(1f, 0.9f, 0.7f, 0.6f), 0.15f, 0.06f);
                }
                float t = Mathf.Clamp01(stateTime / 0.1f);
                PoseWeapon(Mathf.Lerp(-70f, 80f, t));
                if (stateTime >= 0.12f)
                    SetState(ref state, State.Recover);
                break;
            }

            case State.Recover:
                Stop();
                PoseWeapon(Mathf.Lerp(80f, 0f, stateTime / recoverTime));
                if (stateTime >= recoverTime)
                    SetState(ref state, State.BackOff);
                break;

            case State.BackOff:
                Face(ToPlayer);
                Move(Steer(-ToPlayer.normalized) * backOffSpeed);
                if (stateTime >= backOffTime) {
                    cooldown = Random.Range(attackCooldownMin, attackCooldownMax);
                    SetState(ref state, State.Hold);
                }
                break;
        }
    }

    void BeginWindup() {
        aim = ToPlayer.normalized;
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
        if (direction.sqrMagnitude > 0.0001f && state != State.Windup && state != State.Swing && state != State.Recover)
            aim = direction.normalized;
        if (state == State.Approach || state == State.Hold || state == State.Close || state == State.BackOff)
            PoseWeapon(0f);
        if (body != null && Mathf.Abs(aim.x) > 0.1f)
            body.flipX = aim.x < 0f;
    }

    void PoseWeapon(float swingDegrees) {
        if (weaponPivot == null)
            return;
        float baseAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        weaponPivot.localRotation = Quaternion.Euler(0f, 0f, baseAngle + swingDegrees);
    }

    protected override Color TintedBodyColor() =>
        state == State.Windup ? Color.Lerp(BaseBodyColor, telegraphColor, 0.5f * stateTime / windupTime) : BaseBodyColor;

    static float EaseOut(float t) => 1f - (1f - t) * (1f - t);
}
