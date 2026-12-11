using System;
using System.Collections.Generic;
using UnityEngine;

// WASD movement plus an 8-directional dash with i-frames. The dash front-loads its speed
// (fast burst that eases out) and passes through enemies; input is buffered briefly so a
// press just before the cooldown ends still comes out. Its look is a PlayerRig model, which it
// tells what to show (run, dash, playing, down) and which way to face; without one it falls
// back to a sprite.
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] float moveSpeed = 6f;
    [SerializeField] float acceleration = 70f;
    [SerializeField] float deceleration = 90f;

    [Header("Dash")]
    [SerializeField] KeyCode dashKey = KeyCode.Space;
    [SerializeField] KeyCode altDashKey = KeyCode.LeftShift;
    [SerializeField] float dashDistance = 4f;
    [SerializeField] float dashDuration = 0.18f;
    [Tooltip("Dashes held in reserve; each dash spends one")]
    [SerializeField] int dashCharges = 3;
    [Tooltip("Seconds to refill one charge. Charges refill one after another, also while moving, but not during a dash")]
    [SerializeField] float dashRecharge = 1f;
    [Tooltip("Shortest gap between the end of one dash and the next, so a chain of dashes still reads as separate dashes")]
    [SerializeField] float dashGap = 0.06f;
    [Tooltip("A press this long before the dash is ready still triggers it")]
    [SerializeField] float dashBuffer = 0.12f;
    [Tooltip("I-frames continue this long after the dash ends")]
    [SerializeField] float dashGrace = 0.06f;
    [SerializeField] float ghostInterval = 0.03f;
    [SerializeField] Color ghostColor = new Color(0.42f, 0.65f, 0.61f, 0.6f);

    [Header("Getting hit")]
    [SerializeField] float hurtInvulnerability = 0.6f;
    [SerializeField] Color hurtColor = new Color(1f, 0.3f, 0.3f);
    [SerializeField] Color hurtNumberColor = new Color(1f, 0.35f, 0.35f);

    [Header("Look")]
    [Tooltip("The model: poses for running, dashing and playing, flashes on hits, leaves the dash afterimages")]
    [SerializeField] PlayerRig rig;
    [Tooltip("Keeps facing the aim this long after a note is released")]
    [SerializeField] float aimHold = 0.3f;
    [Tooltip("Without a rig: sprite used for afterimages, squash and hit flashes (a child, so scaling it leaves the collider alone)")]
    [SerializeField] SpriteRenderer visual;

    public static PlayerController Instance { get; private set; }

    Rigidbody2D body;
    Collider2D hitbox;
    Health health;
    Damageable damageable;
    SynthPlayerInput synthInput;
    EnvelopeWeapon weapon;
    Vector3 visualScale;
    Color visualColor;

    Vector2 moveInput;
    Vector2 facing = Vector2.right;
    Vector2 dashDirection;
    float dashElapsed;
    float gapLeft;
    // Charges in reserve, counted in fractions as the next one refills
    float dashStamina;
    float bufferedDash;
    float graceLeft;
    float ghostTimer;
    float hurtLeft;
    // The model starts out facing the camera, a little to screen-right
    Vector2 look = View.ScreenRight2D * 0.39f - View.ScreenUp2D * 0.92f;
    float aimLeft;
    float rigModeTime;
    readonly List<Collider2D> passingThrough = new List<Collider2D>();

    public bool IsDashing { get; private set; }
    public bool IsDead { get; private set; }
    public bool InputBlocked { get; set; }
    // Testing / debug: ignore all damage
    public bool GodMode { get; set; }
    public bool IsInvulnerable => GodMode || Noclip || IsDashing || graceLeft > 0f || hurtLeft > 0f;
    // Debug: move through everything (walls, ledges, veils, the edge of the world), take no damage,
    // start no fights; drawn on whatever surface is under you (Ground.SurfaceAt)
    public bool Noclip {
        get => noclip;
        set => SetNoclip(value);
    }
    // Walking speed multiplier while noclipping
    public float NoclipSpeed { get; set; } = 2f;
    bool noclip, hitboxWasTrigger;
    public int DashCharges => Mathf.Max(1, dashCharges);
    // Charges in reserve: whole ones are ready, the fraction is the next one refilling
    public float DashStamina => Mathf.Min(dashStamina, DashCharges);
    public int DashesReady => Mathf.FloorToInt(DashStamina + 1e-4f);
    public float DashDistance => dashDistance;
    public float DashDuration => dashDuration;
    public float MoveSpeed => moveSpeed;
    public Vector2 Facing => facing;
    public Health Health => health;
    public Damageable Damageable => damageable;
    public Collider2D Hitbox => hitbox;

    public event Action Dashed;
    public event Action<DamageInfo> Hurt;
    public event Action Died;

    void Awake() {
        StandOnGround.Ensure(gameObject);
        body = GetComponent<Rigidbody2D>();
        hitbox = GetComponent<Collider2D>();
        health = GetComponent<Health>();
        damageable = GetComponent<Damageable>();
        synthInput = GetComponent<SynthPlayerInput>();
        weapon = GetComponent<EnvelopeWeapon>();
        BalanceTuning.Apply(this);
        dashStamina = DashCharges;
        if (rig == null)
            rig = GetComponent<PlayerRig>();
        if (rig != null)
            rig.Facing = look;
        else if (visual == null)
            visual = GetComponentInChildren<SpriteRenderer>();
        if (visual != null) {
            visualScale = visual.transform.localScale;
            visualColor = visual.color;
        }
        if (health != null)
            health.onHealthZero.AddListener(Die);
    }

    void OnEnable() {
        Instance = this;
        if (damageable != null)
            damageable.Hit += OnHit;
    }

    void OnDisable() {
        if (Instance == this)
            Instance = null;
        if (damageable != null)
            damageable.Hit -= OnHit;
    }

    void Update() {
        float dt = Time.deltaTime;
        bool canAct = !IsDead && !InputBlocked;

        // WASD is screen-relative: W moves up the screen, which is a ground diagonal (see View)
        moveInput = canAct ? View.InputToGround(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"))) : Vector2.zero;
        if (moveInput.sqrMagnitude > 1f)
            moveInput.Normalize();
        if (moveInput.sqrMagnitude > 0.01f)
            facing = moveInput.normalized;

        if (canAct && (Input.GetKeyDown(dashKey) || Input.GetKeyDown(altDashKey)))
            bufferedDash = dashBuffer;
        if (bufferedDash > 0f) {
            if (TryDash(moveInput))
                bufferedDash = 0f;
            else
                bufferedDash -= dt;
        }

        if (!IsDashing) {
            gapLeft = Mathf.Max(0f, gapLeft - dt);
            dashStamina = Mathf.Min(DashCharges, dashStamina + dt / Mathf.Max(0.01f, dashRecharge));
            graceLeft = Mathf.Max(0f, graceLeft - dt);
        }
        hurtLeft = Mathf.Max(0f, hurtLeft - dt);
        if (damageable != null)
            damageable.Invulnerable = IsInvulnerable || IsDead;

        UpdateVisual(dt);
    }

    // Starts a dash toward direction (snapped to 8 ways; zero = the way you last moved).
    // Returns false while dashing, in the gap after a dash, or with no charge left.
    public bool TryDash(Vector2 direction) {
        if (IsDead || IsDashing || gapLeft > 0f || DashesReady < 1)
            return false;
        dashStamina = DashStamina - 1f;

        dashDirection = SnapToEightDirections(direction.sqrMagnitude > 0.01f ? direction : facing);
        facing = dashDirection;
        IsDashing = true;
        dashElapsed = 0f;
        ghostTimer = 0f;
        PassThroughEnemies();
        Dashed?.Invoke();
        return true;
    }

    public static Vector2 SnapToEightDirections(Vector2 direction) {
        if (direction.sqrMagnitude < 0.0001f)
            return Vector2.right;
        float step = Mathf.PI / 4f;
        float angle = Mathf.Round(Mathf.Atan2(direction.y, direction.x) / step) * step;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    void FixedUpdate() {
        float dt = Time.fixedDeltaTime;

        if (IsDashing) {
            // Speed eases out linearly from 2x average to 0, which covers exactly
            // dashDistance; holding a direction carries walking speed out of the dash
            float t = dashElapsed / dashDuration;
            float speed = 2f * dashDistance / dashDuration * (1f - t);
            float carry = Vector2.Dot(moveInput, dashDirection) > 0.1f ? moveSpeed : 0f;
            body.velocity = dashDirection * Mathf.Max(speed, carry);

            dashElapsed += dt;
            if (dashElapsed >= dashDuration)
                EndDash();
        }
        else {
            Vector2 target = moveInput * moveSpeed * (noclip ? Mathf.Max(1f, NoclipSpeed) : 1f);
            float rate = (target.sqrMagnitude > 0.01f ? acceleration : deceleration) * (noclip ? Mathf.Max(1f, NoclipSpeed) : 1f);
            body.velocity = Vector2.MoveTowards(body.velocity, target, rate * dt);
        }

        RestoreEnemyCollisions();
    }

    void EndDash() {
        IsDashing = false;
        gapLeft = dashGap;
        graceLeft = dashGrace;
        body.velocity = moveInput.sqrMagnitude > 0.01f ? moveInput * moveSpeed : body.velocity * 0.25f;
    }

    // Enemies don't block a dash; collisions come back once we're clear of each one
    void PassThroughEnemies() {
        if (hitbox == null)
            return;
        foreach (var enemy in Enemy.Active) {
            Collider2D other = enemy.Hitbox;
            if (other == null || passingThrough.Contains(other))
                continue;
            Physics2D.IgnoreCollision(hitbox, other, true);
            passingThrough.Add(other);
        }
    }

    void RestoreEnemyCollisions() {
        if (IsDashing)
            return;
        for (int i = passingThrough.Count - 1; i >= 0; i--) {
            Collider2D other = passingThrough[i];
            if (other == null) {
                passingThrough.RemoveAt(i);
                continue;
            }
            if (!other.enabled || !Physics2D.Distance(hitbox, other).isOverlapped) {
                Physics2D.IgnoreCollision(hitbox, other, false);
                passingThrough.RemoveAt(i);
            }
        }
    }

    void OnHit(DamageInfo info) {
        if (IsDead)
            return;
        hurtLeft = hurtInvulnerability;
        DamageNumbers.Show(info, transform, hurtNumberColor);
        FollowCamera.Shake(0.22f, 0.18f);
        Hurt?.Invoke(info);
    }

    void Die() {
        if (IsDead)
            return;
        IsDead = true;
        IsDashing = false;
        body.velocity = Vector2.zero;
        if (synthInput != null)
            synthInput.enabled = false;
        Fx.Burst(transform.position, hurtColor, 14, 5f, 0.25f, 0.6f);
        FollowCamera.Shake(0.4f, 0.3f);
        Died?.Invoke();
    }

    // Full health, no cooldowns, input back on (run restart)
    public void Revive() {
        IsDead = false;
        IsDashing = false;
        gapLeft = 0f;
        dashStamina = DashCharges;
        graceLeft = 0f;
        hurtLeft = 0f;
        bufferedDash = 0f;
        if (health != null)
            health.ResetHealth();
        if (synthInput != null)
            synthInput.enabled = true;
    }

    void SetNoclip(bool value) {
        if (value == noclip)
            return;
        noclip = value;
        if (hitbox != null) {
            // a trigger body passes through every collider; casts still find it, damage is off
            if (value) hitboxWasTrigger = hitbox.isTrigger;
            hitbox.isTrigger = value || hitboxWasTrigger;
        }
        StandOnGround stand = StandOnGround.Ensure(gameObject);
        stand.HeightSource = value ? (System.Func<Vector2, float, float>)Ground.SurfaceAt : null;
        if (!value)
            Teleport(SafeSpot(body.position));
    }

    // Back on solid footing after noclip: the nearest walkable floor of the level, or the nearest
    // spot clear of obstacles
    Vector2 SafeSpot(Vector2 from) {
        StretchWorld world = StretchWorld.Active;
        if (world != null && world.NearestWalkable(from, 40f, out Vector2 walkable))
            return walkable;
        float radius = hitbox is CircleCollider2D circle ? circle.radius : 0.45f;
        if (!Obstacles.OverlapCircle(from, radius))
            return from;
        for (float r = 0.5f; r < 12f; r += 0.5f) {
            for (int k = 0; k < 16; k++) {
                float a = k / 16f * Mathf.PI * 2f;
                Vector2 p = from + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (!Obstacles.OverlapCircle(p, radius))
                    return p;
            }
        }
        return from;
    }

    public void Teleport(Vector2 position) {
        IsDashing = false;
        body.position = position;
        transform.position = position;
        body.velocity = Vector2.zero;
        if (TryGetComponent(out StandOnGround stand))
            stand.Snap();
    }

    // Which way the model faces (the aim while playing, otherwise the way it last ran or dashed)
    public Vector2 Look => look;

    void UpdateRig(float dt) {
        bool playing = !IsDead && weapon != null && weapon.Gate;
        aimLeft = playing ? aimHold : Mathf.Max(0f, aimLeft - dt);

        PlayerRig.Mode mode = IsDead ? PlayerRig.Mode.Down
            : IsDashing ? PlayerRig.Mode.Dash
            : moveInput.sqrMagnitude > 0.01f ? PlayerRig.Mode.Run : PlayerRig.Mode.Idle;
        if (mode == PlayerRig.Mode.Dash)
            look = dashDirection;
        else if (aimLeft > 0f && !IsDead)
            look = weapon.AimDirection;
        else if (mode == PlayerRig.Mode.Run)
            look = facing;

        PlayerRig.Mode before = rig.mode;
        rigModeTime = mode == before ? rigModeTime + dt : 0f;
        rig.mode = mode;
        rig.modeTime = rigModeTime;
        rig.playing = aimLeft > 0f;
        rig.Facing = look;
        // A dash is over in about two pose frames, so it can't wait for the next one
        if (mode != before && (mode == PlayerRig.Mode.Dash || before == PlayerRig.Mode.Dash))
            rig.Refresh();

        if (IsDashing) {
            ghostTimer -= dt;
            if (ghostTimer <= 0f) {
                ghostTimer = ghostInterval;
                rig.Ghost(ghostColor, 0.22f);
            }
        }

        // Flash pale on the hit, then flicker pale while the post-hit i-frames last
        bool hurt = hurtLeft > 0f && !IsDead;
        rig.SetFlash(hurt && (hurtLeft > hurtInvulnerability - 0.1f || Mathf.Repeat(hurtLeft, 0.12f) < 0.05f));
    }

    void UpdateVisual(float dt) {
        if (rig != null) {
            UpdateRig(dt);
            return;
        }
        if (visual == null)
            return;

        if (IsDashing) {
            ghostTimer -= dt;
            if (ghostTimer <= 0f) {
                ghostTimer = ghostInterval;
                Fx.Ghost(visual, ghostColor, 0.22f);
            }
        }

        // Stretch along the dash, strongest at its start
        float stretch = IsDashing ? 0.3f * (1f - dashElapsed / dashDuration) : 0f;
        float alongX = Mathf.Abs(dashDirection.x), alongY = Mathf.Abs(dashDirection.y);
        Vector3 target = new Vector3(
            visualScale.x * (1f + stretch * alongX - stretch * 0.5f * alongY),
            visualScale.y * (1f + stretch * alongY - stretch * 0.5f * alongX),
            visualScale.z);
        visual.transform.localScale = IsDashing ? target : Vector3.Lerp(visual.transform.localScale, visualScale, dt * 20f);

        Color color = visualColor;
        if (IsDead)
            color = new Color(0.4f, 0.4f, 0.45f, 0.5f);
        else if (hurtLeft > 0f) {
            // Flash red, then blink while the post-hit i-frames last
            bool blinkOff = Mathf.Repeat(hurtLeft, 0.12f) < 0.05f;
            color = hurtLeft > hurtInvulnerability - 0.1f ? hurtColor : visualColor;
            if (blinkOff)
                color.a *= 0.35f;
        }
        visual.color = color;
    }
}
