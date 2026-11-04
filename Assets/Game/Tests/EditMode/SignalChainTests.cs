using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class SignalChainTests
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

    static List<HitSpec> OneHit(float level) {
        return new List<HitSpec> { new HitSpec { damageAtFullLevel = 10f, level = level } };
    }

    static float Total(List<HitSpec> hits) {
        float total = 0f;
        foreach (var hit in hits) total += hit.Damage;
        return total;
    }

    [Test]
    public void DelayAddsDecayingEchoes() {
        var hits = OneHit(1f);
        SignalChain.Process(hits, new[] { SignalModule.Delay, SignalModule.None }, tuning);

        Assert.That(hits.Count, Is.EqualTo(1 + tuning.delayRepeats));
        for (int i = 1; i < hits.Count; i++) {
            Assert.That(hits[i].isEcho, Is.True);
            Assert.That(hits[i].level, Is.EqualTo(Mathf.Pow(tuning.delayFeedback, i)).Within(1e-5f));
            Assert.That(hits[i].delay, Is.EqualTo(tuning.delayTime * i).Within(1e-5f));
        }
    }

    [Test]
    public void DistortionLiftsQuietHitsButNotFullOnes() {
        var quiet = OneHit(0.3f);
        var full = OneHit(1f);
        SignalChain.Process(quiet, new[] { SignalModule.Distortion }, tuning);
        SignalChain.Process(full, new[] { SignalModule.Distortion }, tuning);
        Assert.That(quiet[0].level, Is.GreaterThan(0.3f));
        Assert.That(full[0].level, Is.EqualTo(1f).Within(1e-5f));
    }

    [Test]
    public void ChainOrderChangesTheResult() {
        var delayFirst = OneHit(1f);
        var distortionFirst = OneHit(1f);
        SignalChain.Process(delayFirst, new[] { SignalModule.Delay, SignalModule.Distortion }, tuning);
        SignalChain.Process(distortionFirst, new[] { SignalModule.Distortion, SignalModule.Delay }, tuning);
        // Distorting after the delay lifts the echoes; distorting first leaves them decaying
        Assert.That(Total(delayFirst), Is.GreaterThan(Total(distortionFirst) * 1.2f));
    }
}
