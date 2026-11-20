using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Effects on hits and tone, the order they run in, and LFO modulation
public class SignalChainTests
{
    SynthTuning tuning;

    [SetUp]
    public void SetUp() {
        tuning = ScriptableObject.CreateInstance<SynthTuning>();
        // Knob values in these tests are absolute, so don't clamp them to rolled windows
        RackLayout.DevFullRange = true;
    }

    [TearDown]
    public void TearDown() {
        RackLayout.DevFullRange = false;
        Object.DestroyImmediate(tuning);
    }

    ModuleInstance Module(ModuleKind kind, params (string id, float value)[] knobs) {
        ModuleDef def = tuning.GetModule(kind);
        var module = ModuleInstance.Create(def);
        foreach (var (id, value) in knobs)
            module.knobs[def.IndexOf(id)].value = value;
        return module;
    }

    RackLayout Layout(SynthPatch patch) {
        return RackLayout.Build(patch, tuning);
    }

    RackLayout Chain(params ModuleInstance[] modules) {
        return Layout(new SynthPatch().WithModules(modules));
    }

    static List<HitSpec> Hits(params float[] levels) {
        var hits = new List<HitSpec>();
        foreach (float level in levels)
            hits.Add(new HitSpec { damageAtFullLevel = 10f, level = level });
        return hits;
    }

    static float Total(List<HitSpec> hits) {
        float total = 0f;
        foreach (var hit in hits) total += hit.Damage;
        return total;
    }

    [Test]
    public void DelayEchoesFadeByFeedbackUntilTooQuiet() {
        var hits = Hits(1f);
        var delay = Module(ModuleKind.Delay, (KnobIds.Time, 0.2f), (KnobIds.Feedback, 0.5f), (KnobIds.Mix, 0.8f));
        SignalChain.Process(hits, Chain(delay), tuning);

        // 0.8, 0.4, 0.2 (then 0.1 is below delayMinLevel)
        Assert.That(hits.Count, Is.EqualTo(4));
        for (int i = 1; i < hits.Count; i++) {
            Assert.That(hits[i].isEcho, Is.True);
            Assert.That(hits[i].level, Is.EqualTo(0.8f * Mathf.Pow(0.5f, i - 1)).Within(1e-5f));
            Assert.That(hits[i].delay, Is.EqualTo(0.2f * i).Within(1e-5f));
        }
    }

    [Test]
    public void DistortionLiftsQuietHitsButNotFullOnes() {
        var hits = Hits(0.3f, 1f);
        SignalChain.Process(hits, Chain(Module(ModuleKind.Distortion, (KnobIds.Mix, 1f))), tuning);
        Assert.That(hits[0].level, Is.GreaterThan(0.3f));
        Assert.That(hits[1].level, Is.EqualTo(1f).Within(1e-5f));
    }

    [Test]
    public void DistortingAfterTheDelayLiftsTheEchoes() {
        var delayFirst = Hits(1f);
        var distortionFirst = Hits(1f);
        SignalChain.Process(delayFirst, Chain(Module(ModuleKind.Delay), Module(ModuleKind.Distortion)), tuning);
        SignalChain.Process(distortionFirst, Chain(Module(ModuleKind.Distortion), Module(ModuleKind.Delay)), tuning);
        Assert.That(Total(delayFirst), Is.GreaterThan(Total(distortionFirst) * 1.15f));
    }

    [Test]
    public void ChorusFansEachHitIntoQuieterVoices() {
        var hits = Hits(1f);
        var chorus = Module(ModuleKind.Chorus, (KnobIds.Voices, 3f), (KnobIds.Spread, 10f), (KnobIds.Mix, 0.5f));
        SignalChain.Process(hits, Chain(chorus), tuning);

        Assert.That(hits.Count, Is.EqualTo(3));
        var angles = new List<float>();
        foreach (var hit in hits) {
            angles.Add(hit.angle);
            Assert.That(hit.level, Is.LessThan(1f));
        }
        angles.Sort();
        Assert.That(angles, Is.EqualTo(new[] { -10f, 0f, 10f }).Within(1e-4f));
        Assert.That(Total(hits), Is.GreaterThan(10f), "a chorus adds a little total strength");
    }

    [Test]
    public void CompressorBringsQuietHitsUpAndLeavesFullHitsAlone() {
        var hits = Hits(0.2f, 1f);
        SignalChain.Process(hits, Chain(Module(ModuleKind.Compressor, (KnobIds.Threshold, 0.4f), (KnobIds.Ratio, 6f))), tuning);
        Assert.That(hits[0].level, Is.GreaterThan(0.2f));
        Assert.That(hits[1].level, Is.EqualTo(1f).Within(1e-5f));
    }

