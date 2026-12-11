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
}
