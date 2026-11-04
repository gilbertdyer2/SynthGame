using System;
using System.Collections.Generic;
using UnityEngine;

// A single played note in flight. Moves itself and sweeps a circle cast each frame
// (no Rigidbody) so fast notes can't tunnel and piercing is exact.
public class NoteProjectile : MonoBehaviour
{
    public struct Settings
    {
        public float damage;
        public float critChance;
        public float critMultiplier;
        public int pierce;
        public float speed;
        public float range;
        public float radius;
        public float wobbleAmplitude;
        public float wobbleFrequency;
        public float level;
        public bool isEcho;
        public Color color;
        public GameObject owner;
        public SynthPatch patch;
        public bool playVoice;
        // Long-lived object that runs audio coroutines (the projectile may be gone first)
        public MonoBehaviour audioRunner;
    }

    static Sprite circleSprite;
    static Material trailMaterial;
    static readonly RaycastHit2D[] castBuffer = new RaycastHit2D[16];
    static readonly IComparer<RaycastHit2D> byDistance = Comparer<RaycastHit2D>.Create((a, b) => a.distance.CompareTo(b.distance));

    Settings settings;
    Vector2 origin;
    Vector2 direction;
    Vector2 side;
    Vector2 lastPosition;
    float travelled;
    float age;
    int pierceLeft;
    bool voicePlaying;
    bool despawned;
    readonly HashSet<Damageable> alreadyHit = new HashSet<Damageable>();

    public Settings Config => settings;

    public static NoteProjectile Spawn(Vector2 position, Vector2 direction, Settings settings) {
        var go = new GameObject(settings.isEcho ? "Note (echo)" : "Note");
        go.transform.position = position;
        go.transform.localScale = Vector3.one * settings.radius * 2f;

        var sprite = go.AddComponent<SpriteRenderer>();
        sprite.sprite = CircleSprite;
        sprite.color = settings.color;
        sprite.sortingOrder = 5;

        var trail = go.AddComponent<TrailRenderer>();
        trail.sharedMaterial = TrailMaterial;
        trail.time = 0.12f;
        trail.minVertexDistance = 0.05f;
        trail.widthMultiplier = settings.radius * 1.5f;
        trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        trail.startColor = settings.color;
        trail.endColor = new Color(settings.color.r, settings.color.g, settings.color.b, 0f);
        trail.sortingOrder = 4;

        var note = go.AddComponent<NoteProjectile>();
        note.Launch(position, direction, settings);
        return note;
    }

    void Launch(Vector2 position, Vector2 dir, Settings config) {
        settings = config;
        origin = position;
        lastPosition = position;
        direction = dir.sqrMagnitude > 0f ? dir.normalized : Vector2.right;
        side = new Vector2(-direction.y, direction.x);
        pierceLeft = config.pierce;

        if (config.playVoice && config.patch != null && SynthAudio.Ready) {
            SynthAudio.ApplyPatch(SynthAudio.ProjectilePrefix, gameObject, config.patch, config.patch.pitchHz);
            SynthAudio.SetVolume(SynthAudio.ProjectilePrefix, gameObject, 0.35f * config.level);
            voicePlaying = SynthAudio.Post("Projectile_Play", gameObject) != 0;
        }
    }

    void Update() {
        float dt = Time.deltaTime;
        age += dt;
        travelled = Mathf.Min(travelled + settings.speed * dt, settings.range);

        Vector2 next = PositionAt(travelled, age);
        Sweep(lastPosition, next);
        if (despawned)
            return;

        lastPosition = next;
        transform.position = next;
        if (travelled >= settings.range)
            Despawn();
    }

    Vector2 PositionAt(float distance, float time) {
        Vector2 position = origin + direction * distance;
        if (settings.wobbleAmplitude > 0f) {
            // Ease in over the first unit so the wobble starts at the muzzle
            float easeIn = Mathf.Clamp01(distance);
            position += side * Mathf.Sin(time * settings.wobbleFrequency * 2f * Mathf.PI) * settings.wobbleAmplitude * easeIn;
        }
        return position;
    }

    void Sweep(Vector2 from, Vector2 to) {
        Vector2 delta = to - from;
        float distance = delta.magnitude;
        if (distance <= 0f)
            return;

        int count = Physics2D.CircleCastNonAlloc(from, settings.radius, delta / distance, castBuffer, distance);
        Array.Sort(castBuffer, 0, count, byDistance);

        for (int i = 0; i < count; i++) {
            Collider2D other = castBuffer[i].collider;
            if (other == null || IsOwner(other))
                continue;

            var target = other.GetComponentInParent<Damageable>();
            if (target != null) {
                if (!alreadyHit.Add(target))
                    continue;
                HitTarget(target, castBuffer[i].point);
                if (--pierceLeft < 0) {
                    Despawn();
                    return;
                }
            }
            else if (!other.isTrigger) {
                // Walls and other solid scenery stop the note
                Despawn();
                return;
            }
        }
    }

    void HitTarget(Damageable target, Vector2 point) {
        bool crit = UnityEngine.Random.value < settings.critChance;
        target.TakeHit(new DamageInfo {
            amount = settings.damage * (crit ? settings.critMultiplier : 1f),
            isCrit = crit,
            isEcho = settings.isEcho,
            point = point,
            direction = direction,
            source = settings.owner,
        });

        if (settings.patch != null)
            SynthAudio.PlayImpact(target.gameObject, settings.patch, settings.level, settings.audioRunner);
    }

    bool IsOwner(Collider2D other) {
        if (settings.owner == null)
            return false;
        Transform root = settings.owner.transform;
        return other.transform == root || other.transform.IsChildOf(root)
            || (other.attachedRigidbody != null && other.attachedRigidbody.gameObject == settings.owner);
    }

    void Despawn() {
        if (despawned)
            return;
        despawned = true;
        // Stop before destroying: AkGameObj may unregister first during OnDestroy
        if (voicePlaying)
            SynthAudio.Post("Projectile_Stop", gameObject);
        Destroy(gameObject);
    }

    static Sprite CircleSprite {
        get {
            if (circleSprite == null)
                circleSprite = CreateCircleSprite(64);
            return circleSprite;
        }
    }

    static Material TrailMaterial {
        get {
            if (trailMaterial == null)
                trailMaterial = new Material(Shader.Find("Sprites/Default"));
            return trailMaterial;
        }
    }

    // Soft-edged white disc, 1 world unit across
    static Sprite CreateCircleSprite(int size) {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        float center = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++) {
            for (int x = 0; x < size; x++) {
                float d = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center)) / center;
                float alpha = Mathf.Clamp01((1f - d) * 6f);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
