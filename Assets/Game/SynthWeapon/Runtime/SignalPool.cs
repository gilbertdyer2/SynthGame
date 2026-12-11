using System.Collections.Generic;
using UnityEngine;

// Signal Stages: a still signal on the ground (what Reverb spawns). Hits everything inside it
// every stagePoolTick; each tick is a hit for its own Spawns, so a Delay after the Reverb makes
// echoes off every tick. Spatial makes it drift, Phaser makes it creep toward an enemy.
public class SignalPool : MonoBehaviour, IStageSignal
{
    static readonly Collider2D[] overlapBuffer = new Collider2D[32];
    static readonly HashSet<Damageable> tickTargets = new HashSet<Damageable>();

    SignalSpec spec;
    StageLook look;
    SignalStageRunner runner;
    SpriteRenderer sprite;
    LineRenderer ring;
    Color color;
    Vector2 heading;
    float age;
    float tickClock;
    bool ended;

    public SignalSpec Spec => spec;
    public StageLook Look => look;
    public float Age => age;
    public Vector2 Position => transform.position;
    public Vector2 Heading => heading;
    public bool Alive => this != null && !ended;
    public bool Ready => true;

    public static SignalPool Spawn(Vector2 position, Vector2 heading, SignalSpec spec, StageLook look, Color color, SignalStageRunner runner) {
        var renderer = RuntimeArt.CreateSprite("Signal Pool", RuntimeArt.Circle, color, Vector2.one * spec.radius * 2f, 1);
        renderer.transform.position = Ground.On(position);
        var pool = renderer.gameObject.AddComponent<SignalPool>();
        pool.spec = spec;
        pool.look = look;
        pool.runner = runner;
        pool.sprite = renderer;
        pool.color = color;
        pool.heading = heading.sqrMagnitude > 0f ? heading.normalized : Vector2.right;
        // First hit a moment after landing, so the note's own hit shows first
        pool.tickClock = runner.Tuning.stagePoolTick * 0.5f;

        pool.ring = RuntimeArt.CreateLine("Ring", color, 0.05f, 2, renderer.transform);
        pool.ring.useWorldSpace = false;
        pool.ring.loop = true;
        Shapes.Circle(pool.ring, 0.5f, 36);
        return pool;
    }

    void Update() {
        if (ended)
            return;
        float dt = Time.deltaTime;
        age += dt;
        Move(dt);

        float tick = Mathf.Max(0.05f, runner.Tuning.stagePoolTick);
        tickClock -= dt;
        while (tickClock <= 0f && !ended) {
            tickClock += tick;
            Tick();
        }
        if (ended)
            return;

        float fade = 1f - Mathf.Clamp01(age / Mathf.Max(spec.life, 0.01f));
        sprite.color = new Color(color.r, color.g, color.b, 0.2f * fade + 0.05f);
        Color edge = new Color(color.r, color.g, color.b, (spec.harsh ? 0.9f : 0.6f) * fade + 0.1f);
        ring.startColor = ring.endColor = edge;
        if (age >= spec.life)
            End();
    }

    void Move(float dt) {
        Vector2 position = transform.position;
        if (spec.drift > 0f) {
            heading = SignalStageRunner.Rotate(heading, spec.turn * dt);
            position += heading * spec.drift * dt;
        }
        if (spec.seekRadius > 0f) {
            Damageable target = runner.NearestTarget(position, spec.seekRadius + 2f, null);
            if (target != null) {
                Vector2 to = (Vector2)target.transform.position - position;
                if (to.sqrMagnitude > 0.01f)
                    position += to.normalized * Mathf.Min(to.magnitude, runner.Tuning.phaserCreep * dt);
            }
        }
        transform.position = Ground.On(position);
    }

    void Tick() {
        Vector2 center = transform.position;
        int count = Physics2D.OverlapCircleNonAlloc(center, spec.radius, overlapBuffer);
        tickTargets.Clear();
        for (int i = 0; i < count && !ended; i++) {
            Collider2D other = overlapBuffer[i];
            if (other == null || runner.IsOwner(other))
                continue;
            var target = other.GetComponentInParent<Damageable>();
            if (target == null || !tickTargets.Add(target))
                continue;
            target.TakeHit(new DamageInfo {
                amount = spec.damage, bonus = Mathf.Min(spec.damage, spec.bonus), isEcho = true, point = target.transform.position, source = runner.Owner,
            });
            runner.OnHit(this, target, target.transform.position, spec.damage);
        }
    }

    void End() {
        if (ended)
            return;
        ended = true;
        runner.OnEnd(this, transform.position);
        Destroy(gameObject);
    }

    public void Cut() {
        if (ended)
            return;
        ended = true;
        Destroy(gameObject);
    }
}
