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
    public void NotchesOnlyApplyToUpgradeableStages() {
        var patch = new SynthPatch { shape = EnvelopeShapeKind.Pluck, sustainNotch = 3, attackNotch = 3 };
        var stats = PatchStats.Compute(patch, tuning);
        var pluck = tuning.GetShape(EnvelopeShapeKind.Pluck);
        Assert.That(stats.Envelope.sustain, Is.EqualTo(pluck.sustain));
        Assert.That(stats.Envelope.attack, Is.EqualTo(pluck.attack));
    }

    [Test]
    public void AttackNotchesChargeSwellFasterAndRaiseDps() {
        var baseline = PatchStats.Compute(new SynthPatch { shape = EnvelopeShapeKind.Swell }, tuning);
        var upgraded = PatchStats.Compute(new SynthPatch { shape = EnvelopeShapeKind.Swell, attackNotch = 2 }, tuning);
        Assert.That(upgraded.Envelope.attack, Is.LessThan(baseline.Envelope.attack));
        Assert.That(DpsEstimator.Estimate(upgraded, tuning), Is.GreaterThan(DpsEstimator.Estimate(baseline, tuning)));
    }

    [Test]
    public void HarshPatchHitsHarderButReachesLess() {
        var pure = PatchStats.Compute(new SynthPatch { waveform = Waveform.Sine }, tuning);
        var harsh = PatchStats.Compute(new SynthPatch { waveform = Waveform.Saw, detune = DetuneNotch.Clash }, tuning);
        Assert.That(harsh.Tone.damageMultiplier, Is.GreaterThan(pure.Tone.damageMultiplier));
        Assert.That(harsh.Range, Is.LessThan(pure.Range));
        Assert.That(harsh.Tone.critChance, Is.LessThan(pure.Tone.critChance));
        Assert.That(pure.Tone.pierce, Is.GreaterThan(harsh.Tone.pierce));
    }

    [Test]
    public void HarshAndPureStayWithinAMildPowerGap() {
        // Builds should be expressive, not mandatory: single-target DPS stays close
        var pure = PatchStats.Compute(new SynthPatch { waveform = Waveform.Sine }, tuning);
        var harsh = PatchStats.Compute(new SynthPatch { waveform = Waveform.Saw, detune = DetuneNotch.Clash }, tuning);
        float ratio = DpsEstimator.Estimate(harsh, tuning) / DpsEstimator.Estimate(pure, tuning);
        Assert.That(ratio, Is.InRange(1f, 1.25f));
    }

    [Test]
    public void EveryShapeLandsNearTheSameBaselineDps() {
        var dps = new List<float>();
        foreach (EnvelopeShapeKind kind in System.Enum.GetValues(typeof(EnvelopeShapeKind))) {
            var stats = PatchStats.Compute(new SynthPatch { shape = kind }, tuning);
            dps.Add(DpsEstimator.SimulateRawDamage(stats.Envelope, stats.Patch.chain, tuning, 20f, 1f / 60f) / 20f);
        }
        float mean = 0f;
        foreach (float value in dps) mean += value;
        mean /= dps.Count;
        foreach (float value in dps)
            Assert.That(value, Is.InRange(mean * 0.9f, mean * 1.1f), "shape DPS " + string.Join(", ", dps));
    }
}
