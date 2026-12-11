using UnityEngine;

// Every balance number for the synth weapon lives here so it can be tuned in one asset
[CreateAssetMenu(fileName = "SynthTuning", menuName = "SynthGame/Synth Tuning")]
public class SynthTuning : ScriptableObject
{
    [Header("Balance scales (1 = as designed; the F3 balance menu turns these)")]
    [Tooltip("Multiplies every note's damage, and so everything the rack makes from it")]
    public float damageScale = 1f;
    [Tooltip("Stretches every shape's attack, decay and release and thins the Pad stream: higher is a slower attack speed. Damage per note stays")]
    public float noteLengthScale = 1f;
    [Tooltip("Multiplies the damage of Delay echoes")]
    public float delayDamageScale = 1f;
    [Tooltip("Multiplies the damage of Arpeggiator notes (Signal Stages)")]
    public float arpDamageScale = 1f;
    [Tooltip("Multiplies the share a Decay module deals over time (Signal Stages)")]
    public float decayDamageScale = 1f;

    [Header("Harshness (0 = pure, 1 = harsh)")]
    public float brightnessWeight = 0.55f;
    public float roughnessWeight = 0.45f;

    [Header("Harsh end: hits harder, reaches less")]
    [Tooltip("Damage bonus at harshness 1")]
    public float harshDamageBonus = 0.3f;
    [Tooltip("Range lost at harshness 1")]
    public float harshRangePenalty = 0.4f;

    [Header("Pure end: crits and pierces")]
    [Tooltip("Crit chance at harshness 0, fading to 0 at harshness 1")]
    public float pureCritChance = 0.15f;
    public float critMultiplier = 2f;
    [Tooltip("Hits pierce one extra target at or below this harshness. Negative: no waveform pierces (off until pierce is rebalanced; it was 0.35)")]
    public float pierceBelowHarshness = -1f;

    [Header("Projectiles")]
    public float baseRange = 9f;
    public float projectileSpeed = 16f;
    [Tooltip("Speed bonus for the thinnest pulse width on a square oscillator")]
    public float thinPulseSpeedBonus = 0.5f;
    [Tooltip("Note radius lost at the thinnest pulse width on a square oscillator")]
    public float thinPulseRadiusCut = 0.4f;

    [Header("Knobs: notches and windows")]
    [Tooltip("Notches across a knob's span (knobs with their own notch list keep it)")]
    public int knobNotches = 9;
    [Tooltip("Notches a fresh knob exposes")]
    public int windowNotches = 5;
    [Tooltip("Widest a window can be widened to at a workbench")]
    public int maxWindowNotches = 7;
    [Tooltip("Notches a modulator can reach past its target's window, per rarity (Common, Rare, Epic, Legendary)")]
    public int[] modReachByRarity = { 0, 0, 1, 1 };
    [Tooltip("Notches a drifting synth's drift reaches past its knob's window")]
    public int driftReach = 1;
    [Tooltip("Chance a found synth drifts")]
    [Range(0, 1)] public float synthDriftChance = 0.3f;
    [Tooltip("Spare parts it costs to widen a knob's window by one notch")]
    public int widenCost = 1;

    [Header("Effects")]
    [Tooltip("Harshness a full-mix, full-drive Distortion adds")]
    public float distortionHarshness = 0.3f;
    [Tooltip("Share of harshness a fully closed Filter removes")]
    [Range(0, 1)] public float filterTaming = 0.8f;
    [Tooltip("Crit chance added at full Filter resonance")]
    public float filterResonanceCrit = 0.1f;
    [Tooltip("Harshness a full-mix Chorus adds")]
    public float chorusHarshness = 0.1f;
    [Tooltip("Strength each extra Chorus voice adds at full mix, as a share of the dry note")]
    public float chorusVoiceShare = 0.5f;
    public int delayMaxRepeats = 5;
    [Tooltip("Echoes quieter than this are dropped")]
    public float delayMinLevel = 0.12f;
    [Tooltip("A Reverb pool deals this much of the damage moved into it (if enemies stay in it)")]
    public float reverbPoolEfficiency = 1.25f;
    [Tooltip("Seconds a Reverb pool lasts per metre of size")]
    public float reverbPoolSecondsPerMetre = 0.8f;
    // A Reverb pool deals its damage in ticks this far apart
    public const float PoolTickSeconds = 0.25f;

