using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Effects on hits and tone (at each end of their trade-off knob), the order they run in, and
// modulation: LFOs, Envelopes, drift, the Mod Wheel and patch cables. Plus the sub-oscillator.
public class SignalChainTests
{
    SynthTuning tuning;

    [SetUp]
    public void SetUp() {
        tuning = ScriptableObject.CreateInstance<SynthTuning>();
        // Notches in these tests are absolute, so open every knob's whole span
        RackLayout.DevFullRange = true;
        RackModulator.Quantize = true;
    }

    [TearDown]
    public void TearDown() {
        RackLayout.DevFullRange = false;
        RackModulator.Quantize = true;
        Object.DestroyImmediate(tuning);
    }

    const int Low = 0, Mid = 4, High = 8;

    ModuleInstance Module(ModuleKind kind, int notch = Mid, Rarity rarity = Rarity.Common) {
        var module = ModuleInstance.Create(tuning.GetModule(kind), rarity, tuning);
        Knob knob = module.knobs[0];
        knob.notch = notch;
        // Slide the window so the notch is inside it (tests that keep windows on rely on this)
        if (notch < knob.lo)
            knob.lo = notch;
        if (notch > knob.Hi)
            knob.lo = notch - knob.width + 1;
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

    // ---------------------------------------------------------------- effects

    [Test]
    public void DelaysLowEndIsOneStrongEchoItsHighEndManyFaintOnes() {
        var strong = Hits(1f);
        var faint = Hits(1f);
        SignalChain.Process(strong, Chain(Module(ModuleKind.Delay, Low)), tuning);
        SignalChain.Process(faint, Chain(Module(ModuleKind.Delay, High)), tuning);

        Assert.That(strong.Count, Is.EqualTo(2));
        Assert.That(strong[1].isEcho, Is.True);
        Assert.That(strong[1].level, Is.EqualTo(0.9f).Within(1e-4f));
        Assert.That(faint.Count, Is.GreaterThanOrEqualTo(4));
        for (int i = 2; i < faint.Count; i++) {
            Assert.That(faint[i].level, Is.LessThan(faint[i - 1].level));
            Assert.That(faint[i].delay, Is.GreaterThan(faint[i - 1].delay));
        }
        // Neither end is simply stronger: total echo strength stays in the same ballpark
        Assert.That(Total(faint) / Total(strong), Is.InRange(0.95f, 1.2f));
    }

    [Test]
    public void DistortionLiftsQuietHitsButNotFullOnes() {
        var hits = Hits(0.3f, 1f);
        SignalChain.Process(hits, Chain(Module(ModuleKind.Distortion, High)), tuning);
        Assert.That(hits[0].level, Is.GreaterThan(0.3f));
        Assert.That(hits[1].level, Is.EqualTo(1f).Within(1e-5f));
    }

    [Test]
    public void DistortingAfterTheDelayLiftsTheEchoes() {
        var delayFirst = Hits(1f);
        var distortionFirst = Hits(1f);
        SignalChain.Process(delayFirst, Chain(Module(ModuleKind.Delay, High), Module(ModuleKind.Distortion, High)), tuning);
        SignalChain.Process(distortionFirst, Chain(Module(ModuleKind.Distortion, High), Module(ModuleKind.Delay, High)), tuning);
        Assert.That(Total(delayFirst), Is.GreaterThan(Total(distortionFirst) * 1.15f));
    }

    [Test]
    public void DriveTradesReachForHarshness() {
        var light = PatchStats.Compute(new SynthPatch().WithModules(Module(ModuleKind.Distortion, Low)), tuning);
        var heavy = PatchStats.Compute(new SynthPatch().WithModules(Module(ModuleKind.Distortion, High)), tuning);
        Assert.That(heavy.Tone.harshness, Is.GreaterThan(light.Tone.harshness));
        Assert.That(heavy.Tone.damageMultiplier, Is.GreaterThan(light.Tone.damageMultiplier));
        Assert.That(heavy.Range, Is.LessThan(light.Range * 0.8f));
    }

    [Test]
    public void ChorusTightEndIsANarrowPairTheWideEndASpray() {
        var tight = Hits(1f);
        var wide = Hits(1f);
        SignalChain.Process(tight, Chain(Module(ModuleKind.Chorus, Low)), tuning);
        SignalChain.Process(wide, Chain(Module(ModuleKind.Chorus, High)), tuning);

        Assert.That(tight.Count, Is.EqualTo(2));
        Assert.That(wide.Count, Is.EqualTo(4));
        float tightSpan = Mathf.Abs(tight[1].angle - tight[0].angle);
        float wideSpan = 0f;
        foreach (var hit in wide)
            wideSpan = Mathf.Max(wideSpan, Mathf.Abs(hit.angle));
        Assert.That(tightSpan, Is.LessThan(8f));
        Assert.That(wideSpan, Is.GreaterThan(30f));
        Assert.That(wide[0].level, Is.LessThan(tight[0].level), "wide voices are weaker each");
        Assert.That(Total(tight), Is.GreaterThan(10f), "a chorus adds a little total strength");
    }

    [Test]
    public void CompressorPullsEveryHitTowardOneLevel() {
        var light = Hits(0.2f, 1f);
        var heavy = Hits(0.2f, 1f);
        SignalChain.Process(light, Chain(Module(ModuleKind.Compressor, Low)), tuning);
        SignalChain.Process(heavy, Chain(Module(ModuleKind.Compressor, High)), tuning);
        Assert.That(heavy[0].level, Is.GreaterThan(light[0].level));
        Assert.That(heavy[0].level, Is.GreaterThan(0.6f), "quiet hits come right up");
        Assert.That(light[1].level, Is.GreaterThan(heavy[1].level), "full hits lose a little, more when squashed hard");
        Assert.That(heavy[1].level - heavy[0].level, Is.LessThan(0.1f));
    }

    [Test]
    public void ReverbMovesMoreIntoABiggerPoolTowardItsHighEnd() {
        var small = Hits(1f);
        var big = Hits(1f);
        SignalChain.Process(small, Chain(Module(ModuleKind.Reverb, Low)), tuning);
        SignalChain.Process(big, Chain(Module(ModuleKind.Reverb, High)), tuning);
        Assert.That(small[0].zoneShare, Is.EqualTo(0.1f).Within(1e-4f));
        Assert.That(big[0].zoneShare, Is.EqualTo(0.6f).Within(1e-4f));
        Assert.That(big[0].zoneRadius, Is.GreaterThan(small[0].zoneRadius));
    }

    [Test]
    public void FilteringAfterDistortionTamesItFilteringBeforeDoesNot() {
        var dist = Module(ModuleKind.Distortion, High);
        var filter = Module(ModuleKind.Filter, High);
        var distThenFilter = new SynthPatch { waveform = Waveform.Square }.WithModules(dist.Clone(), filter.Clone());
        var filterThenDist = new SynthPatch { waveform = Waveform.Square }.WithModules(filter.Clone(), dist.Clone());

        float tamed = PatchStats.Compute(distThenFilter, tuning).Tone.harshness;
        float rough = PatchStats.Compute(filterThenDist, tuning).Tone.harshness;
        Assert.That(tamed, Is.LessThan(rough - 0.1f));
    }

    [Test]
    public void AnOpenFilterAddsCritsAClosedOneAddsReach() {
        var open = PatchStats.Compute(new SynthPatch { waveform = Waveform.Saw }.WithModules(Module(ModuleKind.Filter, Low)), tuning);
        var closed = PatchStats.Compute(new SynthPatch { waveform = Waveform.Saw }.WithModules(Module(ModuleKind.Filter, High)), tuning);
        Assert.That(open.Tone.damageMultiplier, Is.GreaterThan(closed.Tone.damageMultiplier), "open keeps the bite");
        Assert.That(closed.Range, Is.GreaterThan(open.Range * 1.2f));
        float resonanceCrit = tuning.filterResonanceCrit * tuning.GetModule(ModuleKind.Filter).Param(KnobIds.Resonance).low;
        Assert.That(open.Tone.critChance, Is.EqualTo(tuning.pureCritChance * (1f - open.Tone.harshness) + resonanceCrit).Within(1e-4f));
    }

    // ---------------------------------------------------------------- LFOs

    [Test]
    public void LfoSweepsTheNextDevicesKnobInsideItsWindowInWholeNotches() {
        RackLayout.DevFullRange = false;
        var lfo = Module(ModuleKind.Lfo, Mid);
        var layout = Chain(lfo, Module(ModuleKind.Filter));
        var modulator = new RackModulator(layout, new SynthPatch(), tuning);
        DeviceSlot filter = layout.devices[2];
        Vector2Int window = filter.Window(0);

        float min = float.MaxValue, max = float.MinValue;
        for (int i = 0; i < 120; i++) {
            modulator.Tick(1f / 60f, default);
            float notch = filter.liveNotch[0];
            Assert.That(notch, Is.InRange(window.x, window.y));
            Assert.That(notch, Is.EqualTo(Mathf.Round(notch)), "whole notches");
            min = Mathf.Min(min, notch);
            max = Mathf.Max(max, notch);
        }
        Assert.That(max - min, Is.GreaterThanOrEqualTo(window.y - window.x - 1));
        Assert.That(filter.BaseNotch(0), Is.EqualTo(filter.knobs[0].notch), "the set notch itself doesn't move");
    }

    [Test]
    public void RarerModulatorsReachPastTheirTargetsWindow() {
        RackLayout.DevFullRange = false;
        float Peak(Rarity rarity) {
            // Slow end: full depth
            var layout = Chain(Module(ModuleKind.Lfo, Low, rarity), Module(ModuleKind.Filter));
            var modulator = new RackModulator(layout, new SynthPatch(), tuning);
            float max = 0f;
            for (int i = 0; i < 120; i++) {
                modulator.Tick(1f / 60f, default);
                max = Mathf.Max(max, layout.devices[2].liveNotch[0]);
            }
            return max;
        }
        Assert.That(Peak(Rarity.Epic), Is.EqualTo(Peak(Rarity.Common) + 1f));
    }

    [Test]
    public void LfoInFrontOfTheSynthModulatesTheChosenSynthKnob() {
        var lfo = Module(ModuleKind.Lfo, High);
        lfo.lfoTarget = KnobIds.Octave;
        var patch = new SynthPatch();
        patch.rack.Insert(lfo, 0);
        var layout = Layout(patch);
        Assert.That(layout.SynthIndex, Is.EqualTo(1));

        var modulator = new RackModulator(layout, patch, tuning);
        float basePitch = PatchStats.Compute(patch, tuning, layout).Voice.pitchHz;
        modulator.Tick(0.06f, default);
        var stats = PatchStats.Compute(patch, tuning, layout);
        Assert.That(stats.Voice.pitchHz, Is.Not.EqualTo(basePitch).Within(1f));
    }

    [Test]
    public void AnLfoCanModulateAnotherLfo() {
        var first = Module(ModuleKind.Lfo, High);
        var second = Module(ModuleKind.Lfo, Mid);
        var layout = Chain(first, second, Module(ModuleKind.Filter));
        var modulator = new RackModulator(layout, new SynthPatch(), tuning);
        modulator.Tick(0.06f, default);
        Assert.That(layout.devices[2].liveNotch[0], Is.Not.EqualTo(Mid));
    }

    [Test]
    public void AModulatorWithNothingAfterItDoesNothing() {
        var layout = Chain(Module(ModuleKind.Lfo));
        Assert.That(new RackModulator(layout, new SynthPatch(), tuning).Active, Is.False);
    }

    [Test]
    public void APatchCableDrivesTheDeviceAfterTheTargetToo() {
        var lfo = Module(ModuleKind.Lfo, High);
        lfo.cable = true;
        var layout = Chain(lfo, Module(ModuleKind.Delay), Module(ModuleKind.Reverb));
        var modulator = new RackModulator(layout, new SynthPatch(), tuning);
        modulator.Tick(0.06f, default);
        Assert.That(layout.devices[2].liveNotch[0], Is.Not.EqualTo(Mid));
        Assert.That(layout.devices[3].liveNotch[0], Is.EqualTo(layout.devices[2].liveNotch[0]));
    }

    // ---------------------------------------------------------------- envelopes

    [Test]
    public void ASnapEnvelopeJumpsAtTheNoteAndFallsBack() {
        var layout = Chain(Module(ModuleKind.Envelope, Low), Module(ModuleKind.Delay));
        var modulator = new RackModulator(layout, new SynthPatch(), tuning);
        DeviceSlot delay = layout.devices[2];

        modulator.Tick(0.02f, new ModInputs { gate = true, noteStarted = true });
        modulator.Tick(0.02f, new ModInputs { gate = true });
        Assert.That(delay.liveNotch[0], Is.EqualTo(High), "pushed to the top at the note's start");
        for (int i = 0; i < 30; i++)
            modulator.Tick(1f / 60f, new ModInputs { gate = true });
        Assert.That(delay.liveNotch[0], Is.EqualTo(Mid), "falls back while the note is still held");
    }

    [Test]
    public void ASwellEnvelopeBuildsWhileHeldAndAnInvertedOnePushesDown() {
        var up = Chain(Module(ModuleKind.Envelope, High), Module(ModuleKind.Delay));
        var inverted = Module(ModuleKind.Envelope, High);
        inverted.invert = true;
        var down = Chain(inverted, Module(ModuleKind.Delay));
        var a = new RackModulator(up, new SynthPatch(), tuning);
        var b = new RackModulator(down, new SynthPatch(), tuning);

        a.Tick(0.1f, new ModInputs { gate = true, noteStarted = true });
        b.Tick(0.1f, new ModInputs { gate = true, noteStarted = true });
        float early = up.devices[2].liveNotch[0];
        for (int i = 0; i < 90; i++) {
            a.Tick(1f / 60f, new ModInputs { gate = true });
            b.Tick(1f / 60f, new ModInputs { gate = true });
        }
        Assert.That(early, Is.LessThan(High));
        Assert.That(up.devices[2].liveNotch[0], Is.EqualTo(High));
        Assert.That(down.devices[2].liveNotch[0], Is.EqualTo(Low));
    }

    // ---------------------------------------------------------------- mod wheel

    [Test]
    public void TheWheelsLfoOnlyMovesItsKnobWhileRmbIsHeld() {
        var delay = Module(ModuleKind.Delay);
        var patch = new SynthPatch().WithModules(delay);
        patch.wheel = Module(ModuleKind.Lfo, High);
        ModWheel.AimAtModule(patch, delay);
        var layout = Layout(patch);
        var modulator = new RackModulator(layout, patch, tuning);
        Assert.That(modulator.Active, Is.True);

        for (int i = 0; i < 30; i++)
            modulator.Tick(1f / 60f, new ModInputs { wheel = false });
        Assert.That(layout.devices[1].liveNotch[0], Is.EqualTo(Mid));

        bool moved = false;
        for (int i = 0; i < 30; i++) {
            modulator.Tick(1f / 60f, new ModInputs { wheel = true });
            moved |= layout.devices[1].liveNotch[0] != Mid;
        }
        Assert.That(moved, Is.True);
        modulator.Tick(1f / 60f, new ModInputs { wheel = false });
        Assert.That(layout.devices[1].liveNotch[0], Is.EqualTo(Mid), "letting go drops it at once");
    }

    [Test]
    public void AnEnvelopeInTheWheelPlaysOnRmbAndReleasesAfter() {
        var patch = new SynthPatch().WithWheel(Module(ModuleKind.Envelope, Low), KnobIds.Detune);
        var layout = Layout(patch);
        var modulator = new RackModulator(layout, patch, tuning);
        int detune = layout.Synth.IndexOf(KnobIds.Detune);
        float rest = layout.Synth.liveNotch[detune];

        modulator.Tick(0.05f, new ModInputs { wheel = true });
        Assert.That(layout.Synth.liveNotch[detune], Is.GreaterThan(rest));
        modulator.Tick(0.02f, new ModInputs { wheel = false });
        Assert.That(layout.Synth.liveNotch[detune], Is.GreaterThan(rest), "the release carries on after letting go");
        for (int i = 0; i < 60; i++)
            modulator.Tick(1f / 60f, new ModInputs { wheel = false });
        Assert.That(layout.Synth.liveNotch[detune], Is.EqualTo(rest));
    }

    // ---------------------------------------------------------------- drift

    [Test]
    public void ADriftingSynthVisitsANotchPastItsWindowBothWays() {
        RackLayout.DevFullRange = false;
        var patch = new SynthPatch { shape = EnvelopeShapeKind.Pad };
        patch.synth.drift = new SynthDrift { on = true, knob = KnobIds.Sustain, wave = 0, rate = 1f };
        var layout = Layout(patch);
        var modulator = new RackModulator(layout, patch, tuning);
        int sustain = layout.Synth.IndexOf(KnobIds.Sustain);
        Vector2Int window = layout.Synth.Window(sustain);

        float min = float.MaxValue, max = float.MinValue;
        for (int i = 0; i < 120; i++) {
            modulator.Tick(1f / 60f, default);
            min = Mathf.Min(min, layout.Synth.liveNotch[sustain]);
            max = Mathf.Max(max, layout.Synth.liveNotch[sustain]);
        }
        Assert.That(min, Is.EqualTo(window.x - 1));
        Assert.That(max, Is.EqualTo(window.y + 1));
    }

    [Test]
    public void KeySyncedDriftPeaksWhenTheNotesAttackEnds() {
        RackLayout.DevFullRange = false;
        var patch = new SynthPatch { shape = EnvelopeShapeKind.Swell };
        patch.synth.drift = new SynthDrift { on = true, knob = KnobIds.Release, wave = 0, rate = 0.5f, keySync = true };
        var layout = Layout(patch);
        var modulator = new RackModulator(layout, patch, tuning);
        int release = layout.Synth.IndexOf(KnobIds.Release);
        float attack = 0.8f;

        modulator.Tick(0f, new ModInputs { noteStarted = true, noteAttack = attack });
        for (float t = 0f; t < attack - 1e-4f; t += 0.1f)
            modulator.Tick(0.1f, default);
        Assert.That(layout.Synth.liveNotch[release], Is.EqualTo(layout.Synth.Window(release).y + 1));
    }

    // ---------------------------------------------------------------- sub-oscillator

    [Test]
    public void TheSubOscillatorOnlyRunsThroughTheFirstEffect() {
        var layout = Chain(Module(ModuleKind.Chorus, High), Module(ModuleKind.Delay, High));
        var sub = new List<HitSpec> { new HitSpec { damageAtFullLevel = 10f, level = 0.35f, isSub = true } };
        SignalChain.ProcessFirst(sub, layout, tuning);
        Assert.That(sub.Count, Is.EqualTo(4), "fanned by the chorus");
        Assert.That(sub.TrueForAll(h => !h.isEcho), Is.True, "but not echoed by the delay after it");
    }

    [Test]
    public void TheSubOscillatorAddsDamageAndStopsBeforeAHeldNotesRelease() {
        var patch = new SynthPatch { shape = EnvelopeShapeKind.Pad };
        float without = DpsEstimator.Estimate(PatchStats.Compute(patch, tuning), tuning);
        patch.subOsc = true;
        float with = DpsEstimator.Estimate(PatchStats.Compute(patch, tuning), tuning);
        Assert.That(with, Is.InRange(without * 1.1f, without * (1.01f + tuning.subLevel)));
        Assert.That(DpsEstimator.SubPlays(new EnvelopeEvent { type = EnvelopeEventType.Stream }, EnvelopeStage.Release), Is.False);
        Assert.That(DpsEstimator.SubPlays(new EnvelopeEvent { type = EnvelopeEventType.Burst }, EnvelopeStage.Release), Is.True);
    }
}
