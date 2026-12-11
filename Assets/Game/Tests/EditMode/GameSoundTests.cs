using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// Enemy notes avoid the harmony (OutsideChord), the sample sheets are cut on their grid
// (SheetCutter), and the imported sound bank has every sheet over the expected range
public class GameSoundTests
{
    static int Pc(int midi) => ((midi % 12) + 12) % 12;

    static MelodyNote N(float startMs, int note) {
        return new MelodyNote { startMs = startMs, durationMs = 200f, midiNote = note };
    }

    [Test]
    public void ADChordLeavesTheOtherNotesOfDMajor() {
        int chord = OutsideChord.MaskOf(new[] { 50, 54, 57 });   // D3 F#3 A3
        int allowed = OutsideChord.Allowed(OutsideChord.DMajor, chord);
        Assert.That(allowed, Is.EqualTo(OutsideChord.MaskOf(new[] { 64, 67, 71, 73 })), "E G B C#");
    }

    [Test]
    public void PicksNeverHitTheChordInAnyOctave() {
        int chord = OutsideChord.MaskOf(new[] { 43, 59, 61 });   // G2 B3 C#4
        int allowed = OutsideChord.Allowed(OutsideChord.DMajor, chord);
        for (int octave = 1; octave <= 6; octave++) {
            for (int i = 0; i < 50; i++) {
                int midi = OutsideChord.Pick(allowed, octave, 36, 72, -1, i / 50f);
                Assert.That(OutsideChord.Has(chord, midi), Is.False, MelodyTrack.NoteName(midi) + " is in the chord");
                Assert.That(OutsideChord.Has(OutsideChord.DMajor, midi), Is.True, MelodyTrack.NoteName(midi) + " is outside D major");
                Assert.That(midi, Is.InRange(36, 72));
            }
        }
    }

    [Test]
    public void APickLandsInItsOctaveWhenTheSheetHasIt() {
        int allowed = OutsideChord.MaskOf(new[] { 64 });   // E only
        Assert.That(OutsideChord.Pick(allowed, 4, 36, 90, -1, 0.5f), Is.EqualTo(64));
        Assert.That(OutsideChord.Pick(allowed, 2, 36, 90, -1, 0.5f), Is.EqualTo(40));
        // Below the sheet: up by octaves into it; above: down
        Assert.That(OutsideChord.Pick(allowed, 1, 48, 90, -1, 0.5f), Is.EqualTo(52));
        Assert.That(OutsideChord.Pick(allowed, 6, 36, 64, -1, 0.5f), Is.EqualTo(64));
    }

    [Test]
    public void ThePreviousNoteIsAvoidedWhenThereIsAChoice() {
        int allowed = OutsideChord.MaskOf(new[] { 64, 67 });
        for (int i = 0; i < 20; i++)
            Assert.That(Pc(OutsideChord.Pick(allowed, 4, 0, 127, 64, i / 20f)), Is.EqualTo(7));
        // The only choice is still played
        Assert.That(Pc(OutsideChord.Pick(OutsideChord.MaskOf(new[] { 64 }), 4, 0, 127, 64, 0.3f)), Is.EqualTo(4));
    }

    [Test]
    public void AChordCoveringTheScaleFallsBackToNotesOutsideIt() {
        int scale = OutsideChord.MaskOf(new[] { 60, 64, 67 });
        int allowed = OutsideChord.Allowed(scale, scale);
        Assert.That(allowed & scale, Is.EqualTo(0));
        Assert.That(allowed, Is.Not.EqualTo(0));
    }

    [Test]
    public void TheChordIsTheGroupSoundingNow() {
        var track = MelodyTrack.Create(new[] { N(0, 62), N(0, 66), N(1000, 67), N(1000, 71) }, 2000f);
        Assert.That(OutsideChord.ChordAt(track, 500), Is.EqualTo(OutsideChord.MaskOf(new[] { 62, 66 })));
        Assert.That(OutsideChord.ChordAt(track, 1500), Is.EqualTo(OutsideChord.MaskOf(new[] { 67, 71 })));
        // A looping track wraps
        Assert.That(OutsideChord.ChordAt(track, 2500), Is.EqualTo(OutsideChord.MaskOf(new[] { 62, 66 })));
        Object.DestroyImmediate(track);
    }

    [Test]
    public void DestsScaleIsDMajor() {
        var dest = AssetDatabase.LoadAssetAtPath<MelodyTrack>("Assets/Game/Data/Music/Dest.mid");
        Assert.That(dest, Is.Not.Null);
        Assert.That(OutsideChord.ScaleOf(dest), Is.EqualTo(OutsideChord.DMajor));
    }

