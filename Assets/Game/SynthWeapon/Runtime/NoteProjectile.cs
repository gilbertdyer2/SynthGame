using System;
using System.Collections.Generic;
using UnityEngine;

// A single played note in flight. Moves itself and sweeps a circle cast each frame
// (no Rigidbody) so fast notes can't tunnel and piercing is exact. Leaves a damage pool
// where it first lands if the rack gave it one (Reverb). Draws its waveform behind it as an
// oscilloscope trace (NoteTrace) and rings the waveform out on impact (WaveRing).
// Under the Signal Stages rules it is also a signal: it can turn (Spatial), phase-snap toward
// enemies (Phaser) and tells its SignalStageRunner when it hits something and when it ends.
public class NoteProjectile : MonoBehaviour, IStageSignal
{
    public struct Settings
    {
        public float damage;
        // The part of `damage` a Distortion added (its own damage number)
        public float bonus;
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
        // What the oscilloscope trace draws (the patch's waveform, shaped by the rack)
        public TraceStyle trace;
        public GameObject owner;
        public VoiceSettings voice;
        public bool playVoice;
        public bool impactSound;
        // Reverb: damage dealt over poolSeconds to everything in a pool where the note lands
        public float poolDamage;
        public float poolRadius;
        public float poolSeconds;
        // Long-lived object that runs audio coroutines (the projectile may be gone first)
        public MonoBehaviour audioRunner;
        // Signal Stages (null under the classic rack)
        public SignalSpec stage;
        public StageLook look;
        public SignalStageRunner runner;
    }

    static Sprite circleSprite;
    static Material trailMaterial;
    static readonly RaycastHit2D[] castBuffer = new RaycastHit2D[16];
    static readonly IComparer<RaycastHit2D> byDistance = Comparer<RaycastHit2D>.Create((a, b) => a.distance.CompareTo(b.distance));

    Settings settings;
    NoteTrace trace;
    Vector2 origin;
    Vector2 direction;
    Vector2 side;
    Vector2 lastPosition;
    float travelled;
    float age;
    int pierceLeft;
    bool voicePlaying;
    bool despawned;
    bool poolPlaced;
    bool cut;
    float seekClock;
    readonly HashSet<Damageable> alreadyHit = new HashSet<Damageable>();

    public Settings Config => settings;

    // IStageSignal
    public SignalSpec Spec => settings.stage;
    public StageLook Look => settings.look;
    public float Age => age;
    public Vector2 Position => lastPosition;
    public Vector2 Heading => direction;
    public bool Alive => this != null && !despawned;
    public bool Ready => true;

    public void Cut() {
        cut = true;
        Despawn();
    }

    // A note as a Signal Stages signal: its numbers come from the spec, its look from the parent
    public static NoteProjectile SpawnStage(Vector2 position, Vector2 direction, SignalSpec spec, StageLook look, Color color, SignalStageRunner runner) {
        bool child = spec.depth > 0;
        var settings = new Settings {
            damage = spec.damage,
            bonus = spec.bonus,
            critChance = spec.critChance,
            critMultiplier = runner.Tuning.critMultiplier,
            pierce = spec.pierce,
            speed = spec.speed,
            range = spec.range,
            radius = spec.radius,
            level = spec.level,
            isEcho = child,
            color = color,
            trace = look.trace,
            owner = runner.Owner,
            voice = look.voice,
            playVoice = look.playVoice && !child && !spec.isSplit,
            impactSound = spec.depth <= 1 && !spec.isSplit,
            audioRunner = runner,
            stage = spec,
            look = look,
            runner = runner,
        };
        return Spawn(position, direction, settings);
    }

    public static NoteProjectile Spawn(Vector2 position, Vector2 direction, Settings settings) {
        var go = new GameObject(settings.isEcho ? "Note (echo)" : "Note");
        go.transform.position = View.Lift(position, View.ShotHeight);
        go.transform.localScale = Vector3.one * settings.radius * 2f;
        View.Stand(go.transform);

        var sprite = go.AddComponent<SpriteRenderer>();
        sprite.sprite = CircleSprite;
        sprite.color = settings.color;
        sprite.sortingOrder = View.ActorOrder;

        var note = go.AddComponent<NoteProjectile>();
        note.trace = NoteTrace.Create(position, settings.trace, TraceAmplitude(settings), settings.color,
                                      settings.color.a, settings.isEcho);
        if (note.trace == null)
            AddPlainTrail(go, settings);
        note.Launch(position, direction, settings);
        return note;
    }

    // Trace height in metres: bigger, louder notes draw taller waves
    static float TraceAmplitude(Settings s) {
        float size = Mathf.Lerp(0.8f, 1.3f, Mathf.InverseLerp(0.1f, 0.3f, s.radius));
        return 0.17f * size * s.trace.HeightFor(s.level);
    }

    // Fallback when the trace shader is unavailable
    static void AddPlainTrail(GameObject go, Settings settings) {
        var trail = go.AddComponent<TrailRenderer>();
        trail.sharedMaterial = TrailMaterial;
        trail.time = 0.12f;
        trail.minVertexDistance = 0.05f;
        trail.widthMultiplier = settings.radius * 1.5f;
        trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        trail.startColor = settings.color;
        trail.endColor = new Color(settings.color.r, settings.color.g, settings.color.b, 0f);
        trail.sortingOrder = View.ActorOrder - 1;
    }

