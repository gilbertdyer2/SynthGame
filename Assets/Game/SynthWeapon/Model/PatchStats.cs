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
    // Range multiplier from effects (on top of the harshness penalty)
    public float effectRange;
}

// What the Wwise voices need to sound like the patch right now (after LFOs)
public struct VoiceSettings
{
    public Waveform osc1;
    public Waveform osc2;
    public float detuneCents;
    public float pulseWidth;
    public float pitchHz;
}

// Everything the weapon needs to know about a patch at one moment. Computed from the rack's
// live knob values, so with LFOs in the rack it is recomputed every frame.
public class PatchStats
{
    public SynthPatch Patch { get; private set; }
    public RackLayout Layout { get; private set; }
    public EnvelopeShapeDef Shape { get; private set; }
    public EnvelopeParams Envelope { get; private set; }
    public ToneStats Tone { get; private set; }
    public VoiceSettings Voice { get; private set; }
    public float Range { get; private set; }
    public float ProjectileSpeed { get; private set; }
    public float ProjectileRadiusScale { get; private set; }

    // Builds a fresh layout (resetting LFOs); use the overload with a layout to keep one
    public static PatchStats Compute(SynthPatch patch, SynthTuning tuning) {
        return Compute(patch, tuning, RackLayout.Build(patch, tuning));
    }

    public static PatchStats Compute(SynthPatch patch, SynthTuning tuning, RackLayout layout) {
        var shape = tuning.GetShape(patch.shape);
        DeviceSlot synth = layout.Synth;
        var voice = new VoiceSettings {
            osc1 = patch.waveform,
            osc2 = patch.LayerWaveform,
            detuneCents = synth.Live(KnobIds.Detune, 0f),
            pulseWidth = synth.Live(KnobIds.PulseWidth, 50f),
            pitchHz = SynthKnobs.DefaultPitchHz * SynthKnobs.OctaveFactor(synth.Live(KnobIds.Octave, 0f)),
        };
        var tone = ResolveTone(voice, layout, tuning);

        // Pulse width only matters (and is only audible) on square oscillators: a thinner
        // pulse fires smaller, faster notes
        float squareShare = (voice.osc1 == Waveform.Square ? 0.5f : 0f) + (voice.osc2 == Waveform.Square ? 0.5f : 0f);
        float thinness = Mathf.Clamp01(Mathf.Abs(voice.pulseWidth - 50f) / 45f) * squareShare;

        return new PatchStats {
            Patch = patch,
            Layout = layout,
            Shape = shape,
            Envelope = ResolveEnvelope(shape, synth, tuning),
            Tone = tone,
            Voice = voice,
            Range = tuning.baseRange * tone.rangeMultiplier * tone.effectRange * shape.rangeScale,
            ProjectileSpeed = tuning.projectileSpeed * shape.projectileSpeedScale * (1f + tuning.thinPulseSpeedBonus * thinness),
            ProjectileRadiusScale = shape.projectileSizeScale * (1f - tuning.thinPulseRadiusCut * thinness),
        };
    }

    public static ToneStats ResolveTone(VoiceSettings voice, RackLayout layout, SynthTuning tuning) {
        float brightness = (ToneModel.Brightness(voice.osc1) + ToneModel.Brightness(voice.osc2)) * 0.5f;
        float roughness = ToneModel.Roughness(voice.osc1, voice.osc2, voice.detuneCents);

        var state = new ToneState {
            harshness = Mathf.Clamp01(brightness * tuning.brightnessWeight + roughness * tuning.roughnessWeight),
            rangeScale = 1f,
        };
        state = SignalChain.ProcessTone(state, layout, tuning);
        float harshness = Mathf.Clamp01(state.harshness);

        return new ToneStats {
            brightness = brightness,
            roughness = roughness,
            harshness = harshness,
            damageMultiplier = 1f + tuning.harshDamageBonus * harshness,
            rangeMultiplier = 1f - tuning.harshRangePenalty * harshness,
            critChance = tuning.pureCritChance * (1f - harshness) + state.critBonus,
            pierce = harshness <= tuning.pierceBelowHarshness ? 1 : 0,
            effectRange = state.rangeScale,
        };
    }

    // A scale saved before the field existed reads as 0: treat that as 1
    static float Scale(float value) => value > 0f ? value : 1f;

    public static EnvelopeParams ResolveEnvelope(EnvelopeShapeDef shape, DeviceSlot synth, SynthTuning tuning) {
        float attack = synth.Live(KnobIds.Attack, shape.attack);
        float decay = synth.Live(KnobIds.Decay, shape.decay);
        float sustain = Mathf.Clamp01(synth.Live(KnobIds.Sustain, shape.sustain));
        float release = synth.Live(KnobIds.Release, shape.release);

        // Longer notes hit harder per note (shapes keep similar DPS across their knob range)
        float lengthScale = 1f;
        if (shape.damageFollowsLength > 0f && shape.DefaultLength > 0f)
            lengthScale = Mathf.Pow((attack + decay) / shape.DefaultLength, shape.damageFollowsLength);

        // Balance scales: damage per note, and how long a note takes (the stream thins to match,
        // so a slower weapon deals the same per note and less per second)
        float damage = tuning != null ? Scale(tuning.damageScale) : 1f;
        float length = Scale(shape.timeScale) * (tuning != null ? Scale(tuning.noteLengthScale) : 1f);

        return new EnvelopeParams {
            attack = attack * length,
            decay = decay * length,
            sustain = sustain,
            release = release * length,
            burstDamage = shape.burstDamage * lengthScale * damage,
            streamDamagePerSecond = shape.streamDamagePerSecond * damage / length,
            streamRate = shape.streamRate / length,
            releaseShotDamage = shape.releaseShotDamage * lengthScale * damage,
            releaseShotMinCharge = shape.releaseShotMinCharge,
            releaseShotExponent = shape.releaseShotExponent,
            retriggerWhileHeld = shape.retriggerWhileHeld,
            releaseIsReload = shape.releaseIsReload,
        };
    }
}
