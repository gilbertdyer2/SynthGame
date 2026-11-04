using System;
using System.Collections.Generic;
using UnityEngine;

// The synth weapon: the attack button is a key. Press/hold/release play the patch's
// envelope, the envelope's events become hits, the signal chain reshapes them, and the
// patch's tone decides how hard and how far they land.
[DisallowMultipleComponent]
public class EnvelopeWeapon : MonoBehaviour
{
    [SerializeField] SynthTuning tuning;
    [SerializeField] SynthPatch patch = new SynthPatch();
    [Tooltip("Where notes spawn from; defaults to this transform")]
    [SerializeField] Transform muzzle;
    [SerializeField] float muzzleOffset = 0.6f;
    [Tooltip("Meta-progression unlock: lets the Special button drive the patch's mod slot")]
    [SerializeField] bool modSlotUnlocked = true;
    [Tooltip("Give big hits (bursts, charged shots) their own flying voice")]
    [SerializeField] bool projectileVoices = true;

    struct PendingHit
    {
        public float fireAt;
        public HitSpec hit;
        public Vector2 direction;
    }

    readonly List<EnvelopeEvent> events = new List<EnvelopeEvent>();
    readonly List<HitSpec> hits = new List<HitSpec>();
    readonly List<PendingHit> pending = new List<PendingHit>();
    SynthVoice voice;
    Vector2 aim = Vector2.right;
    float modClock;

    // Input, set every frame by SynthPlayerInput (or by tests)
    public bool Gate { get; set; }
    public bool SpecialHeld { get; set; }
    public Vector2 AimDirection {
        get => aim;
        set { if (value.sqrMagnitude > 0.0001f) aim = value.normalized; }
    }

    public SynthTuning Tuning => tuning != null ? tuning : SynthTuning.Fallback;
    public SynthPatch Patch => patch;
    public float MuzzleOffset => muzzleOffset;
    public PatchStats Stats { get; private set; }
    public EnvelopeRunner Runner { get; private set; }
    public bool ModSlotUnlocked {
        get => modSlotUnlocked;
        set => modSlotUnlocked = value;
    }
    public bool ModActive => modSlotUnlocked && SpecialHeld && patch.modSlot != ModTarget.None;

    public event Action<PatchStats> PatchChanged;
    public event Action<HitSpec, NoteProjectile> Fired;

    void Awake() {
        voice = GetComponent<SynthVoice>();
        Rebuild();
    }

    // Live-apply inspector edits during play
    void OnValidate() {
        if (Application.isPlaying && Runner != null)
            Rebuild();
    }

    public void SetTuning(SynthTuning newTuning) {
        tuning = newTuning;
        Rebuild();
    }

    public void ApplyPatch(SynthPatch newPatch) {
        patch = newPatch.Clone();
        Rebuild();
    }

    void Rebuild() {
        if (patch.chain == null || patch.chain.Length != SynthPatch.ChainSlots)
            Array.Resize(ref patch.chain, SynthPatch.ChainSlots);

        Stats = PatchStats.Compute(patch, Tuning);
        if (Runner == null) {
            Runner = new EnvelopeRunner(Stats.Envelope);
        }
        else {
            // Start clean: a note begun under the old shape may not be valid under the new one
            Runner.Params = Stats.Envelope;
            Runner.Reset();
        }

        if (voice != null)
            voice.ApplyPatch(patch);
        PatchChanged?.Invoke(Stats);
    }

    void Update() {
        events.Clear();
        Runner.Tick(Time.deltaTime, Gate, events);

        if (events.Count > 0) {
            hits.Clear();
            foreach (var e in events) {
                hits.Add(new HitSpec { source = e.type, damageAtFullLevel = e.damageAtFullLevel, level = e.level });
            }
            SignalChain.Process(hits, patch.chain, Tuning);

            foreach (var hit in hits) {
                if (hit.delay <= 0f)
                    Fire(hit, aim);
                else
                    pending.Add(new PendingHit { fireAt = Time.time + hit.delay, hit = hit, direction = aim });
            }
        }

        // Echoes repeat in the direction they were played, from wherever you are now
        for (int i = pending.Count - 1; i >= 0; i--) {
            if (Time.time >= pending[i].fireAt) {
                Fire(pending[i].hit, pending[i].direction);
                pending.RemoveAt(i);
            }
        }

        modClock = ModActive ? modClock + Time.deltaTime : 0f;
        if (voice != null)
            voice.Follow(Runner.Stage, Runner.Level, VibratoCents());
    }

    float VibratoCents() {
        if (!ModActive || patch.modSlot != ModTarget.Vibrato)
            return 0f;
        return Mathf.Sin(modClock * Tuning.vibratoFrequency * 2f * Mathf.PI) * Tuning.vibratoCents;
    }

    void Fire(HitSpec hit, Vector2 direction) {
        ToneStats tone = Stats.Tone;
        float damage = hit.Damage * tone.damageMultiplier;
        if (damage <= 0.01f)
            return;

        float sourceScale = hit.source == EnvelopeEventType.Stream ? 0.7f
                          : hit.source == EnvelopeEventType.ReleaseShot ? 1.5f
                          : 1f;
        float radius = Mathf.Lerp(0.12f, 0.22f, tone.harshness) * sourceScale * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(hit.level));

        Color color = WaveformInfo.DisplayColor(patch.waveform);
        if (patch.layerHasOwnWaveform)
            color = Color.Lerp(color, WaveformInfo.DisplayColor(patch.layerWaveform), 0.35f);
        if (hit.isEcho)
            color.a = 0.6f;

        bool vibrato = ModActive && patch.modSlot == ModTarget.Vibrato;
        var settings = new NoteProjectile.Settings {
            damage = damage,
            critChance = tone.critChance,
            critMultiplier = Tuning.critMultiplier,
            pierce = tone.pierce,
            speed = Stats.ProjectileSpeed,
            range = Stats.Range,
            radius = radius,
            wobbleAmplitude = vibrato ? Tuning.vibratoAmplitude : 0f,
            wobbleFrequency = Tuning.vibratoFrequency,
            level = hit.level,
            isEcho = hit.isEcho,
            color = color,
            owner = gameObject,
            patch = patch,
            playVoice = projectileVoices && !hit.isEcho && hit.source != EnvelopeEventType.Stream,
            audioRunner = this,
        };

        Vector2 from = muzzle != null ? (Vector2)muzzle.position : (Vector2)transform.position;
        var note = NoteProjectile.Spawn(from + direction * muzzleOffset, direction, settings);
        Fired?.Invoke(hit, note);
    }
}
