using UnityEngine;

// Every balance number for the synth weapon lives here so it can be tuned in one asset
[CreateAssetMenu(fileName = "SynthTuning", menuName = "SynthGame/Synth Tuning")]
public class SynthTuning : ScriptableObject
{
    [Header("Harshness (0 = pure, 1 = harsh)")]
    public float brightnessWeight = 0.55f;
    public float roughnessWeight = 0.45f;
    [Tooltip("Harshness added by each Distortion module")]
    public float distortionHarshness = 0.3f;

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

    [Header("Notch upgrades (per notch)")]
    public float attackTimePerNotch = 0.75f;
    public float decayTimePerNotch = 0.8f;
    public float sustainPerNotch = 0.1f;
    public float releaseTimePerNotch = 1.4f;

    [Header("Delay module")]
    public float delayTime = 0.18f;
    [Range(0, 1)] public float delayFeedback = 0.4f;
    public int delayRepeats = 2;

    [Header("Distortion module")]
    [Tooltip("Soft-clip drive: higher lifts quiet hits closer to full strength")]
    public float distortionDrive = 2.5f;

    [Header("Vibrato mod (Special)")]
    public float vibratoAmplitude = 0.5f;
    public float vibratoFrequency = 4f;
    public float vibratoCents = 40f;

    [Header("Envelope shapes")]
    public EnvelopeShapeDef[] shapes = EnvelopeShapeDef.Defaults();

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
}
