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
        BalanceTuning.UseSaved = false;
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
        foreach (var pool in Object.FindObjectsOfType<DamagePool>())
            Object.Destroy(pool.gameObject);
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
    public IEnumerator WithoutASynthNothingPlaysUntilOneGoesBackIn() {
        var dummy = Dummy(new Vector2(3f, 0f));
        var patch = new SynthPatch { shape = EnvelopeShapeKind.Pluck, waveform = Waveform.Sine };
        SynthUnit synth = SynthUnit.TakeFrom(patch);
        Equip(patch);

        yield return Hold(1f);
        yield return new WaitForSeconds(0.3f);
        Assert.That(notesFired, Is.EqualTo(0), "no synth, no notes");
        Assert.That(dummy.ComboHits, Is.EqualTo(0));

        synth.ApplyTo(weapon.Patch);
        weapon.RackChanged();
        yield return Hold(1f);
        yield return new WaitForSeconds(0.3f);
        Assert.That(notesFired, Is.GreaterThan(0));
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

        Equip(new SynthPatch { waveform = Waveform.Saw }.With(KnobIds.Detune, 90f));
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
    public IEnumerator NotesStopAtTheFirstTargetWhateverTheWaveform() {
        var front = Dummy(new Vector2(3f, 0f));
        var back = Dummy(new Vector2(4.6f, 0f));

        Equip(new SynthPatch { waveform = Waveform.Sine });
        yield return Hold(0.05f);
        yield return new WaitForSeconds(0.6f);
        Assert.That(front.ComboHits, Is.EqualTo(1));
        Assert.That(back.ComboHits, Is.EqualTo(0));

        front.ResetStats();
        back.ResetStats();
        Equip(new SynthPatch { waveform = Waveform.Saw });
        yield return Hold(0.05f);
        yield return new WaitForSeconds(0.6f);
        Assert.That(front.ComboHits, Is.EqualTo(1));
        Assert.That(back.ComboHits, Is.EqualTo(0));
    }

    ModuleInstance Module(ModuleKind kind) {
        return ModuleInstance.Create(weapon.Tuning.GetModule(kind));
    }

    [UnityTest]
    public IEnumerator DelayModuleFiresEchoesAfterEachNote() {
        Equip(new SynthPatch().WithModules(Module(ModuleKind.Delay)));

        // Ask the model how many echoes one full-level note makes with this delay
        var expected = new List<HitSpec> { new HitSpec { damageAtFullLevel = 1f, level = 1f } };
        SignalChain.Process(expected, weapon.Layout, weapon.Tuning);
        int repeats = expected.Count - 1;
        Assert.That(repeats, Is.GreaterThan(0));

        yield return Hold(0.05f);
        yield return new WaitForSeconds(0.9f);

        Assert.That(notesFired, Is.EqualTo(1 + repeats));
        Assert.That(echoesFired, Is.EqualTo(repeats));
    }

    [UnityTest]
    public IEnumerator ChorusFansEachNoteAcrossTheAim() {
        Equip(new SynthPatch().WithModules(Module(ModuleKind.Chorus)));
        var directions = new List<Vector2>();
        weapon.Fired += (hit, note) => directions.Add(note.transform.position - weapon.transform.position);

        yield return Hold(0.05f);
        yield return null;

        int voices = Mathf.RoundToInt(weapon.Layout.devices[1].Param(KnobIds.Voices, 0f));
        Assert.That(voices, Is.GreaterThanOrEqualTo(2));
        Assert.That(directions.Count, Is.EqualTo(voices), "one note per chorus voice");
        Assert.That(Vector2.Angle(directions[0], directions[1]), Is.GreaterThan(5f));
    }

    [UnityTest]
    public IEnumerator LfoInTheRackMakesSuccessiveNotesDiffer() {
        // Pad stream through LFO -> Filter: the cutoff sweeps, so harshness and range sweep too
        var patch = new SynthPatch { shape = EnvelopeShapeKind.Pad, waveform = Waveform.Saw }
            .WithModules(Module(ModuleKind.Lfo), Module(ModuleKind.Filter));
        Equip(patch);
        var ranges = new HashSet<float>();
        weapon.Fired += (hit, note) => ranges.Add(Mathf.Round(note.Config.range * 100f));

        yield return Hold(1.2f);

        Assert.That(ranges.Count, Is.GreaterThan(3));
    }

    [UnityTest]
    public IEnumerator ReverbLeavesAPoolThatKeepsDamaging() {
        var dummy = Dummy(new Vector2(3f, 0f));
        Equip(new SynthPatch().WithModules(Module(ModuleKind.Reverb)));

        yield return Hold(0.05f);
        yield return new WaitForSeconds(0.3f);
        Assert.That(DamagePool.Active.Count, Is.EqualTo(1));
        float afterHit = dummy.ComboDamage;

        yield return new WaitForSeconds(0.6f);
        Assert.That(dummy.ComboDamage, Is.GreaterThan(afterHit));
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
    public IEnumerator ModWheelMovesItsKnobOnlyWhileSpecialIsHeld() {
        var lfo = ModuleInstance.Create(weapon.Tuning.GetModule(ModuleKind.Lfo), Rarity.Common, weapon.Tuning);
        Equip(new SynthPatch { waveform = Waveform.Saw }.WithWheel(lfo, KnobIds.Detune));
        DeviceSlot synth = weapon.Layout.Synth;
        int detune = synth.IndexOf(KnobIds.Detune);
        float rest = synth.liveNotch[detune];

        for (int i = 0; i < 20; i++)
            yield return null;
        Assert.That(synth.liveNotch[detune], Is.EqualTo(rest), "nothing moves until RMB");

        weapon.SpecialHeld = true;
        bool moved = false;
        // Batchmode frames can be very short: wait on game time, not a frame count
        float until = Time.time + 0.4f;
        while (Time.time < until) {
            yield return null;
            moved |= weapon.Layout.Synth.liveNotch[detune] != rest;
        }
        weapon.SpecialHeld = false;
        yield return null;
        yield return null;
        Assert.That(moved, Is.True);
        Assert.That(weapon.Layout.Synth.liveNotch[detune], Is.EqualTo(rest));
    }

    [UnityTest]
    public IEnumerator SubOscillatorFiresAHeavierShotUnderEachNote() {
        Equip(new SynthPatch { shape = EnvelopeShapeKind.Pluck, subOsc = true });
        var subs = new List<HitSpec>();
        weapon.Fired += (hit, note) => { if (hit.isSub) subs.Add(hit); };
        yield return Hold(0.05f);
        yield return new WaitForSeconds(0.2f);
        Assert.That(subs.Count, Is.GreaterThanOrEqualTo(1));
        Assert.That(subs[0].level, Is.LessThan(0.5f));
    }
}
