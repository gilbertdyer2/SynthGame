using UnityEngine;

public enum Waveform { Sine, Triangle, Square, Saw }

public static class WaveformInfo
{
    // Matches the Wwise Synth One RTPC mapping used by Synth.stringToWave
    public static float RtpcValue(Waveform w) {
        switch (w) {
            case Waveform.Triangle: return 25;
            case Waveform.Square:   return 50;
            case Waveform.Saw:      return 75;
            default:                return 0;
        }
    }

    // Amplitude of harmonic n (1 = fundamental) for an ideal band-unlimited waveform
    public static float HarmonicAmplitude(Waveform w, int n) {
        switch (w) {
            case Waveform.Sine:
                return n == 1 ? 1f : 0f;
            case Waveform.Triangle:
                return n % 2 == 1 ? 1f / (n * n) : 0f;
            case Waveform.Square:
                return n % 2 == 1 ? 1f / n : 0f;
            default: // Saw
                return 1f / n;
        }
    }

    public static Color DisplayColor(Waveform w) {
        switch (w) {
            case Waveform.Triangle: return new Color(0.45f, 1f, 0.55f);
            case Waveform.Square:   return new Color(1f, 0.8f, 0.3f);
            case Waveform.Saw:      return new Color(1f, 0.35f, 0.45f);
            default:                return new Color(0.4f, 0.85f, 1f);
        }
    }
}
