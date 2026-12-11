using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// The weapon under the Signal Stages rules: signals spawn in the world, hooks fire, voices cap
public class SignalStageWeaponTests
{
    readonly List<GameObject> spawned = new List<GameObject>();
    EnvelopeWeapon weapon;
    SynthTuning tuning;

    [SetUp]
    public void SetUp() {
        SynthAudio.Muted = true;
        BalanceTuning.UseSaved = false;
        tuning = ScriptableObject.CreateInstance<SynthTuning>();
        var player = Track(new GameObject("Test Player"));
        weapon = player.AddComponent<EnvelopeWeapon>();
        weapon.SetTuning(tuning);
        weapon.SignalStages = true;
        weapon.AimDirection = Vector2.right;
    }

    [TearDown]
    public void TearDown() {
        foreach (var go in spawned) {
            if (go != null) Object.Destroy(go);
        }
        spawned.Clear();
        foreach (var note in Object.FindObjectsOfType<NoteProjectile>())
            Object.Destroy(note.gameObject);
        foreach (var pool in Object.FindObjectsOfType<SignalPool>())
            Object.Destroy(pool.gameObject);
        foreach (var echo in Object.FindObjectsOfType<SignalEcho>())
            Object.Destroy(echo.gameObject);
        if (DamageNumbers.Instance != null)
            Object.Destroy(DamageNumbers.Instance.gameObject);
        Object.Destroy(tuning);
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

    void Equip(params ModuleKind[] kinds) {
        var patch = new SynthPatch { shape = EnvelopeShapeKind.Pluck, waveform = Waveform.Sine };
        patch.rack.capacity = tuning.stageSlots;
        foreach (var kind in kinds)
            patch.WithModules(ModuleInstance.Create(tuning.GetModule(kind)));
        weapon.ApplyPatch(patch);
        Assert.That(weapon.Patch.rack.modules.Count, Is.EqualTo(kinds.Length));
    }

    IEnumerator Hold(float seconds) {
        weapon.Gate = true;
        yield return new WaitForSeconds(seconds);
        weapon.Gate = false;
    }

    [UnityTest]
    public IEnumerator TheStageRulesHoldFiveModules() {
        Equip(ModuleKind.Filter, ModuleKind.Distortion, ModuleKind.Chorus, ModuleKind.Reverb, ModuleKind.Delay);
        Assert.That(weapon.Patch.rack.Capacity, Is.EqualTo(5));

        weapon.SignalStages = false;
        Assert.That(weapon.Patch.rack.modules.Count, Is.EqualTo(Rack.MaxModules), "going back to the classic rack stashes the extras");
        Assert.That(weapon.Inventory.Count, Is.GreaterThanOrEqualTo(2));
        yield return null;
    }

    [UnityTest]
    public IEnumerator ReverbSpawnsAPoolWhereTheNoteHits() {
        var dummy = Dummy(new Vector2(3f, 0f));
        Equip(ModuleKind.Reverb);

        yield return Hold(0.4f);
        yield return new WaitForSeconds(0.3f);

        var pools = Object.FindObjectsOfType<SignalPool>();
        Assert.That(pools.Length, Is.GreaterThan(0));
        Assert.That(Vector2.Distance(pools[0].Position, dummy.transform.position), Is.LessThan(1.5f));
        Assert.That(pools[0].Spec.depth, Is.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator GateMakesReverbFireWhereTheNoteEnds() {
        Equip(ModuleKind.Gate, ModuleKind.Reverb);

        yield return Hold(0.15f);
        yield return new WaitForSeconds(1.2f);

        var pools = Object.FindObjectsOfType<SignalPool>();
        Assert.That(pools.Length, Is.GreaterThan(0), "with nothing to hit, the note's end still makes a pool");
        Assert.That(pools[0].Position.x, Is.GreaterThan(3f), "at the end of the note's flight");
    }

    [UnityTest]
    public IEnumerator DelayEchoesHitTheTargetAgain() {
        var dummy = Dummy(new Vector2(3f, 0f));
        Equip(ModuleKind.Delay);

        yield return Hold(0.15f);
        yield return new WaitForSeconds(1.2f);

        Assert.That(dummy.ComboHits, Is.GreaterThanOrEqualTo(3), "the note plus its echoes");
    }

    [UnityTest]
    public IEnumerator TheVoiceBudgetCutsTheOldestSignals() {
        tuning.stageVoices = 6;
        Dummy(new Vector2(3f, 0f));
        Dummy(new Vector2(3.5f, 1.2f));
        Dummy(new Vector2(3.5f, -1.2f));
        Equip(ModuleKind.Chorus, ModuleKind.Delay, ModuleKind.Chorus, ModuleKind.Reverb);

        weapon.Gate = true;
        for (float t = 0f; t < 1.5f; t += Time.deltaTime) {
            Assert.That(weapon.Stages.Voices, Is.LessThanOrEqualTo(6));
            yield return null;
        }
        weapon.Gate = false;
        Assert.That(weapon.Stages.Stolen, Is.GreaterThan(0));
    }

    [UnityTest]
    public IEnumerator ArpeggiatorPoolsShootNotesOnTheBeat() {
        Dummy(new Vector2(3f, 0f));
        Dummy(new Vector2(4f, 1.5f));
        Equip(ModuleKind.Reverb, ModuleKind.Arpeggiator);
        int arpNotes = 0;
        weapon.Stages.Launched += signal => {
            if (signal is NoteProjectile && signal.Spec.depth == 2)
                arpNotes++;
        };

        yield return Hold(0.3f);
        yield return new WaitForSeconds(1.5f);

        Assert.That(arpNotes, Is.GreaterThan(0));
    }
}
