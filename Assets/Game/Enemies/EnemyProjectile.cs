using System;
using System.Collections.Generic;
using UnityEngine;

// Simple enemy bullet. Sweeps a circle cast each frame (no rigidbody): hurts the player,
// stops at walls and cover, ignores other enemies. Passes through a dashing player.
public class EnemyProjectile : MonoBehaviour
{
    public static readonly List<EnemyProjectile> Active = new List<EnemyProjectile>();

    static readonly RaycastHit2D[] castBuffer = new RaycastHit2D[8];
    static readonly IComparer<RaycastHit2D> byDistance = Comparer<RaycastHit2D>.Create((a, b) => a.distance.CompareTo(b.distance));

    Vector2 velocity;
    float damage;
    float radius;
    float lifetime = 4f;
    GameObject owner;

    public static EnemyProjectile Fire(Vector2 position, Vector2 velocity, float damage, float radius, Color color, GameObject owner) {
        var sprite = RuntimeArt.CreateSprite("Enemy Bullet", RuntimeArt.Circle, color, Vector2.one * radius * 2.6f, 20);
        sprite.transform.position = position;
        var core = RuntimeArt.CreateSprite("Core", RuntimeArt.Circle, new Color(1f, 0.95f, 0.85f), Vector2.one * 0.45f, 21, sprite.transform);
        core.transform.localPosition = Vector3.zero;

        var projectile = sprite.gameObject.AddComponent<EnemyProjectile>();
        projectile.velocity = velocity;
        projectile.damage = damage;
        projectile.radius = radius;
        projectile.owner = owner;
        return projectile;
    }

    public static void ClearAll() {
        for (int i = Active.Count - 1; i >= 0; i--) {
            if (Active[i] != null)
                Destroy(Active[i].gameObject);
        }
        Active.Clear();
    }

    void OnEnable() => Active.Add(this);
    void OnDisable() => Active.Remove(this);

    void Update() {
        float dt = Time.deltaTime;
        lifetime -= dt;
        if (lifetime <= 0f) {
            Destroy(gameObject);
            return;
        }

        Vector2 from = transform.position;
        Vector2 step = velocity * dt;
        float distance = step.magnitude;
        int count = Physics2D.CircleCastNonAlloc(from, radius, step / Mathf.Max(distance, 0.0001f), castBuffer, distance);
        Array.Sort(castBuffer, 0, count, byDistance);

        for (int i = 0; i < count; i++) {
            Collider2D other = castBuffer[i].collider;
            if (other == null || (owner != null && other.transform.IsChildOf(owner.transform)))
                continue;

            var player = other.GetComponentInParent<PlayerController>();
            if (player != null) {
                if (player.Damageable != null && player.Damageable.TakeHit(new DamageInfo {
                        amount = damage, point = castBuffer[i].point, direction = velocity.normalized, source = owner,
                    })) {
                    Pop(castBuffer[i].point);
                    return;
                }
                continue;
            }
            if (Obstacles.IsObstacle(other)) {
                Pop(castBuffer[i].point);
                return;
            }
        }
        transform.position = from + step;
    }

    void Pop(Vector2 point) {
        Fx.Burst(point, new Color(1f, 0.6f, 0.3f, 0.9f), 5, 2.5f, 0.12f, 0.2f);
        Destroy(gameObject);
    }
}
