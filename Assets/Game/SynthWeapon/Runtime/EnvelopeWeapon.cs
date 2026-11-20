using System;
using System.Collections.Generic;
using UnityEngine;

// The synth weapon: the attack button is a key. Press/hold/release play the patch's
// envelope, the envelope's events become hits, the rack's effects reshape them, and the
// patch's tone decides how hard and how far they land. LFOs in the rack move knobs every
// frame, so stats are re-derived each frame while any LFO has a target.
// With `signalStages` on, the rack is read by the Signal Stages rules instead (StageProgram,
// run in the world by SignalStageRunner): up to stageSlots modules, and each played note
// becomes a signal that spawns pools, echoes and notes in stages.
[DisallowMultipleComponent]
public class EnvelopeWeapon : MonoBehaviour
{
    [SerializeField] SynthTuning tuning;
    [SerializeField] SynthPatch patch = new SynthPatch();
    [Tooltip("Modules owned but not in the rack")]
    [SerializeField] ModuleInventory inventory = new ModuleInventory();
    [Tooltip("Where notes spawn from; defaults to this transform")]
    [SerializeField] Transform muzzle;
    [SerializeField] float muzzleOffset = 0.6f;
    [Tooltip("Meta-progression unlock: lets the Special button drive the patch's mod slot")]
    [SerializeField] bool modSlotUnlocked = true;
    [Tooltip("Give big hits (bursts, charged shots) their own flying voice")]
    [SerializeField] bool projectileVoices = true;
    [Tooltip("Prototype: start with one Common copy of these modules in the inventory")]
    [SerializeField] ModuleKind[] starterModules = { ModuleKind.Lfo, ModuleKind.Delay, ModuleKind.Distortion, ModuleKind.Filter };
    [Tooltip("Read the rack by the Signal Stages rules (Note / Hit / Split / Spawn / Modifier / Routing) instead of the classic effect chain")]
    [SerializeField] bool signalStages;

    struct PendingHit
    {
        public float fireAt;
        public HitSpec hit;
        public Vector2 direction;
        public float pitchHz;
    }

    readonly List<EnvelopeEvent> events = new List<EnvelopeEvent>();
    readonly List<HitSpec> hits = new List<HitSpec>();
    readonly List<PendingHit> pending = new List<PendingHit>();
    SynthVoice voice;
    Vector2 aim = Vector2.right;
    float modClock;
    EnvelopeShapeKind builtShape;
    int notesStarted;
    float melodyHz;

    // Input, set every frame by SynthPlayerInput (or by tests)
    public bool Gate { get; set; }
    public bool SpecialHeld { get; set; }
    public Vector2 AimDirection {
        get => aim;
        set { if (value.sqrMagnitude > 0.0001f) aim = value.normalized; }
    }

    public SynthTuning Tuning => tuning != null ? tuning : SynthTuning.Fallback;
    public SynthPatch Patch => patch;
    public ModuleInventory Inventory => inventory;
    public float MuzzleOffset => muzzleOffset;
    public PatchStats Stats { get; private set; }
    public RackLayout Layout { get; private set; }
    public RackModulator Modulator { get; private set; }
    public EnvelopeRunner Runner { get; private set; }
    public bool ModSlotUnlocked {
        get => modSlotUnlocked;
        set => modSlotUnlocked = value;
    }
    // The voice as it sounds now: the patch's, at the melody's note when music is playing,
    // shifted by the Octave knob (Voice.pitchHz is the default pitch × the octave factor).
    public VoiceSettings CurrentVoice {
        get {
            VoiceSettings current = Stats.Voice;
            if (melodyHz > 0f)
                current.pitchHz = melodyHz * current.pitchHz / SynthKnobs.DefaultPitchHz;
            return current;
        }
    }
    // The melody note being played (0 when no music is driving the pitch)
    public float MelodyHz => melodyHz;
    public bool ModActive => modSlotUnlocked && SpecialHeld && patch.modSlot != ModTarget.None;
    public SignalStageRunner Stages { get; private set; }
    public bool SignalStages {
        get => signalStages;
        set {
            if (value == signalStages)
                return;
            signalStages = value;
            Rebuild();
        }
    }

    // Raised when the rack's structure or the patch is replaced (not for knob turns)
    public event Action<PatchStats> PatchChanged;
    public event Action<HitSpec, NoteProjectile> Fired;

