using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// The weapon's notes follow the music's melody (MusicConductor on a hand-set clock)
public class MelodyWeaponTests
{
    readonly List<Object> spawned = new List<Object>();
    EnvelopeWeapon weapon;
    MusicConductor music;
    readonly List<float> firedHz = new List<float>();

    static MelodyNote N(float startMs, int note) {
        return new MelodyNote { startMs = startMs, durationMs = 200f, midiNote = note };
    }

    [SetUp]
    public void SetUp() {
        SynthAudio.Muted = true;
        BalanceTuning.UseSaved = false;
        var player = new GameObject("Test Player");
        spawned.Add(player);
        weapon = player.AddComponent<EnvelopeWeapon>();
        weapon.AimDirection = Vector2.right;
        // The arpeggio tests below; aim sweep and quantize have their own
        weapon.AimSweep = false;
        firedHz.Clear();
        weapon.Fired += (hit, note) => firedHz.Add(weapon.CurrentVoice.pitchHz);
        // Pad: every press starts a note at once and holding sustains it
        weapon.ApplyPatch(new SynthPatch { shape = EnvelopeShapeKind.Pad, waveform = Waveform.Sine });
    }

    [TearDown]
    public void TearDown() {
        foreach (var o in spawned) {
            if (o != null) Object.Destroy(o);
        }
        spawned.Clear();
        foreach (var note in Object.FindObjectsOfType<NoteProjectile>())
            Object.Destroy(note.gameObject);
        if (DamageNumbers.Instance != null)
            Object.Destroy(DamageNumbers.Instance.gameObject);
        SynthAudio.Muted = false;
        EnemyBeat.Quantize = NoteValue.Off;
    }

    // A4 at 0 ms, C5-E5-G5 chord at 1000 ms, B4 at 2000 ms
    void StartMusic(double atMs) {
        var track = MelodyTrack.Create(new[] { N(0, 69), N(1000, 72), N(1000, 76), N(1000, 79), N(2000, 71) }, 4000f);
        spawned.Add(track);
        var go = new GameObject("Test Music");
        spawned.Add(go);
        music = go.AddComponent<MusicConductor>();
        music.Play(track);
        music.SetManualTime(atMs);
    }

    IEnumerator Tap() {
        weapon.Gate = true;
        yield return null;
        yield return null;
        weapon.Gate = false;
        yield return null;
        yield return null;
    }

    static float Hz(int midiNote) => MelodyTrack.MidiToHz(midiNote);

    [UnityTest]
    public IEnumerator WithoutMusicThePatchPitchPlays() {
        yield return Tap();
        Assert.That(weapon.MelodyHz, Is.EqualTo(0f));
        Assert.That(weapon.CurrentVoice.pitchHz, Is.EqualTo(weapon.Stats.Voice.pitchHz));
    }

    [UnityTest]
    public IEnumerator EachPressPlaysTheMelodysCurrentNote() {
        StartMusic(100);
        yield return Tap();
        Assert.That(weapon.CurrentVoice.pitchHz, Is.EqualTo(Hz(69)).Within(0.01f));

        music.SetManualTime(2100);
        yield return Tap();
        Assert.That(weapon.CurrentVoice.pitchHz, Is.EqualTo(Hz(71)).Within(0.01f));
    }

    [UnityTest]
    public IEnumerator PressesDuringAChordStepThroughItsNotes() {
        StartMusic(1200);
        var played = new List<float>();
        for (int i = 0; i < 4; i++) {
            yield return Tap();
            played.Add(weapon.MelodyHz);
        }
        Assert.That(played, Is.EqualTo(new[] { Hz(72), Hz(76), Hz(79), Hz(72) }).Within(0.01f));
    }

    [UnityTest]
    public IEnumerator APressJustBeforeANotePlaysThatNote() {
        // 30 ms early, inside the default 50 ms lookahead
        StartMusic(1970);
        yield return Tap();
        Assert.That(weapon.MelodyHz, Is.EqualTo(Hz(71)).Within(0.01f));
    }

