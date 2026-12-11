using UnityEngine;

// E-1 sousaphone stomper (the old "stomper"). A slow tank. It plods toward the player on a
// stomping walk; once close it rears up (the landing zone is telegraphed), hops and slams
// down with a shockwave, then recovers. When the player stands still for a while, or it has
// not managed a stomp for some time, it uses the air blast instead: it bows forward to level
// the horn on its back at the player, charges (a long, narrow wedge warns of it) and fires.
public class StomperEnemy : Enemy
{
    enum State { Walk, Lift, Hop, Rest, Blast }

    [Header("Stomp")]
    [SerializeField] float restTime = 0.55f;
    [Tooltip("Rear-up before the hop: 9 frames at 12 fps")]
    [SerializeField] float liftTime = 0.72f;
    [SerializeField] float hopTime = 0.3f;
    [SerializeField] float stompDistance = 1.7f;
    [SerializeField] float shockRadius = 2f;
    [SerializeField] float damage = 15f;
    [Tooltip("It starts a stomp when the player is this close")]
    [SerializeField] float stompRange = 3f;

    [Header("Air blast")]
    [SerializeField] float blastRange = 8.5f;
    [Tooltip("Degrees either side of the aim")]
    [SerializeField] float blastHalfAngle = 11.5f;
    [SerializeField] float blastMinDistance = 3.5f;
    [SerializeField] float blastDamage = 24f;
    [SerializeField] float blastCooldown = 9f;
    [Tooltip("Seconds from starting the bow to the blast; the rig's timeline is stretched to fit")]
    [SerializeField] float blastWindup = SousaphoneRig.BlastFire;
    [SerializeField] float blastRecoil = 3.5f;
    [Tooltip("A player who stands still this long invites a blast")]
    [SerializeField] float playerStillTime = 1.5f;
    [Tooltip("So does going this long without getting a stomp in")]
    [SerializeField] float stompDroughtTime = 6f;

    // Where the blast comes out, ahead of the body once it has bowed
    const float HornReach = 0.9f;
    // The aim is set when the bow is done
    const float BlastAimTime = 0.75f;

    State state;
    Vector2 hopVelocity;
    Vector2 aim = Vector2.right;
    Telegraph landing;
    Telegraph wedge;
    float blastTimer;
    float stillFor;
    float sinceStomp;
    Vector2 lastPlayerPosition;
    int lastStep;
    float walkClock;
    bool fired;
    float lift;
    float blastFit;
    SousaphoneRig sousaphone;

    protected override void Awake() {
        base.Awake();
        sousaphone = rig as SousaphoneRig;
    }

    void Start() {
        blastTimer = Random.Range(4f, 7f);
        walkClock = Random.value * SousaphoneRig.WalkCycle;
    }

    protected override void ShowWalking(Vector2 direction) { Show(SousaphoneRig.Mode.Walk); }

    protected override void Think(float dt) {
        blastTimer -= dt;
        sinceStomp += dt;
        Vector2 playerPosition = Player.transform.position;
        stillFor = (playerPosition - lastPlayerPosition).magnitude > 0.6f * dt ? 0f : stillFor + dt;
        lastPlayerPosition = playerPosition;

        switch (state) {
            case State.Walk: {
                Vector2 direction = PathToPlayer();
                Move(direction * moveSpeed);
                FaceTowards(direction);
                Show(SousaphoneRig.Mode.Walk);
                Footfalls(dt);
                if (PlayerDistance <= stompRange && HasClearPathTo(playerPosition))
                    BeginLift();
                else if (WantsBlast())
                    BeginBlast();
                break;
            }

            case State.Lift: {
                Stop();
                float t = stateTime / lift;
                landing.SetProgress(t * 0.8f);
                Show(SousaphoneRig.Mode.Stomp, t * SousaphoneRig.StompRearUp);
                if (stateTime >= lift) {
                    Launch(hopVelocity);
                    SetState(ref state, State.Hop);
                }
                break;
            }

            case State.Hop: {
                Move(hopVelocity);
                float t = stateTime / hopTime;
                landing.SetProgress(0.8f + 0.2f * t);
                Show(SousaphoneRig.Mode.Stomp, Mathf.Lerp(SousaphoneRig.StompRearUp, SousaphoneRig.StompLand, t));
                if (stateTime >= hopTime)
                    Land();
                break;
            }

            case State.Rest:
                Stop();
                Show(SousaphoneRig.Mode.Stomp, SousaphoneRig.StompLand + stateTime);
                if (stateTime >= restTime)
                    SetState(ref state, State.Walk);
                break;

            case State.Blast:
                Blast();
                break;
        }
    }

    // ---------------------------------------------------------------- stomp

    void BeginLift() {
        Vector2 direction = PathToPlayer();
        // Land just short of the player rather than overshooting them
        float distance = Mathf.Clamp(PlayerDistance - 0.4f, 0.5f, stompDistance);
        float clear = Obstacles.CircleCast(Position, radius * 0.9f, direction, distance);
        distance = Mathf.Max(0f, clear - 0.05f);
        hopVelocity = direction * distance / hopTime;
        landing = Track(Telegraph.Disc(Position + direction * distance, shockRadius, telegraphColor));
        FaceTowards(direction);
        sinceStomp = 0f;
        // The slam is at the end of the hop: on the beat with enemy quantize
        lift = Mathf.Max(0.1f, EnemyBeat.Fit(liftTime + hopTime) - hopTime);
        SetState(ref state, State.Lift);
    }

