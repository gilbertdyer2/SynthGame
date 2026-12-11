using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;

// Playing with the music: the beat grid, aim-sweep contour, and the rack's hover readouts
public class MusicPlayTests
{
    SynthTuning tuning;

    [SetUp]
    public void SetUp() {
        tuning = ScriptableObject.CreateInstance<SynthTuning>();
    }

    [TearDown]
    public void TearDown() {
        Object.DestroyImmediate(tuning);
    }

    static MelodyNote N(float startMs, int note) => new MelodyNote { startMs = startMs, durationMs = 200f, midiNote = note };

    // ---------------------------------------------------------------- beat grid

    [Test]
    public void GridStepsFollowTheTempo() {
        Assert.That(BeatGrid.StepMs(NoteValue.N4, 120f), Is.EqualTo(500.0).Within(1e-6));
        Assert.That(BeatGrid.StepMs(NoteValue.N2, 120f), Is.EqualTo(1000.0).Within(1e-6));
        Assert.That(BeatGrid.StepMs(NoteValue.N16, 120f), Is.EqualTo(125.0).Within(1e-6));
        Assert.That(BeatGrid.StepMs(NoteValue.N64, 120f), Is.EqualTo(31.25).Within(1e-6));
        Assert.That(BeatGrid.StepMs(NoteValue.Off, 120f), Is.EqualTo(0.0));
        Assert.That(BeatGrid.Labels.Length, Is.EqualTo(BeatGrid.Values.Length));
    }

    [Test]
    public void NextLineIsAtOrAfterAndRestartsAtTheLoop() {
        Assert.That(BeatGrid.NextLine(500, 500), Is.EqualTo(500.0).Within(1e-6), "a line itself");
        Assert.That(BeatGrid.NextLine(501, 500), Is.EqualTo(1000.0).Within(1e-6));
        // A 1800 ms loop: after 1500 the next line is the loop point, not 2000
        Assert.That(BeatGrid.NextLine(1600, 500, 1800), Is.EqualTo(1800.0).Within(1e-6));
        Assert.That(BeatGrid.NextLine(1900, 500, 1800), Is.EqualTo(2300.0).Within(1e-6), "the next pass's grid starts at the loop");
        Assert.That(BeatGrid.SinceLine(1030, 500), Is.EqualTo(30.0).Within(1e-6));
    }

    // ---------------------------------------------------------------- contour

    // A4 at 0, a C5-E5-G5 chord at 1000
    MelodyTrack Track() => MelodyTrack.Create(new[] { N(0, 69), N(1000, 72), N(1000, 76), N(1000, 79) }, 4000f);

    [Test]
    public void ContourStartsOnTheMelodyAndWalksTheChord() {
        MelodyTrack track = Track();
        Assert.That(MelodySequencer.Contour(track, 1, 0, -1, 0f), Is.EqualTo(72), "no note yet: the melody's own");
        Assert.That(MelodySequencer.Contour(track, 1, 1, 72, 0f), Is.EqualTo(76));
        Assert.That(MelodySequencer.Contour(track, 1, 2, 72, 0f), Is.EqualTo(79));
        Assert.That(MelodySequencer.Contour(track, 1, -1, 72, 0f), Is.EqualTo(67), "down to the G below");
        Object.DestroyImmediate(track);
    }

    [Test]
    public void StandingStillKeepsTheNearestChordTone() {
        MelodyTrack track = Track();
        Assert.That(MelodySequencer.Contour(track, 1, 0, 76, 0f), Is.EqualTo(76));
        Assert.That(MelodySequencer.Contour(track, 1, 0, 69, 0f), Is.EqualTo(67), "the A of the last chord moves to the nearest tone, G (lower on a tie)");
        Object.DestroyImmediate(track);
    }

    [Test]
    public void RecentMelodyNotesJoinTheLadder() {
        MelodyTrack track = Track();
        // With the A from 1000 ms back in the pool, a step up from G5 lands on A5
        Assert.That(MelodySequencer.Contour(track, 1, 1, 79, 2000f), Is.EqualTo(81));
        Assert.That(MelodySequencer.Contour(track, 1, 1, 79, 0f), Is.EqualTo(84), "without it, the C above");
        Object.DestroyImmediate(track);
    }

    [Test]
    public void ContourFoldsBackIntoTheRegister() {
        MelodyTrack track = Track();
        // The chord's middle is E5 (76): notes stay within an octave of it
        for (int steps = -9; steps <= 9; steps++) {
            int note = MelodySequencer.Contour(track, 1, steps, 76, 2000f);
            Assert.That(note, Is.InRange(64, 88), "steps " + steps);
        }
        Object.DestroyImmediate(track);
    }

    // ---------------------------------------------------------------- several parts, sounding harmony

