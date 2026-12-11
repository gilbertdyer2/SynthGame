using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct MelodyNote
{
    public float startMs;
    public float durationMs;
    public int midiNote;

    public float Hz => MelodyTrack.MidiToHz(midiNote);
}

// The melody of a music track as data: which note the synth should play at each moment of
// the backing audio. Made from a .mid file by MidiMelodyImporter; times are milliseconds
// from the start of the audio, so the only link to the audio is its play position.
// Notes that start together (within chordWindowMs) form a group the weapon steps through;
// a track built by Sounding (several parts) groups every note held at each moment instead.
public class MelodyTrack : ScriptableObject
{
    [Tooltip("Sorted by start; notes that start together keep their order in the MIDI file")]
    public MelodyNote[] notes = new MelodyNote[0];
    [Tooltip("Length of the music in ms (the loop point when it loops)")]
    public float lengthMs;
    public bool loops = true;
    [Tooltip("Notes starting within this many ms of a group's first note belong to that group")]
    public float chordWindowMs = 20f;
    [Tooltip("Tempo at the start of the MIDI file (information only; timing is stored in ms)")]
    public float bpm = 120f;

    [NonSerialized] int[] groupFirst;
    [NonSerialized] MelodyNote[] groupedFrom;
    [NonSerialized] float groupedWindow;

    public int GroupCount {
        get {
            EnsureGroups();
            return groupFirst.Length;
        }
    }

    public static MelodyTrack Create(IList<MelodyNote> source, float lengthMs, bool loops = true, float chordWindowMs = 20f) {
        var track = CreateInstance<MelodyTrack>();
        track.notes = new MelodyNote[source.Count];
        source.CopyTo(track.notes, 0);
        // Stable, so simultaneous notes keep the order they were given in
        var order = new int[track.notes.Length];
        for (int i = 0; i < order.Length; i++)
            order[i] = i;
        var unsorted = (MelodyNote[])track.notes.Clone();
        Array.Sort(order, (a, b) => {
            int byStart = unsorted[a].startMs.CompareTo(unsorted[b].startMs);
            return byStart != 0 ? byStart : a.CompareTo(b);
        });
        for (int i = 0; i < order.Length; i++)
            track.notes[i] = unsorted[order[i]];
        track.lengthMs = lengthMs;
        track.loops = loops;
        track.chordWindowMs = chordWindowMs;
        return track;
    }

    // track / channel: -1 takes every one. lengthBars: 0 rounds the file's end up to a whole bar.
    public static MelodyTrack FromMidi(MidiFile midi, int track = -1, int channel = -1, float lengthBars = 0f,
                                       bool loops = true, float chordWindowMs = 20f) {
        var picked = new List<MelodyNote>();
        long lastEnd = 0;
        foreach (MidiNote note in midi.Notes) {
            if ((track >= 0 && note.track != track) || (channel >= 0 && note.channel != channel))
                continue;
            picked.Add(new MelodyNote {
                startMs = (float)note.startMs,
                durationMs = (float)(note.endMs - note.startMs),
                midiNote = note.note,
            });
            lastEnd = Math.Max(lastEnd, note.endTick);
        }

        long bar = Math.Max(1, midi.TicksPerBar);
        long endTick;
        if (lengthBars > 0f) {
            endTick = (long)Math.Round(lengthBars * bar);
        }
        else {
            endTick = Math.Max(midi.EndTick, lastEnd);
            endTick = (endTick + bar - 1) / bar * bar;
        }

        var result = Create(picked, (float)midi.TicksToMs(endTick), loops, chordWindowMs);
        result.bpm = (float)midi.Bpm;
        return result;
    }

