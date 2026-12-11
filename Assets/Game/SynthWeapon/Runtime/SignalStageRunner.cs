using System;
using System.Collections.Generic;
using UnityEngine;

// How a signal looks and sounds; children inherit their parent's
public struct StageLook
{
    public Color color;
    public TraceStyle trace;
    public VoiceSettings voice;
    // The played note gets a flying Wwise voice (children never do)
    public bool playVoice;
}

// A note, pool or echo living in the world under the Signal Stages rules
public interface IStageSignal
{
    SignalSpec Spec { get; }
    StageLook Look { get; }
    float Age { get; }
    Vector2 Position { get; }
    Vector2 Heading { get; }
    bool Alive { get; }
    // Waiting echoes aren't ready yet (beat hooks skip them)
    bool Ready { get; }
    // Removed by voice stealing: no end hooks
    void Cut();
}

// Runs the Signal Stages rules in the world: launches the signals StageProgram builds, fires
// their hooks (hit, end, beat) and keeps the voice budget, cutting the oldest signal when the
// rack would go over it. Added to the player by EnvelopeWeapon when its stage rules are on.
[DisallowMultipleComponent]
public class SignalStageRunner : MonoBehaviour
{
    // Stage depth tints (lookbook palette): the note keeps its waveform colour, then blossom,
    // brass and pale blue
    public static readonly Color[] DepthTint = {
        new Color(0.455f, 0.82f, 0.74f), new Color(0.9f, 0.66f, 0.72f),
        new Color(0.93f, 0.84f, 0.6f), new Color(0.74f, 0.8f, 0.88f),
    };

    static readonly Collider2D[] overlap = new Collider2D[32];

    EnvelopeWeapon weapon;
    readonly List<IStageSignal> live = new List<IStageSignal>();
    readonly List<IStageSignal> scratch = new List<IStageSignal>();
    long beatIndex = long.MinValue;
    float internalClock;

    public int Stolen { get; private set; }
    public int BeatCount { get; private set; }
    public float LastBeatTime { get; private set; } = -10f;
    public int Voices {
        get {
            Prune();
            return live.Count;
        }
    }
    public IReadOnlyList<IStageSignal> Live => live;
    public SynthTuning Tuning => weapon.Tuning;
    public GameObject Owner => weapon.gameObject;
    public event Action<IStageSignal> Launched;

    void Awake() {
        weapon = GetComponent<EnvelopeWeapon>();
    }

    // ---------------------------------------------------------------- playing

    // Runs a played note through the rack and launches what it becomes
    public List<IStageSignal> Play(SignalSpec seed, Vector2 origin, Vector2 direction, StageLook look, float envelopeLevel) {
        var launched = new List<IStageSignal>();
        if (weapon.Layout == null)
            return launched;
        var ctx = new StageContext { isRoot = true, envelopeLevel = envelopeLevel };
        foreach (var spec in StageProgram.Build(weapon.Layout, StageProgram.FirstDevice(weapon.Layout), seed, ctx, Tuning)) {
            IStageSignal signal = Launch(spec, origin, direction, look, null);
            if (signal != null)
                launched.Add(signal);
        }
        return launched;
    }

    IStageSignal Launch(SignalSpec s, Vector2 origin, Vector2 forward, StageLook look, Transform anchor) {
        if (weapon.Layout != null && StageProgram.Clipping(weapon.Layout, Tuning)) {
            s.damage *= Tuning.clipDamage;
            s.bonus *= Tuning.clipDamage;
            s.range *= Tuning.clipLife;
            s.life *= Tuning.clipLife;
            s.harsh = true;
        }
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector2.right;
        forward.Normalize();
        Vector2 side = new Vector2(-forward.y, forward.x);
        Vector2 position = origin + forward * s.offset.x + side * s.offset.y;
        Vector2 direction = Rotate(forward, s.angle);
        if (s.aimNearest) {
            Damageable target = NearestTarget(position, s.range + 0.5f, null);
            if (target == null)
                return null;
            direction = Rotate(((Vector2)target.transform.position - position).normalized, s.angle);
        }

        Color color = Tint(look.color, s);
        StageLook own = look;
        if (Mathf.Abs(s.pitchShift) > 0.01f)
            own.voice.pitchHz *= Mathf.Pow(2f, s.pitchShift / 12f);

        IStageSignal signal;
        switch (s.kind) {
            case SignalKind.Pool:
                signal = SignalPool.Spawn(position, direction, s, own, color, this);
                break;
            case SignalKind.Echo:
                signal = SignalEcho.Spawn(position, s, own, color, this, anchor);
                break;
            default:
                signal = NoteProjectile.SpawnStage(position, direction, s, own, color, this);
                break;
        }
        Register(signal);
        Launched?.Invoke(signal);
        return signal;
    }