    void Launch(Vector2 position, Vector2 dir, Settings config) {
        settings = config;
        origin = position;
        lastPosition = position;
        direction = dir.sqrMagnitude > 0f ? dir.normalized : Vector2.right;
        side = new Vector2(-direction.y, direction.x);
        pierceLeft = config.pierce;

        if (config.playVoice && SynthAudio.Ready) {
            SynthAudio.ApplyVoice(SynthAudio.ProjectilePrefix, gameObject, config.voice, config.voice.pitchHz);
            SynthAudio.SetVolume(SynthAudio.ProjectilePrefix, gameObject, 0.35f * config.level);
            voicePlaying = SynthAudio.Post("Projectile_Play", gameObject) != 0;
        }
    }

    void Update() {
        float dt = Time.deltaTime;
        age += dt;
        Vector2 next;
        if (Steered) {
            next = SteerStep(dt);
            if (despawned)
                return;
        }
        else {
            travelled = Mathf.Min(travelled + settings.speed * dt, settings.range);
            next = PositionAt(travelled, age);
        }
        Sweep(lastPosition, next);
        if (despawned)
            return;

        lastPosition = next;
        transform.position = ShotPoint(next, dt);
        if (trace != null)
            trace.Feed(next, transform.position.z);
        if (travelled >= settings.range) {
            PlacePool(next);
            Despawn();
        }
    }

    // Shot height over raised floors: it keeps the height it was played at and eases toward the
    // floor below (a note played off a terrace glides down instead of dropping a step)
    float floorHeight = float.NaN;
    Vector3 ShotPoint(Vector2 ground, float dt) {
        float floor = Ground.HeightAt(ground);
        floorHeight = float.IsNaN(floorHeight) ? Ground.HeightAt(lastPosition) : floorHeight;
        floorHeight = Mathf.MoveTowards(floorHeight, floor, (floor > floorHeight ? 14f : 5f) * Mathf.Max(dt, 0.001f));
        return new Vector3(ground.x, ground.y, -(floorHeight + View.ShotHeight));
    }

    bool Steered => settings.stage != null && (settings.stage.turn != 0f || settings.stage.seekRadius > 0f);

    // Stage notes that turn or seek move step by step instead of along a fixed line. Phaser
    // snaps: a few times a second the note jumps part of the way toward the nearest enemy.
    Vector2 SteerStep(float dt) {
        SignalSpec stage = settings.stage;
        Vector2 current = lastPosition;
        if (stage.seekRadius > 0f) {
            seekClock -= dt;
            if (seekClock <= 0f) {
                seekClock = 1f / Mathf.Max(0.5f, stage.seekRate);
                Damageable target = settings.runner.NearestTarget(current, stage.seekRadius, alreadyHit);
                if (target != null) {
                    Vector2 to = (Vector2)target.transform.position - current;
                    direction = to.normalized;
                    float jump = Mathf.Min(settings.runner.Tuning.phaserSnap, Mathf.Max(0f, to.magnitude - settings.radius));
                    Fx.Ring(current, settings.radius * 2.2f, settings.color, 0.2f, 0.04f);
                    Vector2 snapped = current + direction * jump;
                    travelled += jump;
                    Sweep(current, snapped);
                    if (despawned)
                        return current;
                    current = snapped;
                    lastPosition = snapped;
                    if (trace != null)
                        trace.Feed(snapped);
                }
            }
        }
        if (stage.turn != 0f)
            direction = SignalStageRunner.Rotate(direction, stage.turn * dt).normalized;
        float step = Mathf.Min(settings.speed * dt, Mathf.Max(0f, settings.range - travelled));
        travelled += step;
        return current + direction * step;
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
                PlacePool(castBuffer[i].point);
                if (--pierceLeft < 0) {
                    Despawn();
                    return;
                }
            }
            else if (!other.isTrigger && !Obstacles.IsLow(other)) {
                // Walls and other solid scenery stop the note (it flies over water and drops)
                PlacePool(castBuffer[i].centroid);
                Despawn();
                return;
            }
        }
    }

    void HitTarget(Damageable target, Vector2 point) {
        bool crit = UnityEngine.Random.value < settings.critChance;
        float amount = settings.damage * (crit ? settings.critMultiplier : 1f);
        target.TakeHit(new DamageInfo {
            amount = amount,
            bonus = Mathf.Min(amount, settings.bonus * (crit ? settings.critMultiplier : 1f)),
            isCrit = crit,
            isEcho = settings.isEcho,
            point = point,
            direction = direction,
            source = settings.owner,
        });

        if (settings.impactSound) {
            SynthAudio.PlayImpact(target.gameObject, settings.voice, settings.level, settings.audioRunner);
            HitEcho.Play(target.gameObject, point, settings.voice, settings.level, settings.audioRunner);
        }
        WaveRing.Spawn(point, target, settings.trace, settings.color, settings.color.a, Mathf.Lerp(0.45f, 0.75f, Mathf.Clamp01(settings.level)));
        if (settings.runner != null)
            settings.runner.OnHit(this, target, point, amount);
    }

    void PlacePool(Vector2 point) {
        if (poolPlaced || settings.poolDamage <= 0f || settings.poolSeconds <= 0f)
            return;
        poolPlaced = true;
        DamagePool.Spawn(point, settings.poolRadius, settings.poolDamage, settings.poolSeconds, settings.color, settings.owner);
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
        if (settings.runner != null && !cut)
            settings.runner.OnEnd(this, lastPosition);
        if (trace != null) {
            trace.Feed(lastPosition);
            trace.Release();
        }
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