    void Land() {
        Untrack(landing);
        Launch(Vector2.zero);
        if (PlayerWithin(Position, shockRadius))
            HitPlayer(damage, Position);
        Fx.Ring(Position, shockRadius, new Color(1f, 0.75f, 0.5f, 0.9f), 0.3f, 0.14f);
        Fx.Burst(Position, new Color(0.6f, 0.55f, 0.5f, 0.8f), 8, 3f, 0.25f, 0.35f);
        Shake(0.12f);
        GameAudio.PlayEnemy(EnemyVoice.Sousaphone, Position);
        SetState(ref state, State.Rest);
    }

    // A small dust ring and a thump each time a foot comes down in the walk
    void Footfalls(float dt) {
        walkClock += dt;
        int step = Mathf.FloorToInt(walkClock / (SousaphoneRig.WalkCycle * 0.5f));
        if (step == lastStep)
            return;
        lastStep = step;
        Vector2 side = Perpendicular(rig != null ? rig.Facing : Vector2.up) * (step % 2 == 0 ? 0.5f : -0.5f);
        Fx.Ring(Position + side, 0.9f, new Color(0.78f, 0.7f, 0.74f, 0.5f), 0.3f, 0.07f);
        Shake(0.035f);
    }

    void Shake(float amount) {
        if (Player != null && PlayerDistance < 9f)
            FollowCamera.Shake(amount * (1f - PlayerDistance / 9f), 0.15f);
    }

    // ---------------------------------------------------------------- air blast

    bool WantsBlast() {
        if (blastTimer > 0f || PlayerDistance < blastMinDistance || PlayerDistance > blastRange * 0.9f)
            return false;
        if (stillFor < playerStillTime && sinceStomp < stompDroughtTime)
            return false;
        return HasLineOfFire(Player.transform.position);
    }

    void BeginBlast() {
        aim = ToPlayer.normalized;
        fired = false;
        blastFit = EnemyBeat.Fit(Mathf.Max(0.1f, blastWindup));
        wedge = null;
        SetState(ref state, State.Blast);
    }

    void Blast() {
        // Rig time: the wind-up is retimed, the stand-up afterwards plays as drawn
        float windup = Mathf.Max(0.1f, blastFit);
        float u = stateTime < windup ? stateTime / windup * SousaphoneRig.BlastFire : SousaphoneRig.BlastFire + (stateTime - windup);
        if (!fired)
            Stop();
        if (u < BlastAimTime)
            aim = ToPlayer.normalized;
        FaceTowards(aim);
        Show(SousaphoneRig.Mode.Blast, u);
        Vector2 horn = Position + aim * HornReach;

        if (!fired && u >= 0.5f) {
            if (wedge == null)
                wedge = Track(Telegraph.Wedge(horn, aim, blastRange, blastHalfAngle * 2f, telegraphColor));
            wedge.SetWedge(horn, aim, blastHalfAngle * 2f);
            wedge.SetProgress(Anim.Seg(u, 0.7f, SousaphoneRig.BlastFire));
        }
        if (!fired && u >= SousaphoneRig.BlastFire) {
            fired = true;
            Untrack(wedge);
            if (PlayerInBlast(horn))
                HitPlayer(blastDamage, horn);
            Fx.Gust(horn, aim, blastRange, blastHalfAngle, new Color(0.89f, 0.89f, 0.93f, 0.85f));
            Launch(-aim * blastRecoil);
            Shake(0.16f);
            GameAudio.PlayEnemy(EnemyVoice.Sousaphone, Position, longNote: true);
        }
        if (fired && u >= SousaphoneRig.BlastFire + 0.1f)
            Stop();
        if (u >= SousaphoneRig.BlastEnd) {
            blastTimer = blastCooldown;
            sinceStomp = 0f;
            SetState(ref state, State.Walk);
        }
    }

    // Inside the wedge, and no wall between (the blast passes over water and drops)
    bool PlayerInBlast(Vector2 horn) {
        if (Player == null || Player.IsDead)
            return false;
        Vector2 offset = (Vector2)Player.transform.position - horn;
        float along = Vector2.Dot(offset, aim);
        if (along < -0.3f || offset.magnitude > blastRange + PlayerRadius)
            return false;
        float across = Mathf.Abs(Vector2.Dot(offset, Perpendicular(aim)));
        if (across > Mathf.Max(0f, along) * Mathf.Tan(blastHalfAngle * Mathf.Deg2Rad) + PlayerRadius * 0.8f)
            return false;
        return Obstacles.Clear(horn, Player.transform.position, 0.15f, shots: true);
    }

    void Show(SousaphoneRig.Mode mode, float time = 0f) {
        if (sousaphone == null)
            return;
        sousaphone.mode = mode;
        sousaphone.modeTime = time;
    }
}
