using System;
using System.Collections.Generic;
using UnityEngine;

// Shared enemy plumbing: spawn-in, hit flash + damage numbers + health bar, damage stages,
// death, velocity-based movement with separation, pathing via the room's flow field, and
// helpers for hitting the player. Subclasses implement Think() as a small state machine and
// tell their rig (ActorRig: the 3D model made of instrument parts) what to show.
[RequireComponent(typeof(Rigidbody2D), typeof(Damageable))]
public abstract class Enemy : MonoBehaviour
{
    public static readonly List<Enemy> Active = new List<Enemy>();

    [Header("Enemy")]
    [SerializeField] protected float moveSpeed = 3f;
    float slowFactor = 1f;
    float slowUntil;
    [SerializeField] protected float acceleration = 30f;
    [Tooltip("Radius used for steering casts and separation")]
    [SerializeField] protected float radius = 0.45f;
    [Tooltip("The model: poses the parts, flashes on hits, sheds parts as health drops")]
    [SerializeField] protected ActorRig rig;
    [Tooltip("Squashed for hit feedback and scaled up on spawn (the model root); the collider stays put")]
    [SerializeField] protected Transform visual;
    [Tooltip("Colour of the burst when it dies")]
    [SerializeField] protected Color burstColor = new Color(0.84f, 0.7f, 0.42f);
    // Warnings are red, not the palette's rose neon, which blends into the upper tiers' floors
    [SerializeField] protected Color telegraphColor = new Color(1f, 0.25f, 0.2f, 0.9f);
    [SerializeField] float spawnTime = 0.4f;
    [SerializeField] float healthBarWidth = 1f;
    [Tooltip("Metres above the ground (just over the model's head)")]
    [SerializeField] float healthBarHeight = 0.9f;
    [Tooltip("Health fractions at which damage stages 1 and 2 begin (decorative parts fall off)")]
    [SerializeField] float[] stageHealth = { 2f / 3f, 1f / 3f };

    protected Rigidbody2D rb;
    protected Health health;
    protected Damageable damageable;
    protected Collider2D hitbox;
    protected Vector3 visualBaseScale;
    protected Vector3 visualBasePosition;
    protected float stateTime;

    float flashLeft;
    float spawnLeft;
    float walkLeft;
    Vector2 walkTarget;
    Collider2D[] walkThrough;
    RigidbodyConstraints2D constraintsBefore;
    float hitSquash;
    Vector2 desiredVelocity;
    SpriteRenderer healthFill;
    Transform healthBar;
    readonly List<Telegraph> telegraphs = new List<Telegraph>();

    public Room Room { get; set; }
    // Standing in its room before the fight: in sight, invulnerable, doing nothing (Room wakes it)
    public bool Dormant { get; private set; }
    // Walking in from outside the room (a later wave): it heads for a point and only then thinks
    public bool WalkingIn => walkLeft > 0f;
    public bool IsDead { get; private set; }
    public bool IsSpawning => spawnLeft > 0f;
    public Collider2D Hitbox => hitbox;
    public Health Health => health;
    public event Action<Enemy> Died;

    protected PlayerController Player => PlayerController.Instance;
    protected Vector2 Position => rb.position;
    protected Vector2 ToPlayer => Player != null ? (Vector2)Player.transform.position - Position : Vector2.zero;
    protected float PlayerDistance => ToPlayer.magnitude;
    protected const float PlayerRadius = 0.45f;

    protected virtual void Awake() {
        StandOnGround.Ensure(gameObject);
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<Health>();
        damageable = GetComponent<Damageable>();
        hitbox = GetComponent<Collider2D>();
        BalanceTuning.Apply(this);
        if (rig == null)
            rig = GetComponentInChildren<ActorRig>();
        if (visual == null)
            visual = rig != null && rig.ModelRoot != null ? rig.ModelRoot : transform;
        visualBaseScale = visual.localScale;
        visualBasePosition = visual.localPosition;
        spawnLeft = spawnTime;
        CreateHealthBar();
    }

    protected virtual void OnEnable() {
        Active.Add(this);
        damageable.Hit += OnHit;
    }

