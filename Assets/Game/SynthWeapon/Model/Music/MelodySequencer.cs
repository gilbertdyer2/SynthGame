// Picks the note the synth plays at a moment of the music: the last note the melody played.
// When several notes started together, each shot takes the next one and wraps around, like
// a step sequencer; the step resets whenever the melody moves on to a new note or chord.
// Pure C#: the caller supplies the music time.
public class MelodySequencer
{
    public MelodyTrack Track { get; }
    // Group the last note was taken from (-1 before the first shot)
    public int Group { get; private set; } = -1;

    int cursor;
    bool started;

    public MelodySequencer(MelodyTrack track) {
        Track = track;
    }

    public bool HasNotes => Track != null && Track.GroupCount > 0;

    public void Reset() {
        Group = -1;
        cursor = 0;
        started = false;
    }

    // Has the melody moved to a different group since the last note was taken?
    public bool Moved(double ms) {
        return HasNotes && Resolve(ms) != Group;
    }

    // The note a shot at ms plays; advances the step within the current group
    public MelodyNote Next(double ms) {
        if (!HasNotes)
            return default;
        int group = Resolve(ms);
        if (group != Group) {
            Group = group;
            cursor = 0;
        }
        MelodyNote note = Track.Note(group, cursor);
        cursor = (cursor + 1) % Track.GroupSize(group);
        return note;
    }

    // The note Next would return, without advancing
    public MelodyNote Peek(double ms) {
        if (!HasNotes)
            return default;
        int group = Resolve(ms);
        return Track.Note(group, group == Group ? cursor : 0);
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