    // Three slots of a sine at different levels; the last is silent
    static float[] TestSheet(int rate, double slot, out int channels) {
        channels = 2;
        int frames = (int)(rate * slot * 3);
        var samples = new float[frames * channels];
        float[] levels = { 0.1f, 0.4f, 0f };
        for (int s = 0; s < 3; s++) {
            int a = (int)(s * slot * rate) + rate / 20;   // the note starts 50 ms in
            int b = a + rate / 2;
            for (int f = a; f < b; f++) {
                float v = levels[s] * Mathf.Sin(2f * Mathf.PI * 220f * f / rate);
                samples[f * 2] = samples[f * 2 + 1] = v;
            }
        }
        return samples;
    }

    [Test]
    public void SlotsAreHalfAMeasureAt70Bpm() {
        Assert.That(SheetCutter.SlotSeconds(70f, 2f), Is.EqualTo(60.0 / 70.0 * 2.0).Within(1e-9));
    }

    [Test]
    public void TheCutterFindsEachNoteAndSkipsEmptySlots() {
        const int rate = 8000;
        double slot = SheetCutter.SlotSeconds(70f, 2f);
        float[] samples = TestSheet(rate, slot, out int channels);
        List<SheetCutter.Cut> cuts = SheetCutter.Find(samples, channels, rate, slot);
        Assert.That(cuts.Count, Is.EqualTo(2));
        Assert.That(cuts[1].slot, Is.EqualTo(1));
        Assert.That(cuts[0].from / (float)rate, Is.EqualTo(0.05f).Within(0.01f), "cut at the note's start");
        Assert.That((cuts[0].to - cuts[0].from) / (float)rate, Is.EqualTo(0.5f).Within(0.05f), "and at its end");

        float[] packed = SheetCutter.Pack(samples, channels, rate, cuts, 40, 0.5f, 12f, out NoteSlice[] slices);
        Assert.That(slices[0].midi, Is.EqualTo(40));
        Assert.That(slices[1].midi, Is.EqualTo(41));
        for (int i = 0; i < 2; i++) {
            int a = (int)(slices[i].start * rate), b = a + (int)(slices[i].length * rate);
            float peak = 0f;
            for (int f = a; f < b; f++)
                peak = Mathf.Max(peak, Mathf.Abs(packed[f * channels]));
            Assert.That(peak, Is.EqualTo(0.5f).Within(0.02f), "note " + i + " levelled");
        }
    }

    [Test]
    public void AMissingNoteFallsBackToTheSamePitchClass() {
        var sheet = new SampleSheet { clip = AudioClip.Create("t", 10, 1, 8000, false), notes = new[] {
            new NoteSlice { midi = 48 }, new NoteSlice { midi = 50 }, new NoteSlice { midi = 60 } } };
        Assert.That(sheet.TryGet(72, out NoteSlice slice), Is.True);
        Assert.That(slice.midi, Is.EqualTo(60));
        Assert.That(sheet.TryGet(51, out slice), Is.True);
        Assert.That(slice.midi, Is.EqualTo(50), "no other E-flat: the nearest note");
        Object.DestroyImmediate(sheet.clip);
    }

    [Test]
    public void TheSoundBankHasEverySheet() {
        SoundBank bank = AssetDatabase.LoadAssetAtPath<SoundBank>("Assets/Game/Resources/SynthGame/SoundBank.asset");
        Assert.That(bank, Is.Not.Null, "run SynthGame > Audio > Import Game Sounds");
        void Check(SampleSheet sheet, string name, int lowest, int count) {
            Assert.That(sheet.clip, Is.Not.Null, name);
            Assert.That(sheet.notes.Length, Is.EqualTo(count), name);
            Assert.That(sheet.Lowest, Is.EqualTo(lowest), name);
            for (int i = 1; i < sheet.notes.Length; i++)
                Assert.That(sheet.notes[i].midi, Is.EqualTo(sheet.notes[i - 1].midi + 1), name + " is chromatic");
            foreach (NoteSlice n in sheet.notes)
                Assert.That(n.start + n.length, Is.LessThanOrEqualTo(sheet.clip.length + 0.001f), name);
        }
        Check(bank.cornet, "cornet", 52, 35);
        Check(bank.nyatiti, "nyatiti", 48, 43);
        Check(bank.bassoon, "bassoon", 36, 37);
        Check(bank.sousaphoneShort, "sousaphone short", 36, 29);
        Check(bank.sousaphoneLong, "sousaphone long", 36, 29);
        Assert.That(bank.nyatitiBuzz.Length, Is.EqualTo(2));
        Assert.That(bank.playerHurt, Is.Not.Null);
        Assert.That(bank.ambience, Is.Not.Null);
    }
}
