using System;
using System.Collections.Generic;
using UnityEngine;

// Shared enemy plumbing: spawn-in, hit flash + damage numbers + health bar, death,
// velocity-based movement with separation, pathing via the room's flow field, and
// helpers for hitting the player. Subclasses implement Think() as a small state machine.
[RequireComponent(typeof(Rigidbody2D), typeof(Damageable))]
public abstract class Enemy : MonoBehaviour
{
    public static readonly List<Enemy> Active = new List<Enemy>();

    [Header("Enemy")]
    [SerializeField] protected float moveSpeed = 3f;
    [SerializeField] protected float acceleration = 30f;
    [Tooltip("Radius used for steering casts and separation")]
    [SerializeField] protected float radius = 0.45f;
    [SerializeField] protected SpriteRenderer body;
    [Tooltip("Moved / squashed for animation; the collider stays put")]
    [SerializeField] protected Transform visual;
    [SerializeField] protected Color hitFlashColor = Color.white;
    [SerializeField] protected Color telegraphColor = new Color(1f, 0.25f, 0.2f, 0.9f);
    [SerializeField] float spawnTime = 0.4f;
    [SerializeField] float healthBarWidth = 1f;
    [SerializeField] float healthBarHeight = 0.9f;

    protected Rigidbody2D rb;
    protected Health health;
    protected Damageable damageable;
    protected Collider2D hitbox;
    protected Vector3 visualBaseScale;
    protected Vector3 visualBasePosition;
    protected float stateTime;

    Color bodyColor;
    float flashLeft;
    float spawnLeft;
    float hitSquash;
    Vector2 desiredVelocity;
    SpriteRenderer healthFill;
    Transform healthBar;
    readonly List<Telegraph> telegraphs = new List<Telegraph>();

    public Room Room { get; set; }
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
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<Health>();
        damageable = GetComponent<Damageable>();
        hitbox = GetComponent<Collider2D>();
        if (body == null)
            body = GetComponentInChildren<SpriteRenderer>();
        if (visual == null)
            visual = body != null ? body.transform : transform;
        bodyColor = body != null ? body.color : Color.white;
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

        if (spawnLeft > 0f) {
            spawnLeft -= dt;
            float t = 1f - Mathf.Clamp01(spawnLeft / spawnTime);
            visual.localScale = visualBaseScale * EaseOutBack(t);
            desiredVelocity = Vector2.zero;
            return;
        }

        stateTime += dt;
        if (Player == null || Player.IsDead) {
            desiredVelocity = Vector2.zero;
            return;
        }
        Think(dt);
    }

    void FixedUpdate() {
        if (IsDead)
            return;
        Vector2 target = desiredVelocity + Separation();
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
        if (health.IsDead)
            Die();
    }

    // Instantly kills (debug / tests)
    public void Kill() {
        if (!IsDead)
            damageable.TakeHit(new DamageInfo { amount = health.Current + 1f, point = Position });
    }

    void Die() {
        IsDead = true;
        ClearTelegraphs();
        hitbox.enabled = false;
        rb.velocity = Vector2.zero;
        Fx.Burst(Position, bodyColor, 10, 4.5f, 0.22f, 0.45f);
        Fx.Ring(Position, radius * 2.2f, new Color(bodyColor.r, bodyColor.g, bodyColor.b, 0.7f), 0.25f, 0.08f);
        OnDied();
        Died?.Invoke(this);
        Destroy(gameObject);
    }

    protected virtual void OnDied() { }

    // ---------------------------------------------------------------- visuals

    void UpdateFeedback(float dt) {
        if (body != null) {
            flashLeft -= dt;
            body.color = flashLeft > 0f ? hitFlashColor : TintedBodyColor();
        }

        hitSquash = Mathf.MoveTowards(hitSquash, 0f, dt * 2f);
        if (!IsSpawning) {
            Vector3 scale = VisualScale();
            visual.localScale = new Vector3(scale.x * (1f + hitSquash), scale.y * (1f - hitSquash * 0.6f), scale.z);
        }

        if (healthBar != null) {
            float fraction = Mathf.Clamp01(health.Current / health.Max);
            healthBar.gameObject.SetActive(fraction < 0.999f && !IsDead);
            healthFill.transform.localScale = new Vector3(healthBarWidth * fraction, 0.1f, 1f);
            healthFill.transform.localPosition = new Vector3(-healthBarWidth * (1f - fraction) * 0.5f, 0f, 0f);
        }
    }

    // Subclasses can tint the body (e.g. glow during a windup) or animate scale
    protected virtual Color TintedBodyColor() => bodyColor;
    protected virtual Vector3 VisualScale() => visualBaseScale;
    protected Color BaseBodyColor => bodyColor;

    void CreateHealthBar() {
        healthBar = new GameObject("Health Bar").transform;
        healthBar.SetParent(transform, false);
        healthBar.localPosition = new Vector3(0f, healthBarHeight, 0f);
        RuntimeArt.CreateSprite("Back", RuntimeArt.Square, new Color(0f, 0f, 0f, 0.6f), new Vector2(healthBarWidth + 0.06f, 0.16f), 30, healthBar);
        healthFill = RuntimeArt.CreateSprite("Fill", RuntimeArt.Square, new Color(0.95f, 0.3f, 0.3f), new Vector2(healthBarWidth, 0.1f), 31, healthBar);
        healthBar.gameObject.SetActive(false);
    }

    static float EaseOutBack(float t) {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }
}