    static MelodyNote L(float startMs, float durationMs, int note) => new MelodyNote { startMs = startMs, durationMs = durationMs, midiNote = note };

    static List<int> Group(MelodyTrack track, double ms) {
        int g = track.GroupAt(ms);
        var notes = new List<int>();
        for (int i = 0; i < track.GroupSize(g); i++)
            notes.Add(track.Note(g, i).midiNote);
        return notes;
    }

    [Test]
    public void SoundingHarmonyHoldsEveryPartsNotes() {
        // Part A holds D3 + F#4 for 0-2000; part B adds A4 at 1000-3000 (a canon, like Dest's synths)
        var track = MelodyTrack.Sounding(new[] { L(0, 2000, 50), L(0, 2000, 66), L(1000, 2000, 69) }, 4000f);
        Assert.That(Group(track, 500), Is.EqualTo(new[] { 50, 66 }));
        Assert.That(Group(track, 1500), Is.EqualTo(new[] { 50, 66, 69 }), "a note that started earlier is still playable");
        Assert.That(Group(track, 2500), Is.EqualTo(new[] { 69 }));
        Assert.That(Group(track, 3500), Is.EqualTo(new[] { 69 }), "a rest keeps the last notes");
        Object.DestroyImmediate(track);
    }

    [Test]
    public void SoundingHarmonyIgnoresSliversAndDuplicates() {
        // Two parts hold the same note; one part's note ends 5 ms before it starts again
        var track = MelodyTrack.Sounding(new[] { L(0, 995, 62), L(1000, 1000, 62), L(0, 2000, 62), L(0, 2000, 57) }, 2000f);
        Assert.That(track.GroupCount, Is.EqualTo(1), "nothing really changed");
        Assert.That(Group(track, 1500), Is.EqualTo(new[] { 57, 62 }));
        Object.DestroyImmediate(track);
    }

    [Test]
    public void DestPlaysWhatAnyOfItsFourSynthsHolds() {
        var dest = AssetDatabase.LoadAssetAtPath<MelodyTrack>("Assets/Game/Data/Music/Dest.mid");
        Assert.That(dest, Is.Not.Null);
        float beat = 60000f / 110.94f;
        // Beat 6: synth 4's D3 + F#4 chord (from beat 0) and synth 3's C#4 (from beat 4)
        Assert.That(Group(dest, beat * 6f), Is.EquivalentTo(new[] { 50, 61, 66 }));
        // Beat 14: synth 2's G2 + B3 (from 8) and synth 1's C#4 (from 12)... and synth 3's C#4 until 12
        Assert.That(Group(dest, beat * 14f), Is.EquivalentTo(new[] { 43, 59, 61 }));
    }

    // ---------------------------------------------------------------- hover readouts

    static readonly DeviceReadout.Colors Colors = new DeviceReadout.Colors { dim = "#111111", lit = "#222222", plain = "#333333" };

    ModuleInstance M(ModuleKind kind) => ModuleInstance.Create(tuning.GetModule(kind), Rarity.Common, tuning);

    [Test]
    public void EveryModuleDescribesItselfAndPutsTheKnobsBack() {
        foreach (ModuleKind kind in new[] { ModuleKind.Delay, ModuleKind.Distortion, ModuleKind.Filter, ModuleKind.Chorus, ModuleKind.Compressor, ModuleKind.Reverb }) {
            SynthPatch patch = new SynthPatch().WithModules(M(kind));
            RackLayout layout = RackLayout.Build(patch, tuning);
            DeviceSlot slot = layout.devices[1];
            slot.SetLiveNotch(0, slot.Window(0).y);   // as if a modulator had pushed it
            var before = new List<float[]>();
            foreach (DeviceSlot d in layout.devices)
                before.Add((float[])d.liveNotch.Clone());

            DeviceReadout.Text text = DeviceReadout.Describe(patch, tuning, layout, slot, 0, Colors);
            Assert.That(text.title, Does.StartWith(tuning.GetModule(kind).displayName.ToUpper()), kind.ToString());
            Assert.That(text.body, Does.Contain("<b><color=#222222>"), kind + ": the set notch is lit");
            Assert.That(text.body + text.footer, Does.Not.Contain("DPS"), kind + ": no DPS in the text");
            for (int i = 0; i < layout.devices.Count; i++)
                Assert.That(layout.devices[i].liveNotch, Is.EqualTo(before[i]), kind + ": live notches restored");
        }
    }

