using UnityEngine;

// Slow, heavy enemy that only moves by stomping. Each stomp: lift (the landing zone is
// telegraphed), hop forward along its path to the player, land with a shockwave that
// damages the player if they're inside it, rest.
public class StomperEnemy : Enemy
{
    enum State { Rest, Lift, Hop }

    [SerializeField] float restTime = 0.55f;
    [SerializeField] float liftTime = 0.5f;
    [SerializeField] float hopTime = 0.28f;
    [SerializeField] float stompDistance = 1.7f;
    [SerializeField] float shockRadius = 1.9f;
    [SerializeField] float damage = 15f;
    [SerializeField] float liftHeight = 0.55f;
    [SerializeField] Transform shadow;

    State state;
    Vector2 hopVelocity;
    Telegraph landing;
    Vector3 shadowScale;

    protected override void Awake() {
        base.Awake();
        if (shadow != null)
            shadowScale = shadow.localScale;
    }

    void Start() {
        stateTime = Random.Range(0f, restTime);
    }

    protected override void Think(float dt) {
        switch (state) {
            case State.Rest:
                Stop();
                SetLift(0f);
                if (stateTime >= restTime)
                    BeginLift();
                break;

            case State.Lift: {
                Stop();
                float t = stateTime / liftTime;
                SetLift(EaseOut(t));
                landing.SetProgress(t * 0.8f);
                if (stateTime >= liftTime) {
                    Launch(hopVelocity);
                    SetState(ref state, State.Hop);
                }
                break;
            }

            case State.Hop: {
                Move(hopVelocity);
                float t = stateTime / hopTime;
                SetLift(1f - t * t);
                landing.SetProgress(0.8f + 0.2f * t);
                if (stateTime >= hopTime)
                    Land();
                break;
            }
        }
    }

    void BeginLift() {
        Vector2 direction = PathToPlayer();
        // Land just short of the player rather than overshooting them
        float distance = Mathf.Clamp(PlayerDistance - 0.4f, 0.5f, stompDistance);
        float clear = Obstacles.CircleCast(Position, radius * 0.9f, direction, distance);
        distance = Mathf.Max(0f, clear - 0.05f);
        hopVelocity = direction * distance / hopTime;
        landing = Track(Telegraph.Disc(Position + direction * distance, shockRadius, telegraphColor));
        SetState(ref state, State.Lift);
    }

    void Land() {
        Untrack(landing);
        Launch(Vector2.zero);
        SetLift(0f);

        if (PlayerWithin(Position, shockRadius))
            HitPlayer(damage, Position);
        Fx.Ring(Position, shockRadius, new Color(1f, 0.75f, 0.5f, 0.9f), 0.3f, 0.14f);
        Fx.Burst(Position, new Color(0.6f, 0.55f, 0.5f, 0.8f), 8, 3f, 0.25f, 0.35f);
        if (Player != null && PlayerDistance < 9f)
            FollowCamera.Shake(0.12f * (1f - PlayerDistance / 9f), 0.15f);
        SetState(ref state, State.Rest);
    }

    void SetLift(float amount) {
        visual.localPosition = visualBasePosition + Vector3.up * liftHeight * amount;
        if (shadow != null)
            shadow.localScale = shadowScale * (1f - 0.35f * amount);
    }

    protected override Vector3 VisualScale() {
        // Squash on landing, stretch while lifting
        if (state == State.Rest && stateTime < 0.15f) {
            float k = 1f - stateTime / 0.15f;
            return new Vector3(visualBaseScale.x * (1f + 0.25f * k), visualBaseScale.y * (1f - 0.2f * k), visualBaseScale.z);
        }
        if (state == State.Lift) {
            float k = stateTime / liftTime;
            return new Vector3(visualBaseScale.x * (1f - 0.08f * k), visualBaseScale.y * (1f + 0.1f * k), visualBaseScale.z);
        }
        return visualBaseScale;
    }

    protected override Color TintedBodyColor() =>
        state == State.Lift ? Color.Lerp(BaseBodyColor, telegraphColor, 0.35f * stateTime / liftTime) : BaseBodyColor;

    static float EaseOut(float t) => 1f - (1f - t) * (1f - t);
}