    static Color Tint(Color baseColor, SignalSpec s) {
        Color color = baseColor;
        if (s.depth > 0) {
            Color tint = DepthTint[Mathf.Min(s.depth, DepthTint.Length - 1)];
            color = Color.Lerp(baseColor, tint, 0.7f);
            color.a = 0.85f;
        }
        if (s.isSplit)
            color.a *= 0.75f;
        return color;
    }

    // ---------------------------------------------------------------- hooks

    public void OnHit(IStageSignal signal, Damageable target, Vector2 point, float amount) {
        SignalSpec s = signal.Spec;
        if (s.slowSeconds > 0f) {
            var enemy = target.GetComponentInParent<Enemy>();
            if (enemy != null)
                enemy.Slow(s.slowFactor, s.slowSeconds);
        }
        if (s.decayTicks > 0)
            DamageOverTime.Apply(target, amount * s.decayShare, s.decayTicks, Owner);
        Fire(signal, SignalHook.Hit, point, target.transform);
    }

    public void OnEnd(IStageSignal signal, Vector2 point) {
        Fire(signal, SignalHook.End, point, null);
    }

    void Fire(IStageSignal signal, SignalHook hook, Vector2 at, Transform anchor) {
        SignalSpec s = signal.Spec;
        for (int i = 0; i < s.hooks.Count; i++) {
            if (s.hooks[i].hook == hook)
                SpawnChildren(signal, s.hooks[i], at, anchor);
        }
    }

    void SpawnChildren(IStageSignal parent, HookSpec hook, Vector2 at, Transform anchor) {
        if (weapon.Layout == null)
            return;
        foreach (var child in StageProgram.Spawn(weapon.Layout, parent.Spec, hook, parent.Age, Tuning))
            Launch(child, at, parent.Heading, parent.Look, anchor);
    }

    void Update() {
        if (!NextBeat())
            return;
        BeatCount++;
        LastBeatTime = Time.time;
        Prune();
        scratch.Clear();
        scratch.AddRange(live);
        foreach (var signal in scratch) {
            if (!signal.Alive || !signal.Ready)
                continue;
            SignalSpec s = signal.Spec;
            for (int i = 0; i < s.hooks.Count; i++) {
                HookSpec hook = s.hooks[i];
                if (hook.hook == SignalHook.Beat && BeatCount % Mathf.Max(1, hook.division) == 0)
                    SpawnChildren(signal, hook, signal.Position, null);
            }
        }
    }

    // The music's beat when a melody plays (its play position is the clock), else a fixed tempo
    bool NextBeat() {
        long index;
        MusicConductor music = MusicConductor.Active;
        MelodyTrack melody = music != null && music.Playing ? music.Melody : null;
        if (melody != null && melody.bpm > 1f) {
            index = (long)Math.Floor(music.TimeMs / (60000.0 / melody.bpm));
        }
        else {
            internalClock += Time.deltaTime;
            index = (long)(internalClock / (60f / Mathf.Max(1f, Tuning.beatFallbackBpm)));
        }
        bool changed = beatIndex != long.MinValue && index != beatIndex;
        beatIndex = index;
        return changed;
    }

    // ---------------------------------------------------------------- voices

    void Register(IStageSignal signal) {
        Prune();
        int voices = Mathf.Max(1, Tuning.stageVoices);
        while (live.Count >= voices) {
            IStageSignal oldest = live[0];
            live.RemoveAt(0);
            if (oldest.Alive) {
                oldest.Cut();
                Stolen++;
            }
        }
        live.Add(signal);
    }

    void Prune() {
        live.RemoveAll(s => s == null || !s.Alive);
    }

    // ---------------------------------------------------------------- helpers

    // Nearest thing that can be hit within `radius`, ignoring the player and `exclude`
    public Damageable NearestTarget(Vector2 position, float radius, HashSet<Damageable> exclude) {
        int count = Physics2D.OverlapCircleNonAlloc(position, radius, overlap);
        Damageable best = null;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < count; i++) {
            var target = overlap[i].GetComponentInParent<Damageable>();
            if (target == null || target.gameObject == Owner || (exclude != null && exclude.Contains(target)))
                continue;
            var health = target.GetComponent<Health>();
            if (health != null && health.IsDead)
                continue;
            float distance = ((Vector2)target.transform.position - position).sqrMagnitude;
            if (distance < bestDistance) {
                bestDistance = distance;
                best = target;
            }
        }
        return best;
    }

    public bool IsOwner(Collider2D other) {
        Transform root = Owner.transform;
        return other.transform == root || other.transform.IsChildOf(root)
            || (other.attachedRigidbody != null && other.attachedRigidbody.gameObject == Owner);
    }

    public static Vector2 Rotate(Vector2 v, float degrees) {
        if (degrees == 0f)
            return v;
        float r = degrees * Mathf.Deg2Rad;
        float c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }
}
