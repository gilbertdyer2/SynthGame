using System;
using UnityEngine;

// Harshness is computed analytically from notched patch params (no DSP at runtime):
//  - Brightness: RMS share of the waveform above the fundamental, relative to a saw
//  - Roughness: Plomp-Levelt sensory dissonance between the two oscillators,
//    using Sethares' parameterization summed over every pair of partials
// Gameplay uses a fixed reference pitch so the (cosmetic) pitch knob never changes stats.
public static class ToneModel
{
    public const float ReferenceHz = 440f;
    public const int PartialCount = 24;

    // Sethares (1993) constants
    const float DStar = 0.24f;
    const float S1 = 0.0207f;
    const float S2 = 18.96f;
    const float B1 = 3.51f;
    const float B2 = 5.75f;

    static float sawEnergyAboveFundamental = -1f;
    static float maxRoughness = -1f;

    public static float Brightness(Waveform w) {
        return Mathf.Sqrt(EnergyAboveFundamental(w) / SawEnergyAboveFundamental());
    }

    // 0 = no beating between oscillators, 1 = roughest saw/saw detune we allow
    public static float Roughness(Waveform a, Waveform b, float cents) {
        float detuned = CrossDissonance(a, b, cents) - CrossDissonance(a, b, 0f);
        return Mathf.Clamp01(detuned / MaxRoughness());
    }

    // Raw harshness before module contributions, 0..1
    public static float Harshness(Waveform primary, Waveform layer, DetuneNotch detune,
                                  float brightnessWeight, float roughnessWeight) {
        float brightness = (Brightness(primary) + Brightness(layer)) * 0.5f;
        float roughness = Roughness(primary, layer, DetuneInfo.ToCents(detune));
        return Mathf.Clamp01(brightness * brightnessWeight + roughness * roughnessWeight);
    }

    static float EnergyAboveFundamental(Waveform w) {
        float total = 0f;
        for (int n = 1; n <= PartialCount; n++) {
            float amp = WaveformInfo.HarmonicAmplitude(w, n);
            total += amp * amp;
        }
        float fundamental = WaveformInfo.HarmonicAmplitude(w, 1);
        return (total - fundamental * fundamental) / total;
    }

    static float SawEnergyAboveFundamental() {
        if (sawEnergyAboveFundamental < 0f)
            sawEnergyAboveFundamental = EnergyAboveFundamental(Waveform.Saw);
        return sawEnergyAboveFundamental;
    }

    static float MaxRoughness() {
        if (maxRoughness < 0f) {
            float maxCents = DetuneInfo.Cents[DetuneInfo.Cents.Length - 1];
            maxRoughness = CrossDissonance(Waveform.Saw, Waveform.Saw, maxCents)
                         - CrossDissonance(Waveform.Saw, Waveform.Saw, 0f);
        }
        return maxRoughness;
    }

    // Dissonance between oscillator A at the reference pitch and oscillator B detuned by cents.
    // Only cross pairs are summed; callers subtract the 0-cent value so harmonics that
    // merely line up with each other don't count as "detune".
    static float CrossDissonance(Waveform a, Waveform b, float cents) {
        float ratio = Mathf.Pow(2f, cents / 1200f);
        float total = 0f;
        for (int i = 1; i <= PartialCount; i++) {
            float ampA = WaveformInfo.HarmonicAmplitude(a, i);
            if (ampA <= 0f) continue;
            for (int j = 1; j <= PartialCount; j++) {
                float ampB = WaveformInfo.HarmonicAmplitude(b, j);
                if (ampB <= 0f) continue;
                total += PairDissonance(ReferenceHz * i, ampA, ReferenceHz * ratio * j, ampB);
            }
        }
        return total;
    }

    static float PairDissonance(float f1, float a1, float f2, float a2) {
        float fMin = Math.Min(f1, f2);
        float s = DStar / (S1 * fMin + S2);
        float x = Math.Abs(f2 - f1);
        return a1 * a2 * (Mathf.Exp(-B1 * s * x) - Mathf.Exp(-B2 * s * x));
    }
}