    protected virtual void OnDisable() {
        Active.Remove(this);
        damageable.Hit -= OnHit;
    }

    protected virtual void OnDestroy() {
        ClearTelegraphs();
    }

    void Update() {
        float dt = Time.deltaTime;
        UpdateFeedback(dt);
        if (IsDead)
            return;

        if (Dormant) {
            desiredVelocity = Vector2.zero;
            return;
        }

        if (spawnLeft > 0f) {
            spawnLeft -= dt;
            float t = 1f - Mathf.Clamp01(spawnLeft / spawnTime);
            visual.localScale = visualBaseScale * EaseOutBack(t);
            desiredVelocity = Vector2.zero;
            return;
        }

        if (walkLeft > 0f) {
            walkLeft -= dt;
            Vector2 to = walkTarget - Position;
            if (to.magnitude < 0.45f || walkLeft <= 0f) {
                EndWalkIn();
            } else {
                Move(to.normalized * moveSpeed);
                FaceTowards(to);
                ShowWalking(to.normalized);
                return;
            }
        }

        stateTime += dt;
        if (Player == null || Player.IsDead) {
            desiredVelocity = Vector2.zero;
            return;
        }
        Think(dt);
    }

    // Dormant: it stands where it is, can't be hurt and doesn't think. Waking it starts its fight.
    public void SetDormant(bool on) {
        if (on == Dormant)
            return;
        Dormant = on;
        damageable.Invulnerable = on;
        if (on) {
            // already standing there: no spawn-in pop
            spawnLeft = 0f;
            visual.localScale = visualBaseScale;
            constraintsBefore = rb.constraints;
            rb.velocity = Vector2.zero;
            rb.constraints = RigidbodyConstraints2D.FreezeAll;
        } else {
            rb.constraints = constraintsBefore;
            stateTime = 0f;
            hitSquash = 0.22f;
            Fx.Ring(Position, radius * 2.4f, new Color(telegraphColor.r, telegraphColor.g, telegraphColor.b, 0.7f), 0.3f, 0.06f);
        }
    }

    // Walks straight to `target` before it starts thinking (a wave that comes in through an
    // entrance); it passes through the `through` colliders (the entrance's veil) on the way
    public void WalkIn(Vector2 target, Collider2D[] through, float timeout = 7f) {
        spawnLeft = 0f;
        visual.localScale = visualBaseScale;
        walkTarget = target;
        walkLeft = timeout;
        walkThrough = through;
        IgnoreWalkThrough(true);
    }

    void EndWalkIn() {
        walkLeft = 0f;
        IgnoreWalkThrough(false);
        walkThrough = null;
        stateTime = 0f;
    }

    void IgnoreWalkThrough(bool ignore) {
        if (walkThrough == null || hitbox == null)
            return;
        foreach (Collider2D c in walkThrough) {
            if (c != null) Physics2D.IgnoreCollision(hitbox, c, ignore);
        }
    }

    // What the model shows while walking in (each enemy picks its own walk pose)
    protected virtual void ShowWalking(Vector2 direction) { }

    // Slows walking (not lunges or knockback) for a while; the strongest slow wins
    public void Slow(float factor, float seconds) {
        if (!Slowed || factor < slowFactor)
            slowFactor = Mathf.Clamp01(factor);
        slowUntil = Mathf.Max(slowUntil, Time.time + seconds);
    }

    public bool Slowed => Time.time < slowUntil;

    void FixedUpdate() {
        if (IsDead)
            return;
        Vector2 target = (desiredVelocity + Separation()) * (Slowed ? slowFactor : 1f);
        rb.velocity = Vector2.MoveTowards(rb.velocity, target, acceleration * Time.fixedDeltaTime);
    }

    protected abstract void Think(float dt);

    // ---------------------------------------------------------------- movement

    // Accelerate toward a velocity
    protected void Move(Vector2 velocity) {
        desiredVelocity = velocity;
    }

    // Set velocity immediately (lunges, dashes, hops)
    protected void Launch(Vector2 velocity) {
        desiredVelocity = velocity;
        rb.velocity = velocity;
    }

    protected void Stop() => Move(Vector2.zero);