    [Test]
    public void ReverbReadsItsOwnNumbersAtEachNotch() {
        SynthPatch patch = new SynthPatch().WithModules(M(ModuleKind.Reverb));
        RackLayout layout = RackLayout.Build(patch, tuning);
        DeviceSlot slot = layout.devices[1];
        Vector2Int shown = DeviceReadout.Shown(slot, 0);
        Assert.That(shown.y - shown.x + 1, Is.EqualTo(DeviceReadout.ShownNotches), "the set notch and one either side");
        var expected = new List<string>();
        for (int n = shown.x; n <= shown.y; n++) {
            slot.SetLiveNotch(0, n);
            expected.Add(Mathf.RoundToInt(slot.Param(KnobIds.Mix, 0f) * 100f) + "%");
        }
        slot.ResetLive();
        string mix = DeviceReadout.Stops(expected, slot.BaseNotch(0) - shown.x, Colors);
        DeviceReadout.Text text = DeviceReadout.Describe(patch, tuning, layout, slot, 0, Colors);
        Assert.That(text.body, Does.StartWith(mix), "the share moved into the pool, notch by notch");
    }

    [Test]
    public void ReadoutsShowTheSetNotchAndOneEitherSide() {
        ModuleInstance delay = M(ModuleKind.Delay);
        SynthPatch patch = new SynthPatch().WithModules(delay);
        RackLayout layout = RackLayout.Build(patch, tuning);
        DeviceSlot slot = layout.devices[1];
        Vector2Int window = slot.Window(0);
        Assert.That(window.y - window.x + 1, Is.GreaterThan(DeviceReadout.ShownNotches), "a window wider than the readout");

        Assert.That(DeviceReadout.Shown(slot, 0), Is.EqualTo(new Vector2Int(slot.BaseNotch(0) - 1, slot.BaseNotch(0) + 1)));
        slot.SetNotch(0, window.x);
        Assert.That(DeviceReadout.Shown(slot, 0), Is.EqualTo(new Vector2Int(window.x, window.x + 2)), "at the window's end it stays inside");
        slot.SetNotch(0, window.y);
        Assert.That(DeviceReadout.Shown(slot, 0), Is.EqualTo(new Vector2Int(window.y - 2, window.y)));

        var none = new DeviceReadout.Colors();
        string body = System.Text.RegularExpressions.Regex.Replace(DeviceReadout.Describe(patch, tuning, layout, slot, 0, none).body, "<[^>]*>", "");
        foreach (string word in body.Split(' ')) {
            int stops = word.Split('/').Length;
            Assert.That(stops, Is.LessThanOrEqualTo(DeviceReadout.ShownNotches), word);
        }
    }

    [Test]
    public void AModuleInTheCaseLightsNoNotch() {
        DeviceReadout.Text text = DeviceReadout.DescribeSpare(new SynthPatch(), tuning, M(ModuleKind.Delay), Colors);
        Assert.That(text.body, Does.Contain("Echoes"));
        Assert.That(text.body, Does.Not.Contain("<b>"));
        Assert.That(text.footer, Is.Null.Or.Empty, "no DPS footer");
    }

    [Test]
    public void TheSynthShowsWhatItsKnobChangesWithoutDps() {
        SynthPatch patch = new SynthPatch { shape = EnvelopeShapeKind.Pluck };
        RackLayout layout = RackLayout.Build(patch, tuning);
        DeviceSlot synth = layout.Synth;
        int knob = synth.IndexOf(KnobIds.Attack);
        DeviceReadout.Text text = DeviceReadout.Describe(patch, tuning, layout, synth, knob, Colors);
        Assert.That(text.title, Does.Contain("Pluck"));
        Assert.That(text.body, Does.Not.Contain("DPS"));
        Assert.That(text.body, Does.Contain("burst"));
        Assert.That(text.body, Does.Contain("damage"), "attack changes the burst's damage");

        patch.noSynth = true;
        Assert.That(DeviceReadout.Describe(patch, tuning, layout, synth, knob, Colors).title, Is.EqualTo("NO SYNTH"));
    }

    [Test]
    public void StopsShowAValueThatNeverChangesOnce() {
        Assert.That(DeviceReadout.Stops(new[] { "1", "1", "1" }, 1, Colors), Is.EqualTo("<color=#333333>1</color>"));
        string mixed = DeviceReadout.Stops(new[] { "1", "2" }, 1, Colors);
        Assert.That(mixed, Is.EqualTo("<color=#111111>1</color><color=#111111>/</color><b><color=#222222>2</color></b>"));
    }

    [Test]
    public void ASharedUnitIsWrittenOnce() {
        var none = new DeviceReadout.Colors();
        Assert.That(DeviceReadout.Stops(new[] { "10%", "22%", "35%" }, 2, none), Is.EqualTo("10/22/<b>35</b>%"));
        Assert.That(DeviceReadout.Stops(new[] { "1.2 m", "1.7 m" }, -1, none), Is.EqualTo("1.2/1.7 m"));
        Assert.That(DeviceReadout.Stops(new[] { "-1", "+1" }, 0, none), Is.EqualTo("<b>-1</b>/+1"));
    }
}