    [Header("Signal Stages rules")]
    [Tooltip("Rack slots after the synth under the stage rules")]
    public int stageSlots = 5;
    [Tooltip("Live signals (notes, pools, echoes); past this the oldest is cut, like synth voice stealing")]
    public int stageVoices = 24;
    [Tooltip("Deepest stage a Spawn can make (0 = the played note)")]
    public int stageMaxDepth = 3;
    [Tooltip("Rack gain before modules; modules add their gainDb and above 0 dB the rack clips")]
    public float stageGainStart = -6f;
    [Tooltip("A clipping rack hits this much harder...")]
    public float clipDamage = 1.25f;
    [Tooltip("...and its signals live / fly this share as long")]
    public float clipLife = 0.7f;
    [Tooltip("Seconds between a stage pool's hits (each one counts as a hit for its Spawns)")]
    public float stagePoolTick = 0.4f;
    [Tooltip("Distortion: flat damage per point of drive at full mix")]
    public float distortionFlatDamage = 1.5f;
    [Tooltip("Filter closed all the way: extra pierce, growth and slow-down")]
    public int filterMaxPierce = 3;
    public float filterGrow = 0.5f;
    public float filterSlow = 0.4f;
    [Tooltip("Pitch at +12 semitones: size lost, speed and range gained (mirrored going down)")]
    public float pitchSizeCut = 0.4f;
    public float pitchSpeedGain = 0.4f;
    public float pitchRangeGain = 0.5f;
    [Tooltip("Spatial at full pan: degrees per second a note turns")]
    public float spatialMaxTurn = 240f;
    [Tooltip("Spatial on a still signal: metres per second it drifts")]
    public float stillDrift = 1.2f;
    [Tooltip("Phaser on a pool: metres per second it creeps toward an enemy")]
    public float phaserCreep = 1.4f;
    [Tooltip("Phaser: furthest a note jumps in one snap (m)")]
    public float phaserSnap = 0.8f;
    public float echoRadius = 0.6f;
    public float arpNoteSpeed = 14f;
    [Tooltip("Beat for Clock / Arpeggiator when no melody is playing")]
    public float beatFallbackBpm = 120f;

    [Header("Sub-oscillator (boss reward)")]
    [Tooltip("Strength of the sub shot relative to the note it sits under")]
    public float subLevel = 0.35f;
    public float subRadiusScale = 1.6f;
    public float subSpeedScale = 0.7f;
    public float subRangeScale = 0.55f;

    [Header("Melody (notes follow the music)")]
    [Tooltip("A shot this many ms before a melody note already plays it (covers audio latency and early presses)")]
    public float melodyLookaheadMs = 50f;
    [Tooltip("A held note re-pitches when the melody moves on; off keeps the pitch it was pressed with")]
    public bool heldNotesFollowMelody = true;
    [Tooltip("Holding Special (RMB) while you play runs the chord arpeggio backwards (last note first)")]
    public bool specialReversesArpeggio = true;

    [Header("Aim sweep (contour)")]
    [Tooltip("Turning the aim less than this many degrees between notes keeps the pitch")]
    public float aimSweepDeadzone = 12f;
    [Tooltip("Degrees of aim turn per step up or down the melody's tones (clockwise on screen = up)")]
    public float aimSweepStepDegrees = 35f;
    [Tooltip("Most steps one note can move, however far the aim swung")]
    public int aimSweepMaxSteps = 3;
    [Tooltip("The melody's notes from this many beats back join the ladder of tones the sweep walks")]
    public float aimSweepPoolBeats = 4f;

    [Header("Quantize")]
    [Tooltip("A press this many ms after a grid line (at most a quarter of a step) still counts as on it and plays at once")]
    public float quantizeLateMs = 40f;

    [Header("Envelope shapes")]
    public EnvelopeShapeDef[] shapes = EnvelopeShapeDef.Defaults();

    [Header("Rack modules")]
    public ModuleDef[] modules = ModuleDef.Defaults();

    static SynthTuning fallback;

    // Used when a weapon has no tuning asset assigned (e.g. in tests)
    public static SynthTuning Fallback {
        get {
            if (fallback == null) {
                fallback = CreateInstance<SynthTuning>();
                fallback.hideFlags = HideFlags.DontSave;
            }
            return fallback;
        }
    }

    public EnvelopeShapeDef GetShape(EnvelopeShapeKind kind) {
        foreach (var shape in shapes) {
            if (shape.kind == kind)
                return shape;
        }
        Debug.LogError($"SynthTuning '{name}' has no envelope shape for {kind}");
        return EnvelopeShapeDef.Defaults()[0];
    }

    static ModuleDef[] codeModules;

    public ModuleDef GetModule(ModuleKind kind) {
        ModuleDef code = CodeModule(kind);
        if (modules != null) {
            foreach (var module in modules) {
                if (module.kind == kind && module.Matches(code))
                    return module;
            }
        }
        // Assets saved before a module existed (or before trade-off knobs) fall back to the code defaults
        return code;
    }

    static ModuleDef CodeModule(ModuleKind kind) {
        codeModules = codeModules ?? ModuleDef.Defaults();
        foreach (var module in codeModules) {
            if (module.kind == kind)
                return module;
        }
        return null;
    }

    public int ModReach(Rarity rarity) {
        int i = (int)rarity;
        return modReachByRarity != null && i < modReachByRarity.Length ? modReachByRarity[i] : 0;
    }
}
