using System;
using System.Collections.Generic;
using UnityEngine;

// One note of a sample sheet: where it sits in the packed clip
[Serializable]
public struct NoteSlice
{
    public int midi;
    public float start;
    public float length;
}

// A chromatic run of one instrument's notes packed into one clip (cut from an export with one
// note every slot by SheetCutter). The game plays a note by starting the clip at its slice.
[Serializable]
public class SampleSheet
{
    public AudioClip clip;
    public NoteSlice[] notes = new NoteSlice[0];

    public bool IsEmpty => clip == null || notes == null || notes.Length == 0;
    public int Lowest => IsEmpty ? 0 : notes[0].midi;
    public int Highest => IsEmpty ? 0 : notes[notes.Length - 1].midi;

    // The note, or the same pitch class in the nearest octave there is, or the nearest note
    public bool TryGet(int midi, out NoteSlice slice) {
        slice = default;
        if (IsEmpty)
            return false;
        int best = -1, bestCost = int.MaxValue;
        for (int i = 0; i < notes.Length; i++) {
            int distance = Math.Abs(notes[i].midi - midi);
            int cost = distance % 12 == 0 ? distance : 1000 + distance;
            if (cost < bestCost) {
                bestCost = cost;
                best = i;
            }
        }
        slice = notes[best];
        return true;
    }
}

// Cuts a chromatic export (one note every slotSeconds, rising a semitone each slot) into its
// notes and packs them tightly, each brought to the same peak: what the sound importer runs.
// Samples are interleaved floats in [-1, 1].
public static class SheetCutter
{
    // A slot quieter than this is empty (an export's trailing slot)
    public const float SilentPeak = 0.005f;
    const float OnsetFraction = 0.02f, EndFraction = 0.003f;
    const float PreRollSeconds = 0.002f, TailSeconds = 0.02f, FadeInSeconds = 0.002f, FadeOutSeconds = 0.025f, GapSeconds = 0.1f;

    public struct Cut
    {
        public int slot;
        public int from, to;   // frames in the source
        public float peak;
    }

    public static double SlotSeconds(float bpm, float beatsPerSlot) => beatsPerSlot * 60.0 / bpm;

    public static List<Cut> Find(float[] samples, int channels, int rate, double slotSeconds) {
        var cuts = new List<Cut>();
        int frames = samples.Length / channels;
        int slots = (int)Math.Round(frames / (double)rate / slotSeconds);
        for (int s = 0; s < slots; s++) {
            int a = (int)Math.Round(s * slotSeconds * rate), b = Math.Min(frames, (int)Math.Round((s + 1) * slotSeconds * rate));
            float peak = 0f;
            for (int f = a; f < b; f++)
                peak = Math.Max(peak, FramePeak(samples, channels, f));
            if (peak < SilentPeak)
                continue;
            int onset = a, end = b - 1;
            while (onset < b && FramePeak(samples, channels, onset) < peak * OnsetFraction)
                onset++;
            while (end > onset && FramePeak(samples, channels, end) < peak * EndFraction)
                end--;
            cuts.Add(new Cut {
                slot = s,
                from = Math.Max(a, onset - (int)(PreRollSeconds * rate)),
                to = Math.Min(b, end + (int)(TailSeconds * rate)),
                peak = peak,
            });
        }
        return cuts;
    }

    // The notes one after another with a gap of silence (a voice stopped a frame late hears nothing more), each scaled to targetPeak (at most maxGain×),
    // faded at both ends. slices[i] is cuts[i]'s place in the result, in seconds.
    public static float[] Pack(float[] samples, int channels, int rate, List<Cut> cuts, int lowestMidi,
                               float targetPeak, float maxGain, out NoteSlice[] slices) {
        int gap = (int)(GapSeconds * rate);
        int total = gap;
        foreach (Cut c in cuts)
            total += c.to - c.from + gap;
        var packed = new float[total * channels];
        slices = new NoteSlice[cuts.Count];
        int at = gap;
        int fadeIn = Math.Max(1, (int)(FadeInSeconds * rate)), fadeOut = Math.Max(1, (int)(FadeOutSeconds * rate));
        for (int i = 0; i < cuts.Count; i++) {
            Cut c = cuts[i];
            int length = c.to - c.from;
            float gain = Math.Min(maxGain, targetPeak / Math.Max(1e-6f, c.peak));
            for (int f = 0; f < length; f++) {
                float fade = Math.Min(1f, Math.Min((f + 1) / (float)fadeIn, (length - f) / (float)fadeOut));
                for (int ch = 0; ch < channels; ch++)
                    packed[(at + f) * channels + ch] = samples[(c.from + f) * channels + ch] * gain * fade;
            }
            slices[i] = new NoteSlice { midi = lowestMidi + c.slot, start = at / (float)rate, length = length / (float)rate };
            at += length + gap;
        }
        return packed;
    }

    static float FramePeak(float[] samples, int channels, int frame) {
        float peak = 0f;
        for (int ch = 0; ch < channels; ch++)
            peak = Math.Max(peak, Math.Abs(samples[frame * channels + ch]));
        return peak;
    }
}
