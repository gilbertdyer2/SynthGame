using System.Collections.Generic;

// Which note an enemy sings: one of the track's scale notes that the harmony is not playing
// right now, in no octave at all (a D chord rules out every D). Pitch-class sets are 12-bit
// masks (bit 0 = C). The scale is whatever pitch classes the track uses (Dest: D major).
public static class OutsideChord
{
    public const int AllPitchClasses = 0xFFF;
    // Without a track: D major (D E F# G A B C#)
    public static readonly int DMajor = MaskOf(new[] { 2, 4, 6, 7, 9, 11, 1 });

    public static int MaskOf(IEnumerable<int> midiNotes) {
        int mask = 0;
        foreach (int n in midiNotes)
            mask |= Bit(n);
        return mask;
    }

    public static int Bit(int midi) => 1 << (((midi % 12) + 12) % 12);

    public static bool Has(int mask, int midi) => (mask & Bit(midi)) != 0;

    // Every pitch class the track plays anywhere
    public static int ScaleOf(MelodyTrack track) {
        if (track == null || track.notes == null || track.notes.Length == 0)
            return DMajor;
        int mask = 0;
        foreach (MelodyNote n in track.notes)
            mask |= Bit(n.midiNote);
        return mask;
    }

    // The pitch classes of the group sounding at ms (a looping track wraps to its last group)
    public static int ChordAt(MelodyTrack track, double ms) {
        if (track == null || track.GroupCount == 0)
            return 0;
        if (track.loops && track.lengthMs > 0f)
            ms = ((ms % track.lengthMs) + track.lengthMs) % track.lengthMs;
        int group = track.GroupAt(ms);
        if (group < 0)
            group = track.loops ? track.GroupCount - 1 : 0;
        int mask = 0, size = track.GroupSize(group);
        for (int i = 0; i < size; i++)
            mask |= Bit(track.Note(group, i).midiNote);
        return mask;
    }

    // Scale notes outside the chord; when the chord covers the scale, any note outside it
    public static int Allowed(int scale, int chord) {
        int allowed = scale & ~chord & AllPitchClasses;
        if (allowed == 0)
            allowed = ~chord & AllPitchClasses;
        return allowed == 0 ? AllPitchClasses : allowed;
    }

    // A note from `allowed` in scientific octave `octave` (C4 = 60), avoiding `avoidMidi`'s pitch
    // class when there is another choice, moved by whole octaves into [low, high]. random01 in [0, 1).
    public static int Pick(int allowed, int octave, int low, int high, int avoidMidi, float random01) {
        var choices = new List<int>(12);
        for (int pc = 0; pc < 12; pc++) {
            if ((allowed & (1 << pc)) != 0)
                choices.Add(pc);
        }
        if (choices.Count == 0)
            choices.Add(0);
        if (avoidMidi >= 0 && choices.Count > 1)
            choices.Remove(((avoidMidi % 12) + 12) % 12);
        int index = System.Math.Min(choices.Count - 1, (int)(random01 * choices.Count));
        return Fold(12 * (octave + 1) + choices[index], low, high);
    }

    // Whole octaves into [low, high] (a range under an octave can't hold every pitch class: clamped)
    public static int Fold(int midi, int low, int high) {
        if (high < low)
            return midi;
        while (midi < low)
            midi += 12;
        while (midi > high)
            midi -= 12;
        return midi < low ? low : midi;
    }
}
