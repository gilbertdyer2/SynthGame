using UnityEngine;

public struct ToneStats
{
    public float brightness;
    public float roughness;
    public float harshness;
    public float damageMultiplier;
    public float rangeMultiplier;
    public float critChance;
    public int pierce;
}

// Everything the weapon needs to know about a patch, derived once whenever the patch changes
public class PatchStats
{
    public SynthPatch Patch { get; private set; }
    public EnvelopeShapeDef Shape { get; private set; }
    public EnvelopeParams Envelope { get; private set; }
    public ToneStats Tone { get; private set; }
    public float Range { get; private set; }
    public float ProjectileSpeed { get; private set; }

    public static PatchStats Compute(SynthPatch patch, SynthTuning tuning) {
        var shape = tuning.GetShape(patch.shape);
        var tone = ResolveTone(patch, tuning);
        return new PatchStats {
            Patch = patch,
            Shape = shape,
            Envelope = ResolveEnvelope(shape, patch, tuning),
            Tone = tone,
            Range = tuning.baseRange * tone.rangeMultiplier,
            ProjectileSpeed = tuning.projectileSpeed,
        };
    }

    public static ToneStats ResolveTone(SynthPatch patch, SynthTuning tuning) {
        Waveform layer = patch.LayerWaveform;
        float brightness = (ToneModel.Brightness(patch.waveform) + ToneModel.Brightness(layer)) * 0.5f;
        float roughness = ToneModel.Roughness(patch.waveform, layer, DetuneInfo.ToCents(patch.detune));

        float harshness = brightness * tuning.brightnessWeight + roughness * tuning.roughnessWeight;
        harshness += CountModules(patch, SignalModule.Distortion) * tuning.distortionHarshness;
        harshness = Mathf.Clamp01(harshness);

        return new ToneStats {
            brightness = brightness,
            roughness = roughness,
            harshness = harshness,
            damageMultiplier = 1f + tuning.harshDamageBonus * harshness,
            rangeMultiplier = 1f - tuning.harshRangePenalty * harshness,
            critChance = tuning.pureCritChance * (1f - harshness),
            pierce = harshness <= tuning.pierceBelowHarshness ? 1 : 0,
        };
    }

    public static EnvelopeParams ResolveEnvelope(EnvelopeShapeDef shape, SynthPatch patch, SynthTuning tuning) {
        int Notch(StageMask stage) => (shape.upgradeable & stage) != 0 ? patch.GetNotch(stage) : 0;

        return new EnvelopeParams {
            attack = shape.attack * Mathf.Pow(tuning.attackTimePerNotch, Notch(StageMask.Attack)),
            decay = shape.decay * Mathf.Pow(tuning.decayTimePerNotch, Notch(StageMask.Decay)),
            sustain = Mathf.Clamp01(shape.sustain + tuning.sustainPerNotch * Notch(StageMask.Sustain)),
            release = shape.release * Mathf.Pow(tuning.releaseTimePerNotch, Notch(StageMask.Release)),
            burstDamage = shape.burstDamage,
            streamDamagePerSecond = shape.streamDamagePerSecond,
            streamRate = shape.streamRate,
            releaseShotDamage = shape.releaseShotDamage,
            releaseShotMinCharge = shape.releaseShotMinCharge,
            releaseShotExponent = shape.releaseShotExponent,
            retriggerWhileHeld = shape.retriggerWhileHeld,
        };
    }

    static int CountModules(SynthPatch patch, SignalModule module) {
        int count = 0;
        if (patch.chain == null)
            return 0;
        foreach (var slot in patch.chain) {
            if (slot == module)
                count++;
        }
        return count;
    }
}
