using UnityEngine;

// Every balance number for the synth weapon lives here so it can be tuned in one asset
[CreateAssetMenu(fileName = "SynthTuning", menuName = "SynthGame/Synth Tuning")]
public class SynthTuning : ScriptableObject
{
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
    [Tooltip("Hits pierce one extra target at or below this harshness")]
    public float pierceBelowHarshness = 0.35f;

    [Header("Projectiles")]
    public float baseRange = 9f;
    public float projectileSpeed = 16f;
    [Tooltip("Speed bonus for the thinnest pulse width on a square oscillator")]
    public float thinPulseSpeedBonus = 0.5f;
    [Tooltip("Note radius lost at the thinnest pulse width on a square oscillator")]
    public float thinPulseRadiusCut = 0.4f;

    [Header("Knob windows and levels")]
    [Tooltip("Window width (fraction of span) a level-0 synth knob exposes")]
    [Range(0, 1)] public float synthKnobStartWidth = 0.35f;
    [Tooltip("Window width every level adds, for synth and module knobs")]
    [Range(0, 1)] public float knobWidthPerLevel = 0.12f;
    public int synthMaxLevel = 4;
    [Tooltip("Window width multiplier per rarity (Common, Rare, Epic, Legendary)")]
    public float[] rarityWidth = { 1f, 1.3f, 1.6f, 2f };
    [Tooltip("Max upgrade level per rarity")]
    public int[] rarityMaxLevel = { 2, 3, 4, 5 };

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

    [Header("Vibrato mod (Special)")]
    public float vibratoAmplitude = 0.5f;
    public float vibratoFrequency = 4f;
    public float vibratoCents = 40f;

    [Header("Melody (notes follow the music)")]
    [Tooltip("A shot this many ms before a melody note already plays it (covers audio latency and early presses)")]
    public float melodyLookaheadMs = 50f;
    [Tooltip("A held note re-pitches when the melody moves on; off keeps the pitch it was pressed with")]
    public bool heldNotesFollowMelody = true;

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

    public ModuleDef GetModule(ModuleKind kind) {
        if (modules != null) {
            foreach (var module in modules) {
                if (module.kind == kind)
                    return module;
            }
        }
        // Assets saved before a module existed fall back to the code defaults
        foreach (var module in ModuleDef.Defaults()) {
            if (module.kind == kind)
                return module;
        }
        return null;
    }

    public int MaxLevel(Rarity rarity) {
        int i = (int)rarity;
        return rarityMaxLevel != null && i < rarityMaxLevel.Length ? rarityMaxLevel[i] : 2;
    }

    public float RarityWidth(Rarity rarity) {
        int i = (int)rarity;
        return rarityWidth != null && i < rarityWidth.Length ? rarityWidth[i] : 1f;
    }

    // Window width (fraction of span) a knob exposes at a rarity and level
    public float KnobWidth(KnobDef def, Rarity rarity, int level) {
        if (def.fullRange)
            return 1f;
        return Mathf.Clamp01(def.startWidth * RarityWidth(rarity) + knobWidthPerLevel * level);
    }
}
