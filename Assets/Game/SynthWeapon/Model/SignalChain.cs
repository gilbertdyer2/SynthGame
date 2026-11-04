using System;
using System.Collections.Generic;

public struct HitSpec
{
    public EnvelopeEventType source;
    public float damageAtFullLevel;
    // Envelope level the hit was played at; modules can reshape it
    public float level;
    // Seconds to wait before firing (echoes)
    public float delay;
    public bool isEcho;

    public float Damage => damageAtFullLevel * level;
}

// Runs hits through the patch's effect chain in slot order. Because Distortion lifts
// quiet hits toward full level, Delay -> Distortion gives near-full-strength echoes
// while Distortion -> Delay gives decaying ones: the same as in a real signal chain.
public static class SignalChain
{
    public static void Process(List<HitSpec> hits, SignalModule[] chain, SynthTuning tuning) {
        if (chain == null)
            return;

        foreach (var module in chain) {
            switch (module) {
                case SignalModule.Delay:
                    ApplyDelay(hits, tuning);
                    break;
                case SignalModule.Distortion:
                    ApplyDistortion(hits, tuning);
                    break;
            }
        }
    }

    public static float SoftClip(float level, float drive) {
        if (drive <= 0f)
            return level;
        return (float)(Math.Tanh(drive * level) / Math.Tanh(drive));
    }

    static void ApplyDelay(List<HitSpec> hits, SynthTuning tuning) {
        int dryCount = hits.Count;
        for (int i = 0; i < dryCount; i++) {
            HitSpec dry = hits[i];
            float level = dry.level;
            for (int repeat = 1; repeat <= tuning.delayRepeats; repeat++) {
                level *= tuning.delayFeedback;
                HitSpec echo = dry;
                echo.level = level;
                echo.delay = dry.delay + tuning.delayTime * repeat;
                echo.isEcho = true;
                hits.Add(echo);
            }
        }
    }

    static void ApplyDistortion(List<HitSpec> hits, SynthTuning tuning) {
        for (int i = 0; i < hits.Count; i++) {
            HitSpec hit = hits[i];
            hit.level = SoftClip(hit.level, tuning.distortionDrive);
            hits[i] = hit;
        }
    }
}
