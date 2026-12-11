using NUnit.Framework;
using UnityEngine;

// The oscilloscope trace follows the patch: oscillators, pitch, detune, and rack effects in order
public class TraceStyleTests
{
    SynthTuning tuning;

    [SetUp]
    public void SetUp() {
        tuning = ScriptableObject.CreateInstance<SynthTuning>();
        RackLayout.DevFullRange = true;
    }

    [TearDown]
    public void TearDown() {
        RackLayout.DevFullRange = false;
        Object.DestroyImmediate(tuning);
    }

    // A module with its trade-off knob at a notch (0 = low end, 8 = high end)
    ModuleInstance Module(ModuleKind kind, int notch = 4) {
        var module = ModuleInstance.Create(tuning.GetModule(kind), Rarity.Common, tuning);
        module.knobs[0].notch = notch;
        return module;
    }

    TraceStyle Style(params ModuleInstance[] modules) {
        return TraceStyle.From(PatchStats.Compute(new SynthPatch().WithModules(modules), tuning));
    }

    [Test]
    public void DryPatchDrawsItsOscillatorsCleanly() {
        var patch = new SynthPatch();
        var stats = PatchStats.Compute(patch, tuning);
        var style = TraceStyle.From(stats);
        Assert.That(style.osc1, Is.EqualTo(stats.Voice.osc1));
        Assert.That(style.osc2, Is.EqualTo(stats.Voice.osc2));
        Assert.That(style.drive, Is.EqualTo(1f));
        Assert.That(style.compression, Is.EqualTo(0f));
        Assert.That(style.persistence, Is.EqualTo(TraceStyle.BasePersistence));
    }

    [Test]
    public void HigherPitchDrawsMoreCycles() {
        Assert.That(TraceStyle.CyclesFor(800f), Is.GreaterThan(TraceStyle.CyclesFor(330f)));
        Assert.That(TraceStyle.CyclesFor(330f), Is.GreaterThan(TraceStyle.CyclesFor(80f)));
    }

    [Test]
    public void ClosingTheFilterRoundsTheTrace() {
        float open = Style(Module(ModuleKind.Filter, 0)).sharpness;
        float closed = Style(Module(ModuleKind.Filter, 8)).sharpness;
        Assert.That(closed, Is.LessThan(open * 0.5f));
    }

    [Test]
    public void DistortionClipsAndAFilterAfterItSoftensTheClip() {
        // The high end of Grit: drive 6 at full mix
        float distortionOnly = Style(Module(ModuleKind.Distortion, 8)).drive;
        var filterThenDistortion = Style(Module(ModuleKind.Filter, 8), Module(ModuleKind.Distortion, 8));
        var distortionThenFilter = Style(Module(ModuleKind.Distortion, 8), Module(ModuleKind.Filter, 8));

        Assert.That(distortionOnly, Is.EqualTo(6f).Within(1e-4f));
        Assert.That(filterThenDistortion.drive, Is.EqualTo(6f).Within(1e-4f));
        Assert.That(distortionThenFilter.drive, Is.LessThan(filterThenDistortion.drive));
        // Distortion after the filter restores some of the corners the filter removed
        Assert.That(filterThenDistortion.sharpness, Is.GreaterThan(distortionThenFilter.sharpness));
    }

    [Test]
    public void CompressorFlattensTraceHeight() {
        var dry = Style();
        var squashed = Style(Module(ModuleKind.Compressor, 8));
        float dryRange = dry.HeightFor(1f) - dry.HeightFor(0.2f);
        float squashedRange = squashed.HeightFor(1f) - squashed.HeightFor(0.2f);
        Assert.That(squashedRange, Is.LessThan(dryRange * 0.2f));
    }

    [Test]
    public void ReverbLengthensTheAfterglow() {
        var wet = Style(Module(ModuleKind.Reverb, 8));
        Assert.That(wet.persistence, Is.GreaterThan(TraceStyle.BasePersistence * 1.5f));
    }

    [Test]
    public void PhosphorDecaysToNothing() {
        Assert.That(NoteTrace.Phosphor(0f), Is.EqualTo(1f).Within(1e-5f));
        Assert.That(NoteTrace.Phosphor(0.3f), Is.LessThan(NoteTrace.Phosphor(0.1f)));
        Assert.That(NoteTrace.Phosphor(1f), Is.EqualTo(0f));
    }
}