    // Harmony from every note that is sounding, not just the ones that start together: the
    // notes (of any number of parts, e.g. one .mid per synth of the song) are cut wherever any
    // note starts or ends, and each stretch becomes a group of the distinct pitches held through
    // it, low to high. Changes closer together than windowMs are one change (parts that start a
    // hair apart, stray slivers of notes). Where nothing sounds, no group starts, so the last
    // stretch's notes stay the ones to play.
    public static MelodyTrack Sounding(IList<MelodyNote> source, float lengthMs, bool loops = true, float windowMs = 20f) {
        var times = new List<float>();
        foreach (MelodyNote n in source) {
            times.Add(n.startMs);
            times.Add(n.startMs + n.durationMs);
        }
        times.Sort();
        var cuts = new List<float>();
        foreach (float t in times) {
            if (cuts.Count == 0 || t - cuts[cuts.Count - 1] > windowMs)
                cuts.Add(t);
        }

        var result = new List<MelodyNote>();
        var held = new SortedSet<int>();
        var previous = new SortedSet<int>();
        float groupStart = -1f;
        for (int i = 0; i + 1 < cuts.Count; i++) {
            float from = cuts[i], to = cuts[i + 1], middle = (from + to) * 0.5f;
            held.Clear();
            foreach (MelodyNote n in source) {
                if (n.startMs <= middle && n.startMs + n.durationMs > middle)
                    held.Add(n.midiNote);
            }
            if (held.Count == 0)
                continue;
            // The same notes carried on (a part ending as another starts them): one stretch
            if (held.SetEquals(previous) && groupStart >= 0f) {
                for (int k = result.Count - held.Count; k < result.Count; k++) {
                    MelodyNote longer = result[k];
                    longer.durationMs = to - groupStart;
                    result[k] = longer;
                }
                continue;
            }
            groupStart = from;
            foreach (int midi in held)
                result.Add(new MelodyNote { startMs = from, durationMs = to - from, midiNote = midi });
            previous = new SortedSet<int>(held);
        }
        // Every stretch starts exactly together and stretches are over windowMs apart
        return Create(result, lengthMs, loops, Mathf.Min(1f, windowMs * 0.5f));
    }

    public float GroupStartMs(int group) {
        EnsureGroups();
        return notes[groupFirst[group]].startMs;
    }

    public int GroupSize(int group) {
        EnsureGroups();
        int next = group + 1 < groupFirst.Length ? groupFirst[group + 1] : notes.Length;
        return next - groupFirst[group];
    }

    public MelodyNote Note(int group, int indexInGroup) {
        EnsureGroups();
        return notes[groupFirst[group] + indexInGroup];
    }

    // The last group that has started at ms, or -1 before the first note
    public int GroupAt(double ms) {
        EnsureGroups();
        int lo = 0, hi = groupFirst.Length - 1, found = -1;
        while (lo <= hi) {
            int mid = (lo + hi) / 2;
            if (notes[groupFirst[mid]].startMs <= ms) {
                found = mid;
                lo = mid + 1;
            }
            else {
                hi = mid - 1;
            }
        }
        return found;
    }

    void EnsureGroups() {
        if (notes == null)
            notes = new MelodyNote[0];
        if (groupFirst != null && ReferenceEquals(groupedFrom, notes) && groupedWindow == chordWindowMs)
            return;

        var firsts = new List<int>();
        float groupStart = 0f;
        for (int i = 0; i < notes.Length; i++) {
            if (firsts.Count == 0 || notes[i].startMs - groupStart > chordWindowMs) {
                firsts.Add(i);
                groupStart = notes[i].startMs;
            }
        }
        groupFirst = firsts.ToArray();
        groupedFrom = notes;
        groupedWindow = chordWindowMs;
    }

    public static float MidiToHz(float midiNote) {
        return 440f * Mathf.Pow(2f, (midiNote - 69f) / 12f);
    }

    static readonly string[] Names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

    // 60 = C4
    public static string NoteName(int midiNote) {
        int n = Mathf.Clamp(midiNote, 0, 127);
        return Names[n % 12] + (n / 12 - 1);
    }
}