    [Test]
    public void ReverbMovesAShareOfEachHitIntoAPool() {
        var hits = Hits(1f);
        SignalChain.Process(hits, Chain(Module(ModuleKind.Reverb, (KnobIds.Size, 2f), (KnobIds.Mix, 0.4f))), tuning);
        Assert.That(hits[0].zoneShare, Is.EqualTo(0.4f).Within(1e-5f));
        Assert.That(hits[0].zoneRadius, Is.EqualTo(2f));
    }

    [Test]
    public void FilteringAfterDistortionTamesItFilteringBeforeDoesNot() {
        var dist = Module(ModuleKind.Distortion, (KnobIds.Drive, 6f), (KnobIds.Mix, 1f));
        var filter = Module(ModuleKind.Filter, (KnobIds.Cutoff, 0.2f));
        var distThenFilter = new SynthPatch { waveform = Waveform.Square }.WithModules(dist.Clone(), filter.Clone());
        var filterThenDist = new SynthPatch { waveform = Waveform.Square }.WithModules(filter.Clone(), dist.Clone());

        float tamed = PatchStats.Compute(distThenFilter, tuning).Tone.harshness;
        float rough = PatchStats.Compute(filterThenDist, tuning).Tone.harshness;
        Assert.That(tamed, Is.LessThan(rough - 0.1f));
    }

    [Test]
    public void ResonanceAddsCritChance() {
        var plain = PatchStats.Compute(new SynthPatch().WithModules(Module(ModuleKind.Filter, (KnobIds.Cutoff, 1f), (KnobIds.Resonance, 0f))), tuning);
        var resonant = PatchStats.Compute(new SynthPatch().WithModules(Module(ModuleKind.Filter, (KnobIds.Cutoff, 1f), (KnobIds.Resonance, 1f))), tuning);
        Assert.That(resonant.Tone.critChance - plain.Tone.critChance, Is.EqualTo(tuning.filterResonanceCrit).Within(1e-5f));
    }

    [Test]
    public void LfoSweepsTheNextDevicesKnobInsideItsWindow() {
        RackLayout.DevFullRange = false;
        var lfo = Module(ModuleKind.Lfo, (KnobIds.Rate, 2f), (KnobIds.Depth, 1f));
        var layout = Chain(lfo, Module(ModuleKind.Filter));
        var modulator = new RackModulator(layout);
        DeviceSlot filter = layout.devices[2];
        Vector2 window = filter.Range(0);

        float min = float.MaxValue, max = float.MinValue;
        for (int i = 0; i < 60; i++) {
            modulator.Tick(1f / 60f);
            float cutoff = filter.live[0];
            Assert.That(cutoff, Is.InRange(window.x - 1e-4f, window.y + 1e-4f));
            min = Mathf.Min(min, cutoff);
            max = Mathf.Max(max, cutoff);
        }
        Assert.That(max - min, Is.GreaterThan((window.y - window.x) * 0.6f));
        Assert.That(filter.Base(0), Is.EqualTo(filter.knobs[0].value).Within(1e-5f), "the set value itself doesn't move");
    }

    [Test]
    public void LfoInFrontOfTheSynthModulatesTheChosenSynthKnob() {
        var lfo = Module(ModuleKind.Lfo, (KnobIds.Rate, 3f), (KnobIds.Depth, 1f));
        lfo.lfoTarget = KnobIds.Octave;
        var patch = new SynthPatch();
        patch.rack.Insert(lfo, 0);
        var layout = Layout(patch);
        Assert.That(layout.SynthIndex, Is.EqualTo(1));

        var modulator = new RackModulator(layout);
        float basePitch = SynthKnobs.DefaultPitchHz * SynthKnobs.OctaveFactor(layout.Synth.Base(layout.Synth.IndexOf(KnobIds.Octave)));
        modulator.Tick(0.08f);
        var stats = PatchStats.Compute(patch, tuning, layout);
        Assert.That(stats.Voice.pitchHz, Is.Not.EqualTo(basePitch).Within(1f));
    }

    [Test]
    public void AnLfoCanModulateAnotherLfo() {
        var first = Module(ModuleKind.Lfo, (KnobIds.Rate, 1f), (KnobIds.Depth, 1f));
        first.lfoTarget = KnobIds.Rate;
        var second = Module(ModuleKind.Lfo, (KnobIds.Rate, 2f), (KnobIds.Depth, 1f));
        var layout = Chain(first, second, Module(ModuleKind.Filter));
        var modulator = new RackModulator(layout);
        modulator.Tick(0.2f);
        Assert.That(layout.devices[2].live[0], Is.Not.EqualTo(2f).Within(0.01f));
    }

    [Test]
    public void AnLfoWithNothingAfterItDoesNothing() {
        var layout = Chain(Module(ModuleKind.Lfo));
        Assert.That(layout.HasModulation, Is.False);
    }
}
