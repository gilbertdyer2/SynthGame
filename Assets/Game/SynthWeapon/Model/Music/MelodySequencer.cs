using System;

// Picks the note the synth plays at a moment of the music: the last note the melody played.
// When several notes started together, each shot takes the next one and wraps around, like
// an arpeggiator; the step resets whenever the melody moves on to a new note or chord.
// `reverse` runs the arpeggio the other way (from the chord's last note back to its first):
// a fresh chord starts at its last note, and mid-chord it steps back from the note just played.
// Aim sweep (NextContour) is the other way to play: the melody gives the harmony and the player
// the contour. Each note steps up or down a ladder of the tones the melody is using now (the
// current chord plus the notes of the last poolMs), from the note played last; zero steps keeps
// the nearest tone of the current chord. Notes stay within an octave of the melody's register,
// folding back an octave past either end.
// Pure C#: the caller supplies the music time.
public class MelodySequencer
{
    public MelodyTrack Track { get; }
    // Group the last note was taken from (-1 before the first shot)
    public int Group { get; private set; } = -1;

    // Index in Group of the note taken last (-1: none yet)
    int last = -1;
    bool started;

    public MelodySequencer(MelodyTrack track) {
        Track = track;
    }

    public bool HasNotes => Track != null && Track.GroupCount > 0;

    public void Reset() {
        Group = -1;
        last = -1;
        started = false;
    }

    // Has the melody moved to a different group since the last note was taken?
    public bool Moved(double ms) {
        return HasNotes && Resolve(ms) != Group;
    }

    // The note a shot at ms plays; advances the step within the current group
    public MelodyNote Next(double ms, bool reverse = false) {
        if (!HasNotes)
            return default;
        int group = Resolve(ms);
        int index = StepFrom(group, reverse);
        Group = group;
        last = index;
        return Track.Note(group, index);
    }

    // The note Next would return, without advancing
    public MelodyNote Peek(double ms, bool reverse = false) {
        if (!HasNotes)
            return default;
        int group = Resolve(ms);
        return Track.Note(group, StepFrom(group, reverse));
    }

    // Aim sweep: `steps` up (positive) or down the ladder from `fromMidi` (-1: no note yet, take the
    // melody's own); `poolMs` is how far back the melody's recent notes join the ladder
    public MelodyNote NextContour(double ms, int steps, int fromMidi, float poolMs) {
        if (!HasNotes)
            return default;
        int group = Resolve(ms);
        MelodyNote note = Track.Note(group, 0);
        note.midiNote = Contour(Track, group, steps, fromMidi, poolMs);
        Group = group;
        last = -1;
        return note;
    }

    public MelodyNote PeekContour(double ms, int steps, int fromMidi, float poolMs) {
        if (!HasNotes)
            return default;
        int group = Resolve(ms);
        MelodyNote note = Track.Note(group, 0);
        note.midiNote = Contour(Track, group, steps, fromMidi, poolMs);
        return note;
    }

    public static int Contour(MelodyTrack track, int group, int steps, int fromMidi, float poolMs) {
        int size = track.GroupSize(group);
        if (fromMidi < 0)
            return track.Note(group, 0).midiNote;

        // The register: an octave either side of the chord's middle
        float sum = 0f;
        bool[] chord = new bool[12];
        for (int i = 0; i < size; i++) {
            int midi = track.Note(group, i).midiNote;
            sum += midi;
            chord[Mod12(midi)] = true;
        }
        int center = (int)Math.Round(sum / size);
        int lo = center - 12, hi = center + 12;

        int result;
        if (steps == 0) {
            // Stay put: the current chord's tone nearest the last note (the lower one on a tie)
            result = fromMidi;
            for (int d = 0; d <= 6; d++) {
                if (chord[Mod12(fromMidi - d)]) { result = fromMidi - d; break; }
                if (chord[Mod12(fromMidi + d)]) { result = fromMidi + d; break; }
            }
        }
        else {
            bool[] pool = (bool[])chord.Clone();
            float start = track.GroupStartMs(group);
            for (int g = group - 1; g >= 0 && track.GroupStartMs(g) >= start - poolMs; g--) {
                for (int i = 0; i < track.GroupSize(g); i++)
                    pool[Mod12(track.Note(g, i).midiNote)] = true;
            }
            result = fromMidi;
            int direction = steps > 0 ? 1 : -1;
            for (int s = 0; s < Math.Abs(steps); s++) {
                int x = result + direction;
                while (!pool[Mod12(x)])
                    x += direction;
                result = x;
            }
        }
        while (result > hi) result -= 12;
        while (result < lo) result += 12;
        return result;
    }

    static int Mod12(int midi) => ((midi % 12) + 12) % 12;

    int StepFrom(int group, bool reverse) {
        int size = Track.GroupSize(group);
        if (group != Group || last < 0)
            return reverse ? size - 1 : 0;
        return ((last + (reverse ? -1 : 1)) % size + size) % size;
    }

    int Resolve(double ms) {
        if (Track.loops && Track.lengthMs > 0f && ms >= Track.lengthMs)
            ms %= Track.lengthMs;

        int group = Track.GroupAt(ms);
        if (group >= 0) {
            started = true;
            return group;
        }
        // Before the first note: on a later pass of a loop the last note is still the
        // "last played"; on the first pass there is none yet, so take the first
        return started && Track.loops ? Track.GroupCount - 1 : 0;
    }
}
