using UnityEngine;

// Small ranged enemy. Keeps a medium distance, stands still to aim (line telegraph) and
// fires a short burst, then strafes sideways while its gun cools down, and repeats.
public class ShooterEnemy : Enemy
{
    enum State { Reposition, Aim, Shoot, Strafe }

    [Header("Spacing")]
    [SerializeField] float minDistance = 5f;
    [SerializeField] float maxDistance = 8f;
    [SerializeField] float repositionTimeout = 1.6f;

    [Header("Shooting")]
    [SerializeField] float aimTime = 0.55f;
    [SerializeField] int burstCount = 3;
    [SerializeField] float burstInterval = 0.14f;
    [SerializeField] float bulletSpeed = 8f;
    [SerializeField] float bulletDamage = 6f;
    [SerializeField] float bulletRadius = 0.15f;
    [SerializeField] Color bulletColor = new Color(1f, 0.55f, 0.2f);

    [Header("Strafe (cooldown)")]
    [SerializeField] float strafeTime = 1.1f;
    [SerializeField] float strafeSpeed = 3f;

    [Tooltip("Rotated to point at the player")]
    [SerializeField] Transform eye;

    State state;
    Vector2 aim = Vector2.right;
    float strafeSide = 1f;
    int shotsFired;
    float nextShot;
    Telegraph aimLine;

    void Start() {
        stateTime = Random.Range(0f, 0.8f);
    }

    protected override void Think(float dt) {
        Vector2 toPlayer = ToPlayer;
        float distance = toPlayer.magnitude;
        bool lineOfSight = HasClearPathTo(Player.transform.position);
        if (state != State.Shoot)
            aim = toPlayer.normalized;

        switch (state) {
            case State.Reposition:
                if (!lineOfSight)
                    Move(PathToPlayer() * moveSpeed);
                else if (distance < minDistance)
                    Move(Steer(-aim) * moveSpeed);
                else if (distance > maxDistance)
                    Move(PathToPlayer() * moveSpeed);
                else
                    BeginAim();

                if (state == State.Reposition && stateTime >= repositionTimeout && lineOfSight)
                    BeginAim();
                break;

            case State.Aim: {
                Stop();
                Vector2 muzzle = Muzzle;
                aimLine.SetLine(muzzle, muzzle + aim * Mathf.Min(distance, 9f));
                aimLine.SetProgress(stateTime / aimTime);
                if (!lineOfSight) {
                    Untrack(aimLine);
                    SetState(ref state, State.Reposition);
                }
                else if (stateTime >= aimTime) {
                    Untrack(aimLine);
                    shotsFired = 0;
                    nextShot = 0f;
                    SetState(ref state, State.Shoot);
                }
                break;
            }

            case State.Shoot:
                Stop();
                if (stateTime >= nextShot) {
                    // Each shot re-aims, so a burst follows a player who stands still
                    aim = toPlayer.normalized;
                    EnemyProjectile.Fire(Muzzle, aim * bulletSpeed, bulletDamage, bulletRadius, bulletColor, gameObject);
                    shotsFired++;
                    nextShot += burstInterval;
                }
                if (shotsFired >= burstCount) {
                    strafeSide = Random.value < 0.5f ? -1f : 1f;
                    SetState(ref state, State.Strafe);
                }
                break;

            case State.Strafe: {
                Vector2 side = Steer(Perpendicular(aim) * strafeSide);
                if (side.sqrMagnitude < 0.01f) {
                    strafeSide = -strafeSide;
                    side = Steer(Perpendicular(aim) * strafeSide);
                }
                // Drift back toward the preferred band while strafing
                Vector2 band = distance < minDistance ? -aim * 0.5f : distance > maxDistance ? aim * 0.5f : Vector2.zero;
                Move((side + band).normalized * strafeSpeed);
                if (stateTime >= strafeTime)
                    SetState(ref state, State.Reposition);
                break;
            }
        }

        if (eye != null)
            eye.localPosition = (Vector3)(aim * 0.14f);
        if (body != null && Mathf.Abs(aim.x) > 0.1f)
            body.flipX = aim.x < 0f;
    }

    Vector2 Muzzle => Position + aim * (radius + 0.15f);

    void BeginAim() {
        aimLine = Track(Telegraph.Line(Muzzle, Muzzle + aim * 3f, new Color(telegraphColor.r, telegraphColor.g, telegraphColor.b, 0.6f), 0.05f));
        SetState(ref state, State.Aim);
    }

    protected override Color TintedBodyColor() =>
        state == State.Aim ? Color.Lerp(BaseBodyColor, bulletColor, stateTime / aimTime * 0.6f) : BaseBodyColor;
}