    [UnityTest]
    public IEnumerator AHeldNoteFollowsTheMelodyAndItsShotsCarryThePitch() {
        StartMusic(100);
        weapon.Gate = true;
        yield return new WaitForSeconds(0.4f);
        Assert.That(weapon.MelodyHz, Is.EqualTo(Hz(69)).Within(0.01f));
        Assert.That(firedHz.Count, Is.GreaterThan(0), "test assumes the Pad streams while held");
        Assert.That(firedHz, Is.All.EqualTo(Hz(69)).Within(0.01f));

        music.SetManualTime(1100);
        firedHz.Clear();
        yield return new WaitForSeconds(0.4f);
        Assert.That(weapon.MelodyHz, Is.EqualTo(Hz(72)).Within(0.01f), "moved to the chord's first note, without stepping further");
        Assert.That(firedHz, Is.All.EqualTo(Hz(72)).Within(0.01f));
        weapon.Gate = false;
        yield return null;
        yield return null;

        // The next press continues through the chord
        yield return Tap();
        Assert.That(weapon.MelodyHz, Is.EqualTo(Hz(76)).Within(0.01f));
    }

    [UnityTest]
    public IEnumerator TheOctaveKnobShiftsTheMelodyByWholeOctaves() {
        StartMusic(100);
        weapon.ApplyPatch(new SynthPatch { shape = EnvelopeShapeKind.Pad }.With(KnobIds.Octave, 1f));
        yield return Tap();
        Assert.That(weapon.CurrentVoice.pitchHz, Is.EqualTo(Hz(81)).Within(0.01f), "A4 played an octave up is A5");

        weapon.ApplyPatch(new SynthPatch { shape = EnvelopeShapeKind.Pad }.With(KnobIds.Octave, -2f));
        yield return Tap();
        Assert.That(weapon.CurrentVoice.pitchHz, Is.EqualTo(Hz(45)).Within(0.01f));
    }

    [UnityTest]
    public IEnumerator TheInternalClockRunsAndLoopsWithoutABackingTrack() {
        var track = MelodyTrack.Create(new[] { N(0, 69) }, 300f);
        spawned.Add(track);
        var go = new GameObject("Test Music");
        spawned.Add(go);
        music = go.AddComponent<MusicConductor>();
        music.Play(track);

        yield return new WaitForSeconds(0.2f);
        Assert.That(music.TimeMs, Is.InRange(120.0, 299.0));
        Assert.That(music.ClockSource, Is.EqualTo(MusicConductor.Clock.Internal));
        yield return new WaitForSeconds(0.2f);
        Assert.That(music.TimeMs, Is.LessThan(250.0), "wrapped at the loop point");
    }

    [UnityTest]
    public IEnumerator HoldingSpecialRunsTheChordBackwards() {
        StartMusic(1100);
        weapon.SpecialHeld = true;
        var heard = new List<float>();
        for (int i = 0; i < 3; i++) {
            yield return Tap();
            heard.Add(weapon.CurrentVoice.pitchHz);
        }
        weapon.SpecialHeld = false;
        yield return Tap();
        heard.Add(weapon.CurrentVoice.pitchHz);

        Assert.That(heard[0], Is.EqualTo(Hz(79)).Within(0.01f), "a fresh chord starts at its last note");
        Assert.That(heard[1], Is.EqualTo(Hz(76)).Within(0.01f));
        Assert.That(heard[2], Is.EqualTo(Hz(72)).Within(0.01f));
        Assert.That(heard[3], Is.EqualTo(Hz(76)).Within(0.01f), "letting go steps forward again from the last note");
    }

    // ---------------------------------------------------------------- aim sweep

