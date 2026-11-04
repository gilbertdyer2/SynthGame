using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class SynthWeaponPlayTests
{
    readonly List<GameObject> spawned = new List<GameObject>();
    EnvelopeWeapon weapon;
    int notesFired;
    int echoesFired;

    [SetUp]
    public void SetUp() {
        SynthAudio.Muted = true;
        var player = Track(new GameObject("Test Player"));
        weapon = player.AddComponent<EnvelopeWeapon>();
        weapon.AimDirection = Vector2.right;
        weapon.Fired += (hit, note) => {
            notesFired++;
            if (hit.isEcho) echoesFired++;
        };
        notesFired = 0;
        echoesFired = 0;
    }

    [TearDown]
    public void TearDown() {
        foreach (var go in spawned) {
            if (go != null) Object.Destroy(go);
        }
        spawned.Clear();
        foreach (var note in Object.FindObjectsOfType<NoteProjectile>())
            Object.Destroy(note.gameObject);
        if (DamageNumbers.Instance != null)
            Object.Destroy(DamageNumbers.Instance.gameObject);
        SynthAudio.Muted = false;
    }

    GameObject Track(GameObject go) {
        spawned.Add(go);
        return go;
    }

    TrainingDummy Dummy(Vector2 position) {
        var go = Track(new GameObject("Test Dummy"));
        go.transform.position = position;
        go.AddComponent<BoxCollider2D>().size = new Vector2(1f, 1.4f);
        return go.AddComponent<TrainingDummy>();
    }

    void Equip(SynthPatch patch) {
        weapon.ApplyPatch(patch);
    }

    IEnumerator Hold(float seconds) {
        weapon.Gate = true;
        yield return new WaitForSeconds(seconds);
        weapon.Gate = false;
    }

    [UnityTest]
    public IEnumerator HeldPluckHitsTheDummyAndShowsDamageNumbers() {
        var dummy = Dummy(new Vector2(3f, 0f));
        Equip(new SynthPatch { shape = EnvelopeShapeKind.Pluck, waveform = Waveform.Sine });

        yield return Hold(1f);
        yield return new WaitForSeconds(0.3f);

        Assert.That(dummy.ComboHits, Is.GreaterThanOrEqualTo(3));
        Assert.That(dummy.ComboDamage, Is.GreaterThan(30f));
        Assert.That(DamageNumbers.Instance.ActiveCount, Is.GreaterThan(0));
    }

    [UnityTest]
    public IEnumerator SwellChargedShotLandsAsOneBigHit() {
        var dummy = Dummy(new Vector2(3f, 0f));
        Equip(new SynthPatch { shape = EnvelopeShapeKind.Swell, waveform = Waveform.Sine });

        yield return Hold(1f);
        yield return new WaitForSeconds(0.4f);

        float fullShot = weapon.Tuning.GetShape(EnvelopeShapeKind.Swell).releaseShotDamage;
        Assert.That(dummy.ComboHits, Is.EqualTo(1));
        Assert.That(dummy.ComboDamage, Is.GreaterThanOrEqualTo(fullShot * 0.99f));
    }

    [UnityTest]
    public IEnumerator HarshNotesFallShortWherePureNotesReach() {
        var dummy = Dummy(new Vector2(8f, 0f));

        Equip(new SynthPatch { waveform = Waveform.Saw, detune = DetuneNotch.Clash });
        Assert.That(weapon.Stats.Range + weapon.MuzzleOffset, Is.LessThan(7f), "test assumes harsh range stops short of the dummy");
        yield return Hold(0.6f);
        yield return new WaitForSeconds(0.8f);
        Assert.That(dummy.ComboHits, Is.EqualTo(0));

        Equip(new SynthPatch { waveform = Waveform.Sine });
        yield return Hold(0.6f);
        yield return new WaitForSeconds(0.8f);
        Assert.That(dummy.ComboHits, Is.GreaterThan(0));
    }

    [UnityTest]
    public IEnumerator PureNotesPierceOneTargetHarshNotesStop() {
        var front = Dummy(new Vector2(3f, 0f));
        var back = Dummy(new Vector2(4.6f, 0f));

        Equip(new SynthPatch { waveform = Waveform.Sine });
        yield return Hold(0.05f);
        yield return new WaitForSeconds(0.6f);
        Assert.That(front.ComboHits, Is.EqualTo(1));
        Assert.That(back.ComboHits, Is.EqualTo(1));

        front.ResetStats();
        back.ResetStats();
        Equip(new SynthPatch { waveform = Waveform.Saw });
        yield return Hold(0.05f);
        yield return new WaitForSeconds(0.6f);
        Assert.That(front.ComboHits, Is.EqualTo(1));
        Assert.That(back.ComboHits, Is.EqualTo(0));
    }

    [UnityTest]
    public IEnumerator DelayModuleFiresEchoesAfterEachNote() {
        Equip(new SynthPatch { chain = new[] { SignalModule.Delay, SignalModule.None } });

        yield return Hold(0.05f);
        yield return new WaitForSeconds(0.6f);

        int repeats = weapon.Tuning.delayRepeats;
        Assert.That(notesFired, Is.EqualTo(1 + repeats));
        Assert.That(echoesFired, Is.EqualTo(repeats));
    }

    [UnityTest]
    public IEnumerator SwitchingShapeMidNoteDoesNotLeaveTheWeaponStuck() {
        Equip(new SynthPatch { shape = EnvelopeShapeKind.Pad });
        weapon.Gate = true;
        yield return new WaitForSeconds(0.7f);
        Assert.That(weapon.Runner.Stage, Is.EqualTo(EnvelopeStage.Sustain));

        // Pluck has no sustain stage; the held note must not carry over
        Equip(new SynthPatch { shape = EnvelopeShapeKind.Pluck });
        int before = notesFired;
        yield return new WaitForSeconds(0.6f);
        weapon.Gate = false;
        Assert.That(notesFired - before, Is.GreaterThanOrEqualTo(2));
    }

    [UnityTest]
    public IEnumerator VibratoModWobblesNotesOnlyWhileSpecialIsHeld() {
        Equip(new SynthPatch { modSlot = ModTarget.Vibrato });
        var wobbles = new List<float>();
        weapon.Fired += (hit, note) => wobbles.Add(note.Config.wobbleAmplitude);

        yield return Hold(0.05f);
        yield return new WaitForSeconds(0.3f);
        weapon.SpecialHeld = true;
        yield return Hold(0.05f);
        weapon.SpecialHeld = false;
        yield return null;

        Assert.That(wobbles.Count, Is.EqualTo(2));
        Assert.That(wobbles[0], Is.EqualTo(0f));
        Assert.That(wobbles[1], Is.GreaterThan(0f));
    }
}