    void Awake() {
        voice = GetComponent<SynthVoice>();
        if (inventory == null || inventory.slots == null || inventory.slots.Length == 0)
            inventory = new ModuleInventory();
        if (inventory.Count == 0 && starterModules != null) {
            foreach (var kind in starterModules)
                inventory.Add(ModuleInstance.Create(Tuning.GetModule(kind)));
        }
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

    // Call after changing the rack's order/contents, a level, the shape or a waveform
    public void RackChanged() {
        Rebuild();
    }

    // Call after turning a knob through Layout (cheap: no layout rebuild, LFO phases kept)
    public void KnobsChanged() {
        Recompute();
    }

    void Rebuild() {
        patch.synth = patch.synth ?? new SynthDevice();
        patch.rack = patch.rack ?? new Rack();
        FitRack();

        Layout = RackLayout.Build(patch, Tuning);
        Layout.StageRules = signalStages;
        Modulator = new RackModulator(Layout);
        if (signalStages && Stages == null) {
            Stages = GetComponent<SignalStageRunner>();
            if (Stages == null)
                Stages = gameObject.AddComponent<SignalStageRunner>();
        }
        Stats = PatchStats.Compute(patch, Tuning, Layout);
        if (Runner == null) {
            Runner = new EnvelopeRunner(Stats.Envelope);
        }
        else if (builtShape != patch.shape) {
            // Start clean: a note begun under the old shape may not be valid under the new one
            Runner.Params = Stats.Envelope;
            Runner.Reset();
        }
        else {
            Runner.Params = Stats.Envelope;
        }
        builtShape = patch.shape;

        if (voice != null)
            voice.ApplyPatch(Stats.Voice);
        PatchChanged?.Invoke(Stats);
    }

    // The stage rules hold more modules; going back to the classic rack stashes the extras
    void FitRack() {
        Rack rack = patch.rack;
        rack.capacity = signalStages ? Mathf.Max(Rack.MaxModules, Tuning.stageSlots) : Rack.MaxModules;
        while (rack.modules.Count > rack.capacity) {
            ModuleInstance extra = rack.RemoveAt(rack.DeviceCount - 1);
            if (extra == null)
                break;
            if (!inventory.Add(extra))
                Debug.LogWarning("EnvelopeWeapon: inventory full, dropped " + extra.kind + " leaving the stage rules");
        }
    }

    void Recompute() {
        Stats = PatchStats.Compute(patch, Tuning, Layout);
        Runner.Params = Stats.Envelope;
    }

    void Update() {
        if (Modulator.Active) {
            Modulator.Tick(Time.deltaTime);
            Recompute();
        }

        events.Clear();
        Runner.Tick(Time.deltaTime, Gate, events);
        FollowMelody();
        VoiceSettings sounding = CurrentVoice;

        if (events.Count > 0 && signalStages && Stages != null) {
            foreach (var e in events)
                PlayStage(e, sounding);
        }
        else if (events.Count > 0) {
            hits.Clear();
            foreach (var e in events) {
                hits.Add(new HitSpec { source = e.type, damageAtFullLevel = e.damageAtFullLevel, level = e.level });
            }
            SignalChain.Process(hits, Layout, Tuning);

            foreach (var hit in hits) {
                if (hit.delay <= 0f)
                    Fire(hit, aim, sounding);
                else
                    pending.Add(new PendingHit { fireAt = Time.time + hit.delay, hit = hit, direction = aim, pitchHz = sounding.pitchHz });
            }
        }

        // Echoes repeat in the direction they were played, from wherever you are now
        for (int i = pending.Count - 1; i >= 0; i--) {
            if (Time.time >= pending[i].fireAt) {
                // An echo repeats the note it echoes, whatever the melody plays by then
                VoiceSettings echoed = sounding;
                echoed.pitchHz = pending[i].pitchHz;
                Fire(pending[i].hit, pending[i].direction, echoed);
                pending.RemoveAt(i);
            }
        }

        modClock = ModActive ? modClock + Time.deltaTime : 0f;
        if (voice != null)
            voice.Follow(Runner.Stage, Runner.Level, sounding, VibratoCents());
    }

    // Each new note takes the next note of the music's melody (see MelodySequencer); a held
    // note follows the melody when it moves on. Without music the patch's own pitch plays.
    void FollowMelody() {
        MusicConductor music = MusicConductor.Active;
        bool newNote = Runner.NoteCount != notesStarted;
        notesStarted = Runner.NoteCount;
        if (music == null || !music.HasMelody) {
            melodyHz = 0f;
            return;
        }

        float lookahead = Tuning.melodyLookaheadMs;
        bool held = Tuning.heldNotesFollowMelody && Gate && !Runner.Params.IsOneShot
                 && Runner.Stage != EnvelopeStage.Idle && Runner.Stage != EnvelopeStage.Release;
        if (newNote || (held && music.MelodyMoved(lookahead)))
            melodyHz = music.NextNote(lookahead).Hz;
    }

    float VibratoCents() {
        if (!ModActive || patch.modSlot != ModTarget.Vibrato)
            return 0f;
        return Mathf.Sin(modClock * Tuning.vibratoFrequency * 2f * Mathf.PI) * Tuning.vibratoCents;
    }

    void Fire(HitSpec hit, Vector2 aimDirection, VoiceSettings sounding) {
        ToneStats tone = Stats.Tone;
        float damage = hit.Damage * tone.damageMultiplier;
        if (damage <= 0.01f)
            return;

        float sourceScale = hit.source == EnvelopeEventType.Stream ? 0.7f
                          : hit.source == EnvelopeEventType.ReleaseShot ? 1.5f
                          : 1f;
        float radius = Mathf.Lerp(0.12f, 0.22f, tone.harshness) * sourceScale * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(hit.level))
                     * Stats.ProjectileRadiusScale;

        Color color = WaveformInfo.DisplayColor(patch.waveform);
        if (patch.layerHasOwnWaveform)
            color = Color.Lerp(color, WaveformInfo.DisplayColor(patch.layerWaveform), 0.35f);
        if (hit.isEcho || hit.isSplit)
            color.a = 0.6f;

        float zoneShare = Mathf.Clamp01(hit.zoneShare);
        float poolDamage = damage * zoneShare * Tuning.reverbPoolEfficiency;
        Vector2 direction = Rotate(aimDirection, hit.angle);

        bool vibrato = ModActive && patch.modSlot == ModTarget.Vibrato;
        var settings = new NoteProjectile.Settings {
            damage = damage * (1f - zoneShare),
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
            trace = TraceStyle.From(Stats, sounding),
            owner = gameObject,
            voice = sounding,
            playVoice = projectileVoices && !hit.isEcho && !hit.isSplit && hit.source != EnvelopeEventType.Stream,
            impactSound = !hit.isSplit,
            poolDamage = poolDamage,
            poolRadius = hit.zoneRadius,
            poolSeconds = hit.zoneRadius * Tuning.reverbPoolSecondsPerMetre,
            audioRunner = this,
        };

        Vector2 from = muzzle != null ? (Vector2)muzzle.position : (Vector2)transform.position;
        var note = NoteProjectile.Spawn(from + direction * muzzleOffset, direction, settings);
        Fired?.Invoke(hit, note);
    }

