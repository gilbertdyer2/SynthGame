using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class MelodyTests
{
    // ---------------------------------------------------------------- MIDI bytes

    static void VarLen(List<byte> bytes, int value) {
        var stack = new Stack<byte>();
        stack.Push((byte)(value & 0x7F));
        while ((value >>= 7) > 0)
            stack.Push((byte)((value & 0x7F) | 0x80));
        bytes.AddRange(stack);
    }

    static void Event(List<byte> track, int delta, params int[] data) {
        VarLen(track, delta);
        foreach (int b in data)
            track.Add((byte)b);
    }

    static void Tempo(List<byte> track, int delta, int microsPerQuarter) {
        Event(track, delta, 0xFF, 0x51, 0x03, microsPerQuarter >> 16, (microsPerQuarter >> 8) & 0xFF, microsPerQuarter & 0xFF);
    }

    static void End(List<byte> track, int delta) {
        Event(track, delta, 0xFF, 0x2F, 0x00);
    }

    static byte[] File(int format, int ticksPerQuarter, params List<byte>[] tracks) {
        var bytes = new List<byte> { (byte)'M', (byte)'T', (byte)'h', (byte)'d', 0, 0, 0, 6,
            0, (byte)format, 0, (byte)tracks.Length, (byte)(ticksPerQuarter >> 8), (byte)(ticksPerQuarter & 0xFF) };
        foreach (var track in tracks) {
            bytes.AddRange(new[] { (byte)'M', (byte)'T', (byte)'r', (byte)'k' });
            int n = track.Count;
            bytes.AddRange(new[] { (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n });
            bytes.AddRange(track);
        }
        return bytes.ToArray();
    }

    // Format 1: a tempo track (120 BPM, 60 BPM from beat 2) and a note track at 480 PPQ
    static byte[] TwoTrackFile() {
        var conductor = new List<byte>();
        Tempo(conductor, 0, 500000);
        Event(conductor, 0, 0xFF, 0x58, 0x04, 3, 2, 24, 8); // 3/4
        Tempo(conductor, 960, 1000000);
        End(conductor, 0);

        var notes = new List<byte>();
        Event(notes, 0, 0x90, 69, 100);      // A4 at beat 0
        Event(notes, 480, 69, 0);            // running status, velocity 0 = note off
        Event(notes, 0, 60, 90);             // C4 + E4 together at beat 1
        Event(notes, 0, 64, 90);
        Event(notes, 480, 0x80, 60, 0);
        Event(notes, 0, 0x80, 64, 0);
        Event(notes, 480, 0x91, 72, 80);     // C5 on channel 1 at beat 3 (after the tempo change)
        Event(notes, 240, 0x81, 72, 0);
        End(notes, 0);
        return File(1, 480, conductor, notes);
    }

    [Test]
    public void ParsesNotesWithRunningStatusAndVelocityZeroOffs() {
        MidiFile midi = MidiFile.Parse(TwoTrackFile());

        Assert.That(midi.TicksPerQuarter, Is.EqualTo(480));
        Assert.That(midi.Notes.Count, Is.EqualTo(4));
        Assert.That(midi.Notes[0].note, Is.EqualTo(69));
        Assert.That(midi.Notes[0].endTick, Is.EqualTo(480));
        Assert.That(midi.Notes[1].note, Is.EqualTo(60), "simultaneous notes keep file order");
        Assert.That(midi.Notes[2].note, Is.EqualTo(64));
        Assert.That(midi.Notes[3].channel, Is.EqualTo(1));
        Assert.That(midi.Notes[3].track, Is.EqualTo(1));
        Assert.That(midi.Numerator, Is.EqualTo(3));
        Assert.That(midi.Denominator, Is.EqualTo(4));
        Assert.That(midi.Bpm, Is.EqualTo(120).Within(0.001));
    }

    [Test]
    public void TimesFollowTheTempoMap() {
        MidiFile midi = MidiFile.Parse(TwoTrackFile());

        Assert.That(midi.Notes[1].startMs, Is.EqualTo(500).Within(0.001));
        // Two beats at 120 BPM (1000 ms), then one beat at 60 BPM (1000 ms)
        Assert.That(midi.Notes[3].startMs, Is.EqualTo(2000).Within(0.001));
        Assert.That(midi.Notes[3].endMs, Is.EqualTo(2500).Within(0.001));
    }

    [Test]
    public void MelodyFromMidiFiltersAndRoundsItsLengthUpToABar() {
        MidiFile midi = MidiFile.Parse(TwoTrackFile());

        MelodyTrack all = MelodyTrack.FromMidi(midi);
        Assert.That(all.notes.Length, Is.EqualTo(4));
        // The file ends at tick 1680; bars are 3 beats (1440 ticks), so two bars = 2880 ticks
        Assert.That(all.lengthMs, Is.EqualTo((float)midi.TicksToMs(2880)).Within(0.01f));
        Assert.That(all.GroupCount, Is.EqualTo(3));
        Assert.That(all.GroupSize(1), Is.EqualTo(2));

        Assert.That(MelodyTrack.FromMidi(midi, channel: 1).notes.Length, Is.EqualTo(1));
        Assert.That(MelodyTrack.FromMidi(midi, track: 0).notes.Length, Is.EqualTo(0));
        Assert.That(MelodyTrack.FromMidi(midi, lengthBars: 1f).lengthMs, Is.EqualTo((float)midi.TicksToMs(1440)).Within(0.01f));
    }

    [Test]
    public void ATempoOverrideReplacesTheFilesTempoMap() {
        // 60 BPM throughout: beat 1 is at 1000 ms, beat 3 at 3000 ms (no slowdown at beat 2)
        MidiFile midi = MidiFile.Parse(TwoTrackFile(), 60);
        Assert.That(midi.HasTempo, Is.True);
        Assert.That(midi.Bpm, Is.EqualTo(60).Within(0.001));
        Assert.That(midi.Notes[1].startMs, Is.EqualTo(1000).Within(0.001));
        Assert.That(midi.Notes[3].startMs, Is.EqualTo(3000).Within(0.001));

        var noTempo = new List<byte>();
        Event(noTempo, 0, 0x90, 60, 100);
        Event(noTempo, 96, 0x80, 60, 0);
        End(noTempo, 0);
        MidiFile plain = MidiFile.Parse(File(0, 96, noTempo));
        Assert.That(plain.HasTempo, Is.False, "Ableton clip exports carry no tempo");
        Assert.That(plain.Bpm, Is.EqualTo(120).Within(0.001));
    }

    [Test]
    public void RejectsFilesThatAreNotMidi() {
        Assert.Throws<System.FormatException>(() => MidiFile.Parse(new byte[] { 1, 2, 3 }));
    }

    // ---------------------------------------------------------------- sequencer

    static MelodyNote N(float startMs, int note, float durationMs = 100f) {
        return new MelodyNote { startMs = startMs, durationMs = durationMs, midiNote = note };
    }

    // A4 at 500, a C-E-G chord at 1000 (strummed over 15 ms), B4 at 2000; 3 s long
    static MelodyTrack Melody(bool loops = true) {
        return MelodyTrack.Create(new[] { N(500, 69), N(1000, 60), N(1008, 64), N(1015, 67), N(2000, 71) }, 3000f, loops);
    }

    [Test]
    public void PlaysTheLastNoteTheMelodyPlayedEvenThroughRests() {
        var sequencer = new MelodySequencer(Melody());

        Assert.That(sequencer.Next(500).midiNote, Is.EqualTo(69));
        Assert.That(sequencer.Next(700).midiNote, Is.EqualTo(69), "the note ended at 600 but is still the last played");
        Assert.That(sequencer.Next(999).midiNote, Is.EqualTo(69));
        Assert.That(sequencer.Next(2500).midiNote, Is.EqualTo(71));
    }

    [Test]
    public void StepsThroughAChordInOrderAndWrapsAround() {
        var sequencer = new MelodySequencer(Melody());

        var played = new List<int>();
        for (int i = 0; i < 5; i++)
            played.Add(sequencer.Next(1100 + i * 50).midiNote);

        Assert.That(played, Is.EqualTo(new[] { 60, 64, 67, 60, 64 }));
    }

    [Test]
    public void ReversedTheArpeggioRunsFromTheLastNoteBackAndWraps() {
        var sequencer = new MelodySequencer(Melody());

        var played = new List<int>();
        for (int i = 0; i < 4; i++)
            played.Add(sequencer.Next(1100 + i * 50, reverse: true).midiNote);

        Assert.That(played, Is.EqualTo(new[] { 67, 64, 60, 67 }));
    }

    [Test]
    public void FlippingDirectionMidChordStepsBackFromTheNoteJustPlayed() {
        var sequencer = new MelodySequencer(Melody());
        Assert.That(sequencer.Next(1100).midiNote, Is.EqualTo(60));
        Assert.That(sequencer.Next(1150).midiNote, Is.EqualTo(64));
        Assert.That(sequencer.Peek(1200, reverse: true).midiNote, Is.EqualTo(60));
        Assert.That(sequencer.Next(1200, reverse: true).midiNote, Is.EqualTo(60));
        Assert.That(sequencer.Next(1250).midiNote, Is.EqualTo(64), "and forward again from there");
    }

    [Test]
    public void TheStepResetsWhenTheMelodyMovesOn() {
        MelodyTrack track = MelodyTrack.Create(new[] { N(0, 60), N(0, 64), N(0, 67), N(1000, 62), N(1000, 65) }, 2000f);
        var sequencer = new MelodySequencer(track);

        Assert.That(sequencer.Next(100).midiNote, Is.EqualTo(60));
        Assert.That(sequencer.Next(200).midiNote, Is.EqualTo(64));
        Assert.That(sequencer.Moved(900), Is.False);
        Assert.That(sequencer.Moved(1000), Is.True);
        Assert.That(sequencer.Next(1000).midiNote, Is.EqualTo(62));
        Assert.That(sequencer.Moved(1500), Is.False);
        Assert.That(sequencer.Next(1500).midiNote, Is.EqualTo(65));
        // Back at the first chord on the next pass: from its first note again
        Assert.That(sequencer.Next(2100).midiNote, Is.EqualTo(60));
    }

    [Test]
    public void SimultaneousNotesKeepTheOrderTheyWereGivenIn() {
        MelodyTrack track = MelodyTrack.Create(new[] { N(0, 72), N(0, 60), N(0, 67) }, 1000f);
        var sequencer = new MelodySequencer(track);

        Assert.That(sequencer.Next(0).midiNote, Is.EqualTo(72));
        Assert.That(sequencer.Next(0).midiNote, Is.EqualTo(60));
        Assert.That(sequencer.Next(0).midiNote, Is.EqualTo(67));
    }

    [Test]
    public void NotesOutsideTheChordWindowAreSeparateSteps() {
        MelodyTrack track = MelodyTrack.Create(new[] { N(0, 60), N(30, 64) }, 1000f, true, 20f);
        Assert.That(track.GroupCount, Is.EqualTo(2));
        track.chordWindowMs = 40f;
        Assert.That(track.GroupCount, Is.EqualTo(1));
    }

    [Test]
    public void BeforeTheFirstNoteItPlaysTheFirstThenTheLastOnceLooped() {
        var sequencer = new MelodySequencer(Melody());

        Assert.That(sequencer.Next(100).midiNote, Is.EqualTo(69), "nothing has played yet: the first note");
        Assert.That(sequencer.Next(2900).midiNote, Is.EqualTo(71));
        Assert.That(sequencer.Next(100).midiNote, Is.EqualTo(71), "after the loop the last note is still the last played");
        Assert.That(sequencer.Next(3100).midiNote, Is.EqualTo(71), "times past the end wrap");
        Assert.That(sequencer.Next(3600).midiNote, Is.EqualTo(69));
        Assert.That(sequencer.Next(-50).midiNote, Is.EqualTo(71), "pre-entry counts as before the first note");
    }

    [Test]
    public void ANonLoopingMelodyHoldsItsLastNote() {
        var sequencer = new MelodySequencer(Melody(loops: false));
        Assert.That(sequencer.Next(9000).midiNote, Is.EqualTo(71));
        Assert.That(sequencer.Next(100).midiNote, Is.EqualTo(69));
    }

    [Test]
    public void AnEmptyMelodyPlaysNothing() {
        var sequencer = new MelodySequencer(MelodyTrack.Create(new MelodyNote[0], 1000f));
        Assert.That(sequencer.HasNotes, Is.False);
        Assert.That(sequencer.Moved(10), Is.False);
        Assert.That(sequencer.Next(10).midiNote, Is.EqualTo(0));
    }

    [Test]
    public void MidiNotesMapToEqualTemperament() {
        Assert.That(MelodyTrack.MidiToHz(69), Is.EqualTo(440f).Within(0.001f));
        Assert.That(MelodyTrack.MidiToHz(57), Is.EqualTo(220f).Within(0.001f));
        Assert.That(MelodyTrack.MidiToHz(60), Is.EqualTo(261.626f).Within(0.01f));
        Assert.That(MelodyTrack.NoteName(60), Is.EqualTo("C4"));
        Assert.That(MelodyTrack.NoteName(70), Is.EqualTo("A#4"));
    }

    [Test]
    public void TheRunnerCountsEveryNoteItStarts() {
        var tuning = ScriptableObject.CreateInstance<SynthTuning>();
        var stats = PatchStats.Compute(new SynthPatch { shape = EnvelopeShapeKind.Pluck }, tuning);
        var runner = new EnvelopeRunner(stats.Envelope);
        var events = new List<EnvelopeEvent>();

        Assert.That(runner.NoteCount, Is.EqualTo(0));
        runner.Tick(0.01f, true, events);
        Assert.That(runner.NoteCount, Is.EqualTo(1));
        // Held plucks retrigger: one note per attack + decay
        float note = stats.Envelope.attack + stats.Envelope.decay;
        for (float t = 0f; t < note * 2.5f; t += 0.01f)
            runner.Tick(0.01f, true, events);
        Assert.That(runner.NoteCount, Is.EqualTo(3));
        Object.DestroyImmediate(tuning);
    }
}
