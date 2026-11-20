using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class PatchStatsTests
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

    [Test]
    public void SynthOnlyHasKnobsForTheStagesItsShapeExposes() {
        var stats = PatchStats.Compute(new SynthPatch { shape = EnvelopeShapeKind.Pluck }, tuning);
        DeviceSlot synth = stats.Layout.Synth;
        Assert.That(synth.IndexOf(KnobIds.Decay), Is.GreaterThanOrEqualTo(0));
        Assert.That(synth.IndexOf(KnobIds.Sustain), Is.EqualTo(-1));
        Assert.That(stats.Envelope.sustain, Is.EqualTo(tuning.GetShape(EnvelopeShapeKind.Pluck).sustain));
    }

    [Test]
    public void LongerSwellChargeHitsHarderPerShot() {
        var baseline = PatchStats.Compute(new SynthPatch { shape = EnvelopeShapeKind.Swell }, tuning);
        var longer = PatchStats.Compute(new SynthPatch { shape = EnvelopeShapeKind.Swell }.With(KnobIds.Attack, 1.6f), tuning);
        Assert.That(longer.Envelope.attack, Is.EqualTo(1.6f).Within(1e-4f));
        Assert.That(longer.Envelope.releaseShotDamage, Is.GreaterThan(baseline.Envelope.releaseShotDamage * 1.5f));
    }

    [Test]
    public void FasterSwellReloadRaisesDps() {
        var slow = PatchStats.Compute(new SynthPatch { shape = EnvelopeShapeKind.Swell }.With(KnobIds.Release, 0.8f), tuning);
        var fast = PatchStats.Compute(new SynthPatch { shape = EnvelopeShapeKind.Swell }.With(KnobIds.Release, 0.1f), tuning);
        Assert.That(DpsEstimator.Estimate(fast, tuning), Is.GreaterThan(DpsEstimator.Estimate(slow, tuning)));
    }

    [Test]
    public void SynthLevelsWidenItsKnobWindows() {
        var patch = new SynthPatch { shape = EnvelopeShapeKind.Pad };
        DeviceSlot low = PatchStats.Compute(patch, tuning).Layout.Synth;
        int sustain = low.IndexOf(KnobIds.Sustain);
        Vector2 before = low.Range(sustain);

        patch.synth.level = tuning.synthMaxLevel;
        DeviceSlot high = PatchStats.Compute(patch, tuning).Layout.Synth;
        Vector2 after = high.Range(sustain);
        Assert.That(after.y - after.x, Is.GreaterThan(before.y - before.x));
        Assert.That(after.x, Is.LessThanOrEqualTo(before.x));
        Assert.That(after.y, Is.GreaterThanOrEqualTo(before.y));
    }

    [Test]
    public void HarshPatchHitsHarderButReachesLess() {
        var pure = PatchStats.Compute(new SynthPatch { waveform = Waveform.Sine }, tuning);
        var harsh = PatchStats.Compute(new SynthPatch { waveform = Waveform.Saw }.With(KnobIds.Detune, 90f), tuning);
        Assert.That(harsh.Tone.damageMultiplier, Is.GreaterThan(pure.Tone.damageMultiplier));
        Assert.That(harsh.Range, Is.LessThan(pure.Range));
        Assert.That(harsh.Tone.critChance, Is.LessThan(pure.Tone.critChance));
        Assert.That(pure.Tone.pierce, Is.GreaterThan(harsh.Tone.pierce));
    }

    [Test]
    public void HarshAndPureStayWithinAMildPowerGap() {
        // Builds should be expressive, not mandatory: single-target DPS stays close
        var pure = PatchStats.Compute(new SynthPatch { waveform = Waveform.Sine }, tuning);
        var harsh = PatchStats.Compute(new SynthPatch { waveform = Waveform.Saw }.With(KnobIds.Detune, 90f), tuning);
        float ratio = DpsEstimator.Estimate(harsh, tuning) / DpsEstimator.Estimate(pure, tuning);
        Assert.That(ratio, Is.InRange(1f, 1.25f));
    }

    [Test]
    public void ThinPulseOnASquareFiresSmallerFasterNotes() {
        var square = PatchStats.Compute(new SynthPatch { waveform = Waveform.Square }, tuning);
        var thin = PatchStats.Compute(new SynthPatch { waveform = Waveform.Square }.With(KnobIds.PulseWidth, 10f), tuning);
        var thinSine = PatchStats.Compute(new SynthPatch { waveform = Waveform.Sine }.With(KnobIds.PulseWidth, 10f), tuning);
        Assert.That(thin.ProjectileSpeed, Is.GreaterThan(square.ProjectileSpeed));
        Assert.That(thin.ProjectileRadiusScale, Is.LessThan(square.ProjectileRadiusScale));
        // Pulse width does nothing (and is inaudible) without a square oscillator
        Assert.That(thinSine.ProjectileSpeed, Is.EqualTo(tuning.projectileSpeed));
    }

    [Test]
    public void EveryShapeLandsNearTheSameBaselineDps() {
        var dps = new List<float>();
        foreach (EnvelopeShapeKind kind in System.Enum.GetValues(typeof(EnvelopeShapeKind))) {
            var stats = PatchStats.Compute(new SynthPatch { shape = kind }, tuning);
            dps.Add(DpsEstimator.SimulateRawDamage(stats.Envelope, stats.Layout, tuning, 20f, 1f / 60f) / 20f);
        }
        float mean = 0f;
        foreach (float value in dps) mean += value;
        mean /= dps.Count;
        foreach (float value in dps)
            Assert.That(value, Is.InRange(mean * 0.9f, mean * 1.1f), "shape DPS " + string.Join(", ", dps));
    }

    [Test]
    public void ShapeProjectileScalesChangeFlightButNotDamage() {
        var patch = new SynthPatch { shape = EnvelopeShapeKind.Swell };
        var before = PatchStats.Compute(patch, tuning);
        EnvelopeShapeDef swell = tuning.GetShape(EnvelopeShapeKind.Swell);
        swell.projectileSpeedScale = 1.5f;
        swell.rangeScale = 1.2f;
        swell.projectileSizeScale = 2f;
        var after = PatchStats.Compute(patch, tuning);

        Assert.That(after.ProjectileSpeed, Is.EqualTo(before.ProjectileSpeed * 1.5f).Within(1e-4f));
        Assert.That(after.Range, Is.EqualTo(before.Range * 1.2f).Within(1e-4f));
        Assert.That(after.ProjectileRadiusScale, Is.EqualTo(before.ProjectileRadiusScale * 2f).Within(1e-4f));
        Assert.That(after.Envelope.releaseShotDamage, Is.EqualTo(before.Envelope.releaseShotDamage));
        Assert.That(PatchStats.Compute(new SynthPatch { shape = EnvelopeShapeKind.Pluck }, tuning).ProjectileSpeed,
                    Is.EqualTo(tuning.projectileSpeed), "other shapes are untouched");
    }

    [Test]
    public void TheTuningAssetHasNoZeroedShapeScales() {
        var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<SynthTuning>("Assets/Game/Data/SynthTuning.asset");
        Assert.That(asset, Is.Not.Null);
        foreach (EnvelopeShapeDef shape in asset.shapes) {
            Assert.That(shape.projectileSpeedScale, Is.GreaterThan(0f), shape.displayName);
            Assert.That(shape.rangeScale, Is.GreaterThan(0f), shape.displayName);
            Assert.That(shape.projectileSizeScale, Is.GreaterThan(0f), shape.displayName);
        }
    }
}
