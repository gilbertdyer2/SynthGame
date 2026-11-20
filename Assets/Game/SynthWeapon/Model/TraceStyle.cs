using UnityEngine;

// How a note's oscilloscope trace looks, derived from the same patch data as its sound and
// damage: the oscillators draw the wave, pitch sets the cycles per metre, detune makes the
// sum beat, and the rack's effects shape the trace in rack order (Distortion clips it,
// Filter rounds it, Compressor flattens its height, Reverb lengthens the afterglow).
public struct TraceStyle
{
    public Waveform osc1;
    public Waveform osc2;
    public float pulseWidth;      // 0..1 duty cycle (square only)
    public float cyclesPerMetre;
    public float beat;            // osc2 phase drift in cycles per metre (exaggerated detune)
    public float sharpness;       // 0 = band-limited / round, 1 = hard corners
    public float drive;           // 1 = clean; higher clips the peaks flat
    public float jitter;          // harshness: a restless, noisy trace
    public float compression;     // 0..1: how much hit level stops mattering for height
    public float persistence;     // seconds a point of the trace keeps glowing

    public const float BasePersistence = 0.16f;

    public static TraceStyle From(PatchStats stats) {
        return From(stats, stats.Voice);
    }

    // voice: the patch's voice as it sounds now (e.g. at the melody's pitch)
    public static TraceStyle From(PatchStats stats, VoiceSettings voice) {
        var style = new TraceStyle {
            osc1 = voice.osc1,
            osc2 = voice.osc2,
            pulseWidth = Mathf.Clamp(voice.pulseWidth / 100f, 0.05f, 0.95f),
            cyclesPerMetre = CyclesFor(voice.pitchHz),
            beat = Mathf.Clamp01(voice.detuneCents / SynthKnobs.MaxDetuneCents) * 0.9f,
            sharpness = 0.85f,
            drive = 1f,
            jitter = Mathf.Clamp01(stats.Tone.harshness),
            compression = 0f,
            persistence = BasePersistence,
        };

        if (stats.Layout == null)
            return style;

        foreach (var device in stats.Layout.PostSynth()) {
            switch (device.Kind) {
                case ModuleKind.Distortion: {
                    float mix = device.Live(KnobIds.Mix, 0.8f);
                    style.drive *= Mathf.Lerp(1f, device.Live(KnobIds.Drive, 2.5f), mix);
                    style.sharpness = Mathf.Lerp(style.sharpness, 1f, 0.5f * mix);
                    break;
                }
                case ModuleKind.Filter: {
                    // Closing the filter strips harmonics: corners round off, and a filter after
                    // a distortion softens the clipped shoulders it made
                    float cutoff = device.Live(KnobIds.Cutoff, 0.5f);
                    style.sharpness *= Mathf.Lerp(0.1f, 1f, cutoff);
                    style.drive = Mathf.Lerp(1f, style.drive, Mathf.Lerp(0.3f, 1f, cutoff));
                    break;
                }
                case ModuleKind.Compressor: {
                    float ratio = device.Live(KnobIds.Ratio, 4f);
                    style.compression = Mathf.Max(style.compression, Mathf.Clamp01((ratio - 1f) / 6f));
                    break;
                }
                case ModuleKind.Reverb: {
                    float mix = device.Live(KnobIds.Mix, 0.3f);
                    float size = device.Live(KnobIds.Size, 1.8f);
                    style.persistence += mix * size * 0.12f;
                    break;
                }
            }
        }
        return style;
    }

    // 80 Hz draws about one cycle per metre, 800 Hz about four
    public static float CyclesFor(float pitchHz) {
        float octaves = Mathf.Log(Mathf.Max(20f, pitchHz) / 80f, 2f);
        return Mathf.Max(0.5f, 1f + octaves * 0.9f);
    }

    // Trace height as a share of full, given the hit's level (compressed traces barely change)
    public float HeightFor(float level) {
        float raw = Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(level));
        return Mathf.Lerp(raw, 0.85f, compression);
    }
}