    // Signal Stages: the played note becomes the root signal; the rack decides the rest
    void PlayStage(EnvelopeEvent e, VoiceSettings sounding) {
        ToneStats tone = Stats.Tone;
        float damage = e.damageAtFullLevel * e.level * tone.damageMultiplier;
        if (damage <= 0.01f)
            return;
        float sourceScale = e.type == EnvelopeEventType.Stream ? 0.7f
                          : e.type == EnvelopeEventType.ReleaseShot ? 1.5f
                          : 1f;
        float radius = Mathf.Lerp(0.12f, 0.22f, tone.harshness) * sourceScale * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(e.level))
                     * Stats.ProjectileRadiusScale;
        Color color = WaveformInfo.DisplayColor(patch.waveform);
        if (patch.layerHasOwnWaveform)
            color = Color.Lerp(color, WaveformInfo.DisplayColor(patch.layerWaveform), 0.35f);

        SignalSpec seed = StageProgram.Root(damage, tone.critChance, e.level, Stats.ProjectileSpeed, Stats.Range, radius, tone.pierce);
        var look = new StageLook {
            color = color,
            trace = TraceStyle.From(Stats, sounding),
            voice = sounding,
            playVoice = projectileVoices && e.type != EnvelopeEventType.Stream,
        };
        Vector2 from = muzzle != null ? (Vector2)muzzle.position : (Vector2)transform.position;
        var spec = new HitSpec { source = e.type, damageAtFullLevel = e.damageAtFullLevel, level = e.level };
        foreach (var signal in Stages.Play(seed, from + aim * muzzleOffset, aim, look, Runner.Level)) {
            if (signal is NoteProjectile note)
                Fired?.Invoke(spec, note);
        }
    }

    static Vector2 Rotate(Vector2 v, float degrees) {
        if (degrees == 0f)
            return v;
        float r = degrees * Mathf.Deg2Rad;
        float c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }
}
