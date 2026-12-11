using System;
using System.Collections.Generic;
using UnityEngine;

// An enemy shot: the bassoon's air burst. Sweeps a circle cast each frame (no rigidbody):
// hurts the player, stops at walls and cover, ignores other enemies, passes through a dashing
// player. Drawn as an actor model so it is obvious and clearly outlined: a pale core in a red
// collar (flat colours, plus the actors' dark outline).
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
    Color popColor;
    float height;
    float travelled;

    // Set to handle touching the player yourself instead of dealing damage (the tutorial's
    // checkpoint: a hit sends you back). Not called while the player can't be hurt (a dash).
    public System.Action<PlayerController> TouchedPlayer;
    // Seconds it flies before it fades out
    public float Lifetime { get => lifetime; set => lifetime = value; }

    // The height shots settle at (presentation only), and how far they take to sink to it
    const float CruiseHeight = 0.9f;
    const float SinkDistance = 4.5f;
    // The model is built for this collision radius and scaled to others
    const float ModelRadius = 0.15f;

    static Mesh mesh;

    static Mesh Mesh {
        get {
            if (mesh == null) {
                var draw = new ActorDraw(true);
                draw.Begin();
                if (draw.Part("Enemy Shot")) {
                    draw.Ball(0.13f, ActorMat.Shot);
                    // The collar faces along the flight
                    draw.RX(-Mathf.PI / 2f);
                    draw.Ring(0.2f, 0.05f, ActorMat.ShotRing);
                }
                mesh = draw.Parts[0].ToMesh();
                mesh.hideFlags = HideFlags.HideAndDontSave;
            }
            return mesh;
        }
    }

    // `startHeight` is where the shot leaves the muzzle; it sinks to its cruising height
    public static EnemyProjectile Fire(Vector2 position, Vector2 velocity, float damage, float radius, Color color, GameObject owner, float startHeight = CruiseHeight) {
        CityLighting.ApplyFallback();
        var go = new GameObject("Enemy Shot");
        go.transform.position = View.Lift(position, startHeight);
        go.transform.rotation = View.ModelRotation * Quaternion.Euler(0f, Mathf.Atan2(velocity.x, velocity.y) * Mathf.Rad2Deg, 0f);
        go.transform.localScale = Vector3.one * (radius / ModelRadius);
        go.AddComponent<MeshFilter>().sharedMesh = Mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = ActorRig.SharedMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

        var projectile = go.AddComponent<EnemyProjectile>();
        projectile.velocity = velocity;
        projectile.damage = damage;
        projectile.radius = radius;
        projectile.owner = owner;
        projectile.popColor = color;
        projectile.height = startHeight;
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
                if (TouchedPlayer != null) {
                    if (player.IsInvulnerable || player.IsDead)
                        continue;
                    TouchedPlayer(player);
                    Pop(castBuffer[i].point);
                    return;
                }
                if (player.Damageable != null && player.Damageable.TakeHit(new DamageInfo {
                        amount = damage, point = castBuffer[i].point, direction = velocity.normalized, source = owner,
                    })) {
                    Pop(castBuffer[i].point);
                    return;
                }
                continue;
            }
            if (Obstacles.BlocksShots(other)) {
                Pop(castBuffer[i].point);
                return;
            }
        }
        travelled += distance;
        Vector2 at = from + step;
        float floor = Ground.HeightAt(at);
        floorHeight = float.IsNaN(floorHeight) ? Ground.HeightAt(from) : Mathf.MoveTowards(floorHeight, floor, (floor > floorHeight ? 14f : 5f) * Time.deltaTime);
        transform.position = new Vector3(at.x, at.y, -(floorHeight + Mathf.Lerp(height, CruiseHeight, Mathf.Clamp01(travelled / SinkDistance))));
    }

    float floorHeight = float.NaN;

    void Pop(Vector2 point) {
        Fx.Burst(point, new Color(popColor.r, popColor.g, popColor.b, 0.9f), 5, 2.5f, 0.12f, 0.2f);
        Destroy(gameObject);
    }
}