    // Toward the player: straight when there's a clear line, otherwise along the flow field
    protected Vector2 PathToPlayer() {
        Vector2 toPlayer = ToPlayer;
        if (toPlayer.sqrMagnitude < 0.0001f)
            return Vector2.zero;
        if (Room == null || Room.Nav == null || HasClearPathTo(Player.transform.position))
            return toPlayer.normalized;
        Vector2 flow = Room.Nav.DirectionToTarget(Position);
        return flow.sqrMagnitude > 0f ? flow : toPlayer.normalized;
    }

    protected bool HasClearPathTo(Vector2 point) => Obstacles.Clear(Position, point, radius * 0.9f);

    // A shot from here would reach the point: walls block it, water and drops don't
    protected bool HasLineOfFire(Vector2 point) => Obstacles.Clear(Position, point, 0.15f, shots: true);

    // Bends a desired direction around nearby obstacles (for retreating / strafing,
    // where the flow field doesn't help)
    protected Vector2 Steer(Vector2 direction, float lookAhead = 1.2f) {
        if (direction.sqrMagnitude < 0.0001f)
            return Vector2.zero;
        direction.Normalize();
        if (Obstacles.CircleCast(Position, radius * 0.9f, direction, lookAhead) >= lookAhead)
            return direction;
        foreach (float angle in SteerAngles) {
            Vector2 rotated = Rotate(direction, angle);
            if (Obstacles.CircleCast(Position, radius * 0.9f, rotated, lookAhead) >= lookAhead)
                return rotated;
        }
        return Vector2.zero;
    }

    static readonly float[] SteerAngles = { 35f, -35f, 70f, -70f, 105f, -105f };

