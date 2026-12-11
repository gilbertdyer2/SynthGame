// Picks the note the synth plays at a moment of the music: the last note the melody played.
// When several notes started together, each shot takes the next one and wraps around, like
// an arpeggiator; the step resets whenever the melody moves on to a new note or chord.
// `reverse` runs the arpeggio the other way (from the chord's last note back to its first):
// a fresh chord starts at its last note, and mid-chord it steps back from the note just played.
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
