using System;
using System.Collections.Generic;
using UnityEngine;

// The gameplay side of each effect module, one function per effect. Each effect reads the
// hidden parameters its trade-off knob drives at the knob's live notch (so modulators move them)
// and transforms the hits produced so far. Effects that are linear in real audio (Delay,
// Chorus, Reverb) commute with each other; order matters around the non-linear ones
// (Distortion, Compressor) and the tone path (Distortion vs Filter), like a real signal chain.
public static class RackEffects
{
    public static void ProcessHits(List<HitSpec> hits, DeviceSlot slot, SynthTuning tuning) {
        switch (slot.Kind) {
            case ModuleKind.Delay:      Delay(hits, slot, tuning); break;
            case ModuleKind.Distortion: Distortion(hits, slot); break;
            case ModuleKind.Chorus:     Chorus(hits, slot, tuning); break;
            case ModuleKind.Compressor: Compressor(hits, slot); break;
            case ModuleKind.Reverb:     Reverb(hits, slot); break;
        }
    }

    public static void ProcessTone(ref ToneState tone, DeviceSlot slot, SynthTuning tuning) {
        switch (slot.Kind) {
            case ModuleKind.Distortion: {
                float drive = slot.Param(KnobIds.Drive, 2.5f);
                float mix = slot.Param(KnobIds.Mix, 1f);
                ParamDef driveDef = slot.def.Param(KnobIds.Drive);
                float driveFraction = driveDef != null ? driveDef.Fraction(drive) : 0.5f;
                tone.harshness += tuning.distortionHarshness * mix * (0.5f + 0.5f * driveFraction);
                tone.rangeScale *= slot.Param(KnobIds.Reach, 1f);
                break;
            }
            case ModuleKind.Filter: {
                float cutoff = slot.Param(KnobIds.Cutoff, 1f);
                tone.harshness *= 1f - tuning.filterTaming * (1f - cutoff);
                tone.critBonus += tuning.filterResonanceCrit * slot.Param(KnobIds.Resonance, 0f);
                tone.rangeScale *= slot.Param(KnobIds.Reach, 1f);
                break;
            }
            case ModuleKind.Chorus:
                tone.harshness += tuning.chorusHarshness * slot.Param(KnobIds.Mix, 0f);
                break;
        }
        tone.harshness = Mathf.Clamp01(tone.harshness);
    }

    public static float SoftClip(float level, float drive) {
        if (drive <= 0f)
            return level;
        return (float)(Math.Tanh(drive * level) / Math.Tanh(drive));
    }

    // Echo r has level × mix × feedback^(r-1), up to `repeats` echoes, until too quiet to matter
    static void Delay(List<HitSpec> hits, DeviceSlot slot, SynthTuning tuning) {
        float time = slot.Param(KnobIds.Time, 0.18f);
        float feedback = slot.Param(KnobIds.Feedback, 0.4f);
        float mix = slot.Param(KnobIds.Mix, 0.6f);
        int repeats = Mathf.Clamp(Mathf.RoundToInt(slot.Param(KnobIds.Repeats, 3f)), 1, tuning.delayMaxRepeats);
        int dryCount = hits.Count;
        for (int i = 0; i < dryCount; i++) {
            HitSpec dry = hits[i];
            float level = dry.level * mix;
            for (int repeat = 1; repeat <= repeats && level >= tuning.delayMinLevel; repeat++) {
                HitSpec echo = dry;
                echo.level = level * tuning.delayDamageScale;
                echo.delay = dry.delay + time * repeat;
                echo.isEcho = true;
                hits.Add(echo);
                level *= feedback;
            }
        }
    }

    static void Distortion(List<HitSpec> hits, DeviceSlot slot) {
        float drive = slot.Param(KnobIds.Drive, 2.5f);
        float mix = slot.Param(KnobIds.Mix, 1f);
        for (int i = 0; i < hits.Count; i++) {
            HitSpec hit = hits[i];
            float before = hit.level;
            hit.level = Mathf.Lerp(before, SoftClip(before, drive), mix);
            if (hit.level > 1e-5f)
                hit.liftShare = Mathf.Clamp01((hit.liftShare * before + Mathf.Max(0f, hit.level - before)) / hit.level);
            hits[i] = hit;
        }
    }

    // Each hit becomes `voices` quieter notes fanned across the spread. Total strength grows
    // a little with mix, but each voice is weaker, which is what Distortion/Compressor after it lift.
    static void Chorus(List<HitSpec> hits, DeviceSlot slot, SynthTuning tuning) {
        int voices = Mathf.Max(1, Mathf.RoundToInt(slot.Param(KnobIds.Voices, 2f)));
        float spread = slot.Param(KnobIds.Spread, 12f);
        float mix = slot.Param(KnobIds.Mix, 0.5f);
        if (voices <= 1)
            return;
        float perVoice = (1f + mix * (voices - 1) * tuning.chorusVoiceShare) / voices;
        int count = hits.Count;
        for (int i = 0; i < count; i++) {
            HitSpec source = hits[i];
            for (int v = 0; v < voices; v++) {
                HitSpec voice = source;
                voice.level = source.level * perVoice;
                voice.angle = source.angle + (v - (voices - 1) * 0.5f) * spread;
                voice.isSplit = source.isSplit || v > 0;
                if (v == 0)
                    hits[i] = voice;
                else
                    hits.Add(voice);
            }
        }
    }

    // Pulls every hit `amount` of the way toward one level: quiet hits come up, full ones come
    // down a little. Light squash barely touches big shots; heavy squash makes every hit the same.
    static void Compressor(List<HitSpec> hits, DeviceSlot slot) {
        float amount = Mathf.Clamp01(slot.Param(KnobIds.Amount, 0.5f));
        float flat = Mathf.Clamp01(slot.Param(KnobIds.Level, 0.8f));
        for (int i = 0; i < hits.Count; i++) {
            HitSpec hit = hits[i];
            float before = hit.level;
            hit.level = Mathf.Lerp(before, flat, amount);
            if (hit.level > 1e-5f)
                hit.liftShare = Mathf.Clamp01(hit.liftShare * before / hit.level);
            hits[i] = hit;
        }
    }

    static void Reverb(List<HitSpec> hits, DeviceSlot slot) {
        float size = slot.Param(KnobIds.Size, 1.8f);
        float mix = slot.Param(KnobIds.Mix, 0.3f);
        for (int i = 0; i < hits.Count; i++) {
            HitSpec hit = hits[i];
            hit.zoneShare = 1f - (1f - hit.zoneShare) * (1f - mix);
            hit.zoneRadius = Mathf.Max(hit.zoneRadius, size);
            hits[i] = hit;
        }
    }
}
