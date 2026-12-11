using UnityEngine;

// E-4 bassoon shooter (the old "shooter"). Keeps a medium distance on springy hops, stands
// still to inhale (the tone holes above its mouth light one by one as a charge meter and a
// line shows the shot), fires one air burst, is knocked back a hop by the recoil, then
// strafes while it gets its breath back. Backs off when the player comes close.
public class ShooterEnemy : Enemy
{
    enum State { Reposition, Aim, Recoil, Strafe }

    [Header("Spacing")]
    [SerializeField] float minDistance = 5f;
    [SerializeField] float maxDistance = 8f;
    [SerializeField] float repositionTimeout = 1.6f;

    [Header("Shooting")]
    [Tooltip("The inhale: 13 frames at 12 fps")]
    [SerializeField] float aimTime = 1.05f;
    [SerializeField] float bulletSpeed = 9f;
    [SerializeField] float bulletDamage = 12f;
    [SerializeField] float bulletRadius = 0.2f;
    [SerializeField] Color bulletColor = new Color(0.89f, 0.31f, 0.3f);
    [SerializeField] float recoilSpeed = 2.2f;
    [SerializeField] float recoilTime = 0.35f;

    [Header("Strafe (cooldown)")]
    [SerializeField] float strafeTime = 1.1f;
    [SerializeField] float strafeSpeed = 3f;

    // The rig's shoot timeline fires at 1.1 s
    const float RigFireTime = 1.1f;

    State state;
    Vector2 aim = Vector2.right;
    float strafeSide = 1f;
    Telegraph aimLine;
    float fireTime;
    BassoonRig bassoon;

    protected override void Awake() {
        base.Awake();
        bassoon = rig as BassoonRig;
    }

    void Start() {
        stateTime = Random.Range(0f, 0.8f);
    }

    protected override void ShowWalking(Vector2 direction) { Show(BassoonRig.Mode.Move); }

    protected override void Think(float dt) {
        Vector2 toPlayer = ToPlayer;
        float distance = toPlayer.magnitude;
        bool lineOfSight = HasLineOfFire(Player.transform.position);
        if (state != State.Recoil)
            aim = toPlayer.normalized;
        FaceTowards(aim);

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
                Show(BassoonRig.Mode.Move);

                if (state == State.Reposition && stateTime >= repositionTimeout && lineOfSight)
                    BeginAim();
                break;

            case State.Aim: {
                Stop();
                Vector2 muzzle = Muzzle;
                aimLine.SetLine(muzzle, muzzle + aim * Mathf.Min(distance, 9f));
                aimLine.SetProgress(stateTime / fireTime);
                Show(BassoonRig.Mode.Shoot, Mathf.Min(1f, stateTime / fireTime) * RigFireTime);
                if (!lineOfSight) {
                    Untrack(aimLine);
                    SetState(ref state, State.Reposition);
                }
                else if (stateTime >= fireTime) {
                    Untrack(aimLine);
                    EnemyProjectile.Fire(Muzzle, aim * bulletSpeed, bulletDamage, bulletRadius, bulletColor, gameObject, BassoonRig.MouthHeight);
                    Fx.Burst(Muzzle, new Color(0.89f, 0.89f, 0.93f, 0.7f), 3, 1.5f, 0.16f, 0.2f);
                    GameAudio.PlayEnemy(EnemyVoice.Bassoon, Position);
                    // The recoil hop
                    Launch(-aim * recoilSpeed);
                    SetState(ref state, State.Recoil);
                }
                break;
            }

            case State.Recoil:
                Move(-aim * recoilSpeed * Mathf.Clamp01(1f - stateTime / recoilTime));
                Show(BassoonRig.Mode.Shoot, RigFireTime + stateTime);
                if (stateTime >= recoilTime + 0.25f) {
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
                Show(BassoonRig.Mode.Move);
                if (stateTime >= strafeTime)
                    SetState(ref state, State.Reposition);
                break;
            }
        }
    }

    Vector2 Muzzle => Position + aim * (radius + 0.3f);

    void BeginAim() {
        // The shot leaves at the end of the inhale: on the beat with enemy quantize
        fireTime = EnemyBeat.Fit(aimTime);
        aimLine = Track(Telegraph.Line(Muzzle, Muzzle + aim * 3f, new Color(telegraphColor.r, telegraphColor.g, telegraphColor.b, 0.7f), 0.07f));
        SetState(ref state, State.Aim);
    }

    void Show(BassoonRig.Mode mode, float time = 0f) {
        if (bassoon == null)
            return;
        bassoon.mode = mode;
        bassoon.modeTime = time;
    }
}
