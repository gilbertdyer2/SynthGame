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

    ModuleInstance Module(ModuleKind kind, params (string id, float value)[] knobs) {
        ModuleDef def = tuning.GetModule(kind);
        var module = ModuleInstance.Create(def);
        foreach (var (id, value) in knobs)
            module.knobs[def.IndexOf(id)].value = value;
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
        float open = Style(Module(ModuleKind.Filter, (KnobIds.Cutoff, 1f))).sharpness;
        float closed = Style(Module(ModuleKind.Filter, (KnobIds.Cutoff, 0.1f))).sharpness;
        Assert.That(closed, Is.LessThan(open * 0.5f));
    }

    [Test]
    public void DistortionClipsAndAFilterAfterItSoftensTheClip() {
        var drive = (KnobIds.Drive, 5f);
        float distortionOnly = Style(Module(ModuleKind.Distortion, drive, (KnobIds.Mix, 1f))).drive;
        var filterThenDistortion = Style(Module(ModuleKind.Filter, (KnobIds.Cutoff, 0.1f)),
                                         Module(ModuleKind.Distortion, drive, (KnobIds.Mix, 1f)));
        var distortionThenFilter = Style(Module(ModuleKind.Distortion, drive, (KnobIds.Mix, 1f)),
                                         Module(ModuleKind.Filter, (KnobIds.Cutoff, 0.1f)));

        Assert.That(distortionOnly, Is.EqualTo(5f).Within(1e-4f));
        Assert.That(filterThenDistortion.drive, Is.EqualTo(5f).Within(1e-4f));
        Assert.That(distortionThenFilter.drive, Is.LessThan(filterThenDistortion.drive));
        // Distortion after the filter restores some of the corners the filter removed
        Assert.That(filterThenDistortion.sharpness, Is.GreaterThan(distortionThenFilter.sharpness));
    }

    [Test]
    public void CompressorFlattensTraceHeight() {
        var dry = Style();
        var squashed = Style(Module(ModuleKind.Compressor, (KnobIds.Ratio, 10f)));
        float dryRange = dry.HeightFor(1f) - dry.HeightFor(0.2f);
        float squashedRange = squashed.HeightFor(1f) - squashed.HeightFor(0.2f);
        Assert.That(squashedRange, Is.LessThan(dryRange * 0.2f));
    }

    [Test]
    public void ReverbLengthensTheAfterglow() {
        var wet = Style(Module(ModuleKind.Reverb, (KnobIds.Size, 3f), (KnobIds.Mix, 0.6f)));
        Assert.That(wet.persistence, Is.GreaterThan(TraceStyle.BasePersistence * 1.5f));
    }

    [Test]
    public void PhosphorDecaysToNothing() {
        Assert.That(NoteTrace.Phosphor(0f), Is.EqualTo(1f).Within(1e-5f));
        Assert.That(NoteTrace.Phosphor(0.3f), Is.LessThan(NoteTrace.Phosphor(0.1f)));
        Assert.That(NoteTrace.Phosphor(1f), Is.EqualTo(0f));
    }
}