    protected static Vector2 Rotate(Vector2 v, float degrees) {
        float r = degrees * Mathf.Deg2Rad;
        float c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    protected static Vector2 Perpendicular(Vector2 v) => new Vector2(-v.y, v.x);

    // Turns the model to look along a ground direction (it turns on the rig's next pose)
    protected void FaceTowards(Vector2 direction) {
        if (rig != null && direction.sqrMagnitude > 1e-4f)
            rig.Facing = direction.normalized;
    }

    public void LookToward(Vector2 point) => FaceTowards(point - (rb != null ? rb.position : (Vector2)transform.position));

    // Gentle push away from other enemies so groups spread out instead of stacking
    Vector2 Separation() {
        Vector2 push = Vector2.zero;
        foreach (var other in Active) {
            if (other == this || other.IsDead)
                continue;
            Vector2 away = Position - other.Position;
            float minDistance = radius + other.radius + 0.25f;
            float distance = away.magnitude;
            if (distance < minDistance && distance > 0.0001f)
                push += away / distance * (1f - distance / minDistance);
        }
        return Vector2.ClampMagnitude(push * 3f, 2f);
    }

    // ---------------------------------------------------------------- combat

    protected bool PlayerWithin(Vector2 center, float range) {
        if (Player == null || Player.IsDead)
            return false;
        return Vector2.Distance(center, Player.transform.position) <= range + PlayerRadius;
    }

    // Returns true if the hit landed (false during the player's i-frames)
    protected bool HitPlayer(float damage, Vector2 point) {
        if (Player == null || Player.IsDead || Player.Damageable == null)
            return false;
        Vector2 direction = ((Vector2)Player.transform.position - point).normalized;
        return Player.Damageable.TakeHit(new DamageInfo {
            amount = damage, point = point, direction = direction, source = gameObject,
        });
    }

    protected Telegraph Track(Telegraph telegraph) {
        telegraphs.Add(telegraph);
        return telegraph;
    }

    protected void Untrack(Telegraph telegraph) {
        if (telegraph == null)
            return;
        telegraphs.Remove(telegraph);
        telegraph.Remove();
    }

    protected void ClearTelegraphs() {
        foreach (var telegraph in telegraphs) {
            if (telegraph != null)
                telegraph.Remove();
        }
        telegraphs.Clear();
    }

    protected void SetState<T>(ref T state, T next) {
        state = next;
        stateTime = 0f;
    }

    void OnHit(DamageInfo info) {
        if (IsDead)
            return;
        DamageNumbers.Show(info, transform);
        flashLeft = 0.08f;
        hitSquash = Mathf.Min(hitSquash + (info.isCrit ? 0.22f : 0.1f), 0.3f);
        if (health.IsDead) {
            Die();
            return;
        }
        int stage = 0;
        float fraction = health.Current / health.Max;
        while (stage < stageHealth.Length && fraction <= stageHealth[stage])
            stage++;
        if (stage > DamageStage) {
            DamageStage = stage;
            if (rig != null)
                rig.SetStage(stage);
            Fx.Burst(Position, burstColor, 5, 3.5f, 0.16f, 0.35f);
            OnDamageStage(stage);
        }
    }

    // 0 = intact; 1 and 2 as health passes the stage thresholds
    public int DamageStage { get; private set; }

    protected virtual void OnDamageStage(int stage) { }

    // Instantly kills (debug / tests)
    public void Kill() {
        if (IsDead)
            return;
        if (Dormant)
            SetDormant(false);
        damageable.TakeHit(new DamageInfo { amount = health.Current + 1f, point = Position });
    }

    void Die() {
        IsDead = true;
        ClearTelegraphs();
        hitbox.enabled = false;
        rb.velocity = Vector2.zero;
        Fx.Burst(Position, burstColor, 10, 4.5f, 0.22f, 0.45f);
        Fx.Ring(Position, radius * 2.2f, new Color(burstColor.r, burstColor.g, burstColor.b, 0.7f), 0.25f, 0.08f);
        if (rig != null)
            rig.Scatter();
        OnDied();
        Died?.Invoke(this);
        Destroy(gameObject);
    }

    protected virtual void OnDied() { }

    // ---------------------------------------------------------------- visuals

    void UpdateFeedback(float dt) {
        if (rig != null) {
            bool flashing = flashLeft > 0f;
            flashLeft -= dt;
            if (flashing != flashLeft > 0f || flashing)
                rig.SetFlash(flashLeft > 0f);
        }

        // The model root is y-up: wider and shorter for a moment when hit
        hitSquash = Mathf.MoveTowards(hitSquash, 0f, dt * 2f);
        if (!IsSpawning)
            visual.localScale = new Vector3(visualBaseScale.x * (1f + hitSquash), visualBaseScale.y * (1f - hitSquash * 0.6f), visualBaseScale.z * (1f + hitSquash));

        if (healthBar != null) {
            float fraction = Mathf.Clamp01(health.Current / health.Max);
            healthBar.gameObject.SetActive(fraction < 0.999f && !IsDead && !HudVisibility.Hidden);
            healthFill.transform.localScale = new Vector3(healthBarWidth * fraction, 0.1f, 1f);
            healthFill.transform.localPosition = new Vector3(-healthBarWidth * (1f - fraction) * 0.5f, 0f, 0f);
        }
    }

    void CreateHealthBar() {
        // A flat bar facing the camera above the model's head, in its own upright frame
        Transform frame = View.CreateUprightFrame(transform, 0f, "Health Bar Frame");
        frame.localPosition = View.Up * healthBarHeight;
        healthBar = new GameObject("Health Bar").transform;
        healthBar.SetParent(frame, false);
        RuntimeArt.CreateSprite("Back", RuntimeArt.Square, new Color(Faceplate.Tw0.r, Faceplate.Tw0.g, Faceplate.Tw0.b, 0.85f), new Vector2(healthBarWidth + 0.08f, 0.18f), 30, healthBar);
        healthFill = RuntimeArt.CreateSprite("Fill", RuntimeArt.Square, Faceplate.Rose, new Vector2(healthBarWidth, 0.1f), 31, healthBar);
        // Dark ticks split the bar into LED segments (Faceplate look)
        for (int i = 1; i < 8; i++)
            RuntimeArt.CreateSprite("Tick", RuntimeArt.Square, Faceplate.Tw0, new Vector2(0.03f, 0.12f), 32, healthBar).transform.localPosition = new Vector3(-healthBarWidth * 0.5f + healthBarWidth * i / 8f, 0f, 0f);
        healthBar.gameObject.SetActive(false);
    }

    static float EaseOutBack(float t) {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }
}
