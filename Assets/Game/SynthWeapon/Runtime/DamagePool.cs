using System.Collections.Generic;
using UnityEngine;

// A lingering pool of damage left where a reverb'd note lands: deals its damage in even
// ticks over its lifetime to every Damageable inside (except whoever played it).
public class DamagePool : MonoBehaviour
{
    const float TickInterval = SynthTuning.PoolTickSeconds;

    static readonly Collider2D[] overlapBuffer = new Collider2D[32];
    static readonly HashSet<Damageable> tickTargets = new HashSet<Damageable>();

    float radius;
    float damagePerTick;
    int ticksLeft;
    float tickClock;
    float lifetime;
    float age;
    GameObject owner;
    SpriteRenderer sprite;
    Color color;

    public static readonly List<DamagePool> Active = new List<DamagePool>();

    public static DamagePool Spawn(Vector2 position, float radius, float totalDamage, float seconds, Color color, GameObject owner) {
        var renderer = RuntimeArt.CreateSprite("Reverb Pool", RuntimeArt.Circle, color, Vector2.one * radius * 2f, 1);
        renderer.transform.position = Ground.On(position);
        var pool = renderer.gameObject.AddComponent<DamagePool>();
        int ticks = Mathf.Max(1, Mathf.RoundToInt(seconds / TickInterval));
        pool.radius = radius;
        pool.ticksLeft = ticks;
        pool.damagePerTick = totalDamage / ticks;
        pool.lifetime = ticks * TickInterval;
        pool.owner = owner;
        pool.sprite = renderer;
        pool.color = color;
        return pool;
    }

    void OnEnable() {
        Active.Add(this);
    }

    void OnDisable() {
        Active.Remove(this);
    }

    void Update() {
        age += Time.deltaTime;
        tickClock += Time.deltaTime;
        while (tickClock >= TickInterval && ticksLeft > 0) {
            tickClock -= TickInterval;
            ticksLeft--;
            Tick();
        }

        if (sprite != null) {
            float fade = 1f - Mathf.Clamp01(age / Mathf.Max(lifetime, 0.01f));
            sprite.color = new Color(color.r, color.g, color.b, 0.22f * fade + 0.05f);
        }
        if (ticksLeft <= 0)
            Destroy(gameObject);
    }

    void Tick() {
        int count = Physics2D.OverlapCircleNonAlloc(transform.position, radius, overlapBuffer);
        tickTargets.Clear();
        for (int i = 0; i < count; i++) {
            var target = overlapBuffer[i].GetComponentInParent<Damageable>();
            if (target == null || (owner != null && target.gameObject == owner) || !tickTargets.Add(target))
                continue;
            target.TakeHit(new DamageInfo {
                amount = damagePerTick,
                isEcho = true,
                point = target.transform.position,
                direction = Vector2.zero,
                source = owner,
            });
        }
    }
}
