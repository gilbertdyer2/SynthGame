using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class EnvelopeRunnerTests
{
    const float Dt = 1f / 120f;
    SynthTuning tuning;

    [SetUp]
    public void SetUp() {
        tuning = ScriptableObject.CreateInstance<SynthTuning>();
    }

    [TearDown]
    public void TearDown() {
        UnityEngine.Object.DestroyImmediate(tuning);
    }

    EnvelopeParams Shape(EnvelopeShapeKind kind) {
        return PatchStats.Compute(new SynthPatch { shape = kind }, tuning).Envelope;
    }

    // Runs the envelope with a gate pattern (time -> held) and returns every event
    static List<EnvelopeEvent> Play(EnvelopeRunner runner, Func<float, bool> gate, float seconds) {
        var all = new List<EnvelopeEvent>();
        var frame = new List<EnvelopeEvent>();
        for (float t = 0f; t < seconds; t += Dt) {
            frame.Clear();
            runner.Tick(Dt, gate(t), frame);
            all.AddRange(frame);
        }
        return all;
    }

    static int Count(List<EnvelopeEvent> events, EnvelopeEventType type) {
        return events.FindAll(e => e.type == type).Count;
    }

    [Test]
    public void PluckTapAlwaysFiresExactlyOneBurst() {
        var runner = new EnvelopeRunner(Shape(EnvelopeShapeKind.Pluck));
        // Held for a single frame, shorter than the attack
        var events = Play(runner, t => t < Dt * 0.5f, 1f);
        Assert.That(Count(events, EnvelopeEventType.Burst), Is.EqualTo(1));
        Assert.That(runner.Stage, Is.EqualTo(EnvelopeStage.Idle));
    }

    [Test]
    public void PluckHeldRetriggersEveryAttackPlusDecay() {
        EnvelopeParams pluck = Shape(EnvelopeShapeKind.Pluck);
        var runner = new EnvelopeRunner(pluck);
        float seconds = 2f;
        var events = Play(runner, t => true, seconds);
        int expected = Mathf.CeilToInt((seconds - pluck.attack) / (pluck.attack + pluck.decay));
        Assert.That(Count(events, EnvelopeEventType.Burst), Is.InRange(expected - 1, expected + 1));
    }

    [Test]
    public void PluckMashingIsNeverFasterThanHolding() {
        EnvelopeParams pluck = Shape(EnvelopeShapeKind.Pluck);
        int held = Count(Play(new EnvelopeRunner(pluck), t => true, 3f), EnvelopeEventType.Burst);
        // Toggle the key every other frame: as fast as anyone could mash
        int mashed = Count(Play(new EnvelopeRunner(pluck), t => Mathf.FloorToInt(t / Dt) % 2 == 0, 3f), EnvelopeEventType.Burst);
        Assert.That(mashed, Is.LessThanOrEqualTo(held));
    }

    [Test]
    public void PadStreamsWhileHeldAndRingsOutAfterRelease() {
        EnvelopeParams pad = Shape(EnvelopeShapeKind.Pad);
        var runner = new EnvelopeRunner(pad);
        var held = Play(runner, t => true, 1f);
        Assert.That(Count(held, EnvelopeEventType.Stream), Is.GreaterThan(5));
        Assert.That(runner.Stage, Is.EqualTo(EnvelopeStage.Sustain));
        Assert.That(runner.Level, Is.EqualTo(pad.sustain).Within(1e-4f));

        var tail = Play(runner, t => false, pad.release * 0.9f);
        Assert.That(Count(tail, EnvelopeEventType.Stream), Is.GreaterThan(0), "release tail should keep streaming");
        Play(runner, t => false, pad.release);
        Assert.That(runner.Stage, Is.EqualTo(EnvelopeStage.Idle));
    }

    [Test]
    public void SwellReleasedBelowMinimumChargeFiresNothing() {
        EnvelopeParams swell = Shape(EnvelopeShapeKind.Swell);
        var runner = new EnvelopeRunner(swell);
        float holdTime = swell.attack * swell.releaseShotMinCharge * 0.5f;
        var events = Play(runner, t => t < holdTime, 1f);
        Assert.That(Count(events, EnvelopeEventType.ReleaseShot), Is.EqualTo(0));
    }

    [Test]
    public void SwellFullChargeFiresFullDamageOnRelease() {
        EnvelopeParams swell = Shape(EnvelopeShapeKind.Swell);
        var runner = new EnvelopeRunner(swell);
        var events = Play(runner, t => t < swell.attack + 0.2f, swell.attack + 0.5f);
        var shots = events.FindAll(e => e.type == EnvelopeEventType.ReleaseShot);
        Assert.That(shots.Count, Is.EqualTo(1));
        Assert.That(shots[0].damageAtFullLevel * shots[0].level, Is.EqualTo(swell.releaseShotDamage).Within(0.01f));
    }

    [Test]
    public void SwellHalfChargeIsWorthLessThanHalf() {
        EnvelopeParams swell = Shape(EnvelopeShapeKind.Swell);
        var runner = new EnvelopeRunner(swell);
        var events = Play(runner, t => t < swell.attack * 0.5f, 1f);
        var shot = events.Find(e => e.type == EnvelopeEventType.ReleaseShot);
        float damage = shot.damageAtFullLevel * shot.level;
        float expected = swell.releaseShotDamage * Mathf.Pow(0.5f, swell.releaseShotExponent);
        Assert.That(damage, Is.EqualTo(expected).Within(swell.releaseShotDamage * 0.03f));
        Assert.That(damage, Is.LessThan(swell.releaseShotDamage * 0.5f));
    }

    [Test]
    public void SwellReleaseIsAReloadThatBlocksTheNextCharge() {
        EnvelopeParams swell = Shape(EnvelopeShapeKind.Swell);
        var runner = new EnvelopeRunner(swell);
        Play(runner, t => true, swell.attack + 0.1f);
        Play(runner, t => false, Dt);
        Assert.That(runner.Stage, Is.EqualTo(EnvelopeStage.Release));

        // Pressing mid-reload doesn't start charging...
        Play(runner, t => true, swell.release * 0.5f);
        Assert.That(runner.Stage, Is.EqualTo(EnvelopeStage.Release));
        // ...but holding through it starts the next charge as soon as it ends
        Play(runner, t => true, swell.release * 0.6f);
        Assert.That(runner.Stage, Is.EqualTo(EnvelopeStage.Attack));
    }

    [Test]
    public void PressingAgainDuringReleaseStartsANewNote() {
        var runner = new EnvelopeRunner(Shape(EnvelopeShapeKind.Pad));
        Play(runner, t => true, 0.8f);
        Play(runner, t => false, 0.05f);
        Assert.That(runner.Stage, Is.EqualTo(EnvelopeStage.Release));
        Play(runner, t => true, Dt);
        Assert.That(runner.Stage, Is.EqualTo(EnvelopeStage.Attack));
    }
}