    // Turns the aim by `degrees` on screen (positive = clockwise) over a few frames
    IEnumerator TurnAim(float degrees) {
        Vector2 screen = View.GroundToScreen(weapon.AimDirection);
        float start = Mathf.Atan2(screen.y, screen.x) * Mathf.Rad2Deg;
        for (int i = 1; i <= 4; i++) {
            float a = (start - degrees * i / 4f) * Mathf.Deg2Rad;
            Vector2 s = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            weapon.AimDirection = View.ScreenRight2D * s.x + View.ScreenUp2D * s.y;
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator AimSweepClimbsClockwiseFallsAnticlockwiseAndHoldsStill() {
        weapon.AimSweep = true;
        StartMusic(1100);   // the C5-E5-G5 chord
        yield return Tap();
        Assert.That(weapon.MelodyHz, Is.EqualTo(Hz(72)).Within(0.01f), "the first note is the melody's own");

        yield return TurnAim(weapon.Tuning.aimSweepStepDegrees);
        yield return Tap();
        Assert.That(weapon.MelodyHz, Is.EqualTo(Hz(76)).Within(0.01f), "one step clockwise: up to E5");

        yield return Tap();
        Assert.That(weapon.MelodyHz, Is.EqualTo(Hz(76)).Within(0.01f), "aim held still: the same note");

        yield return TurnAim(-weapon.Tuning.aimSweepStepDegrees * 2f);
        yield return Tap();
        Assert.That(weapon.MelodyHz, Is.LessThan(Hz(76)), "anticlockwise falls");
    }

    [UnityTest]
    public IEnumerator WithAimSweepRmbNoLongerReversesTheChord() {
        weapon.AimSweep = true;
        StartMusic(1100);
        weapon.SpecialHeld = true;
        Assert.That(weapon.ArpeggioReversed, Is.False);
        yield return Tap();
        Assert.That(weapon.MelodyHz, Is.EqualTo(Hz(72)).Within(0.01f));
        weapon.SpecialHeld = false;
    }

    // ---------------------------------------------------------------- quantize

    // 120 BPM: a quarter note is 500 ms
    void StartGridMusic(double atMs) {
        var track = MelodyTrack.Create(new[] { N(0, 69) }, 4000f);
        track.bpm = 120f;
        spawned.Add(track);
        var go = new GameObject("Test Music");
        spawned.Add(go);
        music = go.AddComponent<MusicConductor>();
        music.Play(track);
        music.SetManualTime(atMs);
    }

    [UnityTest]
    public IEnumerator QuantizedPressesWaitForTheLineAndPlayTogether() {
        weapon.Quantize = NoteValue.N4;
        StartGridMusic(200);
        int notes = weapon.Runner.NoteCount;
        // Two taps between lines
        yield return Tap();
        yield return Tap();
        Assert.That(weapon.Runner.NoteCount, Is.EqualTo(notes), "nothing plays before the line");
        Assert.That(weapon.NoteQueued, Is.True);

        music.SetManualTime(505);
        yield return null;
        yield return null;
        Assert.That(weapon.Runner.NoteCount, Is.EqualTo(notes + 1), "both presses play as one note on the line");
        Assert.That(weapon.NoteQueued, Is.False);
    }

    [UnityTest]
    public IEnumerator APressJustAfterALinePlaysAtOnce() {
        weapon.Quantize = NoteValue.N4;
        StartGridMusic(510);
        int notes = weapon.Runner.NoteCount;
        yield return null;
        weapon.Gate = true;
        yield return null;
        yield return null;
        Assert.That(weapon.Runner.NoteCount, Is.EqualTo(notes + 1));
        weapon.Gate = false;
    }

    [UnityTest]
    public IEnumerator AQuantizedReleaseWaitsForTheNextLine() {
        weapon.Quantize = NoteValue.N4;
        StartGridMusic(505);
        yield return null;
        weapon.Gate = true;
        yield return null;
        yield return null;
        Assert.That(weapon.QuantizedGate, Is.True);
        music.SetManualTime(700);
        weapon.Gate = false;
        yield return null;
        yield return null;
        Assert.That(weapon.QuantizedGate, Is.True, "the note holds until the line");
        music.SetManualTime(1002);
        yield return null;
        yield return null;
        Assert.That(weapon.QuantizedGate, Is.False);
    }

    [UnityTest]
    public IEnumerator QuantizeOffPlaysAtOnce() {
        StartGridMusic(200);
        int notes = weapon.Runner.NoteCount;
        yield return Tap();
        Assert.That(weapon.Runner.NoteCount, Is.EqualTo(notes + 1));
    }

    [UnityTest]
    public IEnumerator EnemyAttacksAreFittedToLandOnTheGrid() {
        StartGridMusic(100);
        yield return null;
        Assert.That(EnemyBeat.Fit(0.3f), Is.EqualTo(0.3f), "off: unchanged");
        EnemyBeat.Quantize = NoteValue.N4;
        // 0.3 s from 100 ms: the first line at least 0.24 s away is 500 ms
        Assert.That(EnemyBeat.Fit(0.3f), Is.EqualTo(0.4f).Within(0.001f));
        // 1.05 s from 100 ms: 840 ms at the earliest, so the line at 1000 ms
        Assert.That(EnemyBeat.Fit(1.05f), Is.EqualTo(0.9f).Within(0.001f));
        music.Stop();
        Assert.That(EnemyBeat.Fit(0.3f), Is.EqualTo(0.3f), "no music: unchanged");
    }
}
