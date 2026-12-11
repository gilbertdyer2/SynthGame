using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// The Signal Stages rules: how the rack is read into stages (StageProgram)
public class SignalStageTests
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

    // Knobs are notched: a stage module's own knob goes to the notch nearest the value; values a
    // classic module's trade-off knob drives pick the notch that comes closest to all of them
    ModuleInstance Module(ModuleKind kind, params (string id, float value)[] values) {
        ModuleDef def = tuning.GetModule(kind);
        var module = ModuleInstance.Create(def, Rarity.Common, tuning);
        var wanted = new List<(ParamDef p, float v)>();
        foreach (var (id, value) in values) {
            int i = def.IndexOf(id);
            ParamDef p = def.Param(id);
            if (p != null)
                wanted.Add((p, value));
            else if (i >= 0)
                module.knobs[i].notch = def.knobs[i].NearestNotch(value, tuning.knobNotches);
        }
        if (wanted.Count > 0) {
            int count = def.knobs[0].NotchCount(tuning.knobNotches), best = 0;
            float bestError = float.MaxValue;
            for (int n = 0; n < count; n++) {
                float error = 0f;
                foreach (var (p, v) in wanted) {
                    float span = Mathf.Max(1e-4f, Mathf.Abs(p.high - p.low));
                    float e = (p.Value(n / (count - 1f), Rarity.Common) - v) / span;
                    error += e * e;
                }
                if (error < bestError - 1e-6f) {
                    bestError = error;
                    best = n;
                }
            }
            module.knobs[0].notch = best;
        }
        return module;
    }

    RackLayout Chain(params ModuleInstance[] modules) {
        var patch = new SynthPatch();
        patch.rack.capacity = tuning.stageSlots;
        patch.WithModules(modules);
        RackLayout layout = RackLayout.Build(patch, tuning);
        layout.StageRules = true;
        return layout;
    }

    List<SignalSpec> Play(RackLayout layout, float envelopeLevel = 1f) {
        SignalSpec seed = StageProgram.Root(10f, 0f, 1f, 16f, 9f, 0.15f, 0);
        var ctx = new StageContext { isRoot = true, envelopeLevel = envelopeLevel };
        return StageProgram.Build(layout, StageProgram.FirstDevice(layout), seed, ctx, tuning);
    }

    List<SignalSpec> Fire(RackLayout layout, SignalSpec parent, float age = 0f) {
        Assert.That(parent.hooks.Count, Is.GreaterThan(0), "signal has no hook");
        return StageProgram.Spawn(layout, parent, parent.hooks[0], age, tuning);
    }

    [Test]
    public void ASpawnEndsTheStageAndHandsTheRestToItsChildren() {
        var layout = Chain(Module(ModuleKind.Reverb), Module(ModuleKind.Distortion));
        var notes = Play(layout);

        Assert.That(notes.Count, Is.EqualTo(1));
        Assert.That(notes[0].damage, Is.EqualTo(10f), "Distortion is right of the Spawn, so the note doesn't get it");
        Assert.That(notes[0].hooks[0].hook, Is.EqualTo(SignalHook.Hit));

        var pools = Fire(layout, notes[0]);
        Assert.That(pools.Count, Is.EqualTo(1));
        Assert.That(pools[0].kind, Is.EqualTo(SignalKind.Pool));
        Assert.That(pools[0].depth, Is.EqualTo(1));
        Assert.That(pools[0].harsh, Is.True, "the pool got the Distortion");

        var plain = Fire(Chain(Module(ModuleKind.Reverb)), Play(Chain(Module(ModuleKind.Reverb)))[0]);
        Assert.That(pools[0].damage, Is.GreaterThan(plain[0].damage));
    }

    [Test]
    public void DistortionBeforeTheSpawnHitsHarderWithTheNote() {
        var notes = Play(Chain(Module(ModuleKind.Distortion), Module(ModuleKind.Reverb)));
        Assert.That(notes[0].damage, Is.GreaterThan(10f));
    }

    [Test]
    public void ASplitBeforeASpawnGivesEveryCopyTheHook() {
        var notes = Play(Chain(Module(ModuleKind.Chorus, (KnobIds.Voices, 3f)), Module(ModuleKind.Reverb)));
        Assert.That(notes.Count, Is.EqualTo(3));
        foreach (var note in notes)
            Assert.That(note.HasHook(SignalHook.Hit), Is.True);
        Assert.That(notes[0].angle, Is.LessThan(notes[2].angle), "voices fan across the spread");
    }

    [Test]
    public void ASplitAfterASpawnSplitsTheStillChildrenOntoAnArc() {
        var layout = Chain(Module(ModuleKind.Reverb, (KnobIds.Size, 2f)), Module(ModuleKind.Chorus, (KnobIds.Voices, 3f)));
        var notes = Play(layout);
        Assert.That(notes.Count, Is.EqualTo(1));

        var pools = Fire(layout, notes[0]);
        Assert.That(pools.Count, Is.EqualTo(3));
        Assert.That(pools[0].offset, Is.Not.EqualTo(pools[2].offset));
        Assert.That(pools[1].radius, Is.LessThan(2f), "split pools are smaller");
    }

    [Test]
    public void GateAndClockChangeWhenTheSpawnFires() {
        Assert.That(Play(Chain(Module(ModuleKind.Gate), Module(ModuleKind.Reverb)))[0].hooks[0].hook, Is.EqualTo(SignalHook.End));

        var clocked = Play(Chain(Module(ModuleKind.Clock, (KnobIds.Division, 2f)), Module(ModuleKind.Reverb)))[0].hooks[0];
        Assert.That(clocked.hook, Is.EqualTo(SignalHook.Beat));
        Assert.That(clocked.division, Is.EqualTo(2));

        Assert.That(Play(Chain(Module(ModuleKind.Arpeggiator)))[0].hooks[0].hook, Is.EqualTo(SignalHook.Beat), "the Arpeggiator listens to the beat by itself");
    }

    [Test]
    public void AModifierInTheLastSlotWrapsToTheFirst() {
        var layout = Chain(Module(ModuleKind.Reverb), Module(ModuleKind.Gate));
        Assert.That(Play(layout)[0].hooks[0].hook, Is.EqualTo(SignalHook.End));
        Assert.That(layout.ModTarget(layout.devices[2]), Is.SameAs(layout.devices[1]));
    }

    [Test]
    public void TheClassicRackDoesNotWrapModifiers() {
        var patch = new SynthPatch().WithModules(Module(ModuleKind.Delay), Module(ModuleKind.Lfo));
        RackLayout layout = RackLayout.Build(patch, tuning);
        Assert.That(layout.ModTarget(layout.devices[2]), Is.Null);
    }

    [Test]
    public void GateNextToANonSpawnDoesNothing() {
        var layout = Chain(Module(ModuleKind.Gate), Module(ModuleKind.Filter));
        Assert.That(Play(layout)[0].hooks, Is.Empty);
        Assert.That(StageProgram.DescribeModifiers(layout)[0], Does.Contain("does nothing"));
    }

    [Test]
    public void FeedbackRunsTheRackAgainOnce() {
        var once = Play(Chain(Module(ModuleKind.Filter, (KnobIds.Cutoff, 0f))))[0];
        var twice = Play(Chain(Module(ModuleKind.Filter, (KnobIds.Cutoff, 0f)), Module(ModuleKind.Feedback)))[0];
        Assert.That(once.pierce, Is.EqualTo(tuning.filterMaxPierce));
        Assert.That(twice.pierce, Is.EqualTo(tuning.filterMaxPierce * 2));
        Assert.That(twice.looped, Is.True);
    }

    [Test]
    public void FeedbackAfterASpawnLetsThePoolsSpawnPoolsOnce() {
        var layout = Chain(Module(ModuleKind.Reverb), Module(ModuleKind.Feedback));
        SignalSpec signal = Play(layout)[0];
        int depth = 0;
        while (signal.hooks.Count > 0 && depth < 10) {
            var children = Fire(layout, signal);
            if (children.Count == 0)
                break;
            signal = children[0];
            depth = signal.depth;
        }
        // The pool loops back to the Reverb and makes pools of its own; those inherit that their
        // parent looped, so they end the chain
        Assert.That(depth, Is.EqualTo(2));
    }

    [Test]
    public void ChildrenArePaidForByTheParent() {
        var layout = Chain(Module(ModuleKind.Delay, (KnobIds.Feedback, 0.5f), (KnobIds.Mix, 0.8f)));
        var echoes = Fire(layout, Play(layout)[0]);
        Assert.That(echoes.Count, Is.GreaterThan(1));
        Assert.That(echoes[0].damage, Is.LessThan(10f));
        for (int i = 1; i < echoes.Count; i++) {
            Assert.That(echoes[i].damage, Is.LessThan(echoes[i - 1].damage));
            Assert.That(echoes[i].delay, Is.GreaterThan(echoes[i - 1].delay));
        }
    }

    [Test]
    public void GainAddsUpAndClipsAboveZero() {
        Assert.That(StageProgram.Clipping(Chain(Module(ModuleKind.Reverb)), tuning), Is.False);
        var loud = Chain(Module(ModuleKind.Distortion), Module(ModuleKind.Reverb), Module(ModuleKind.Delay));
        Assert.That(StageProgram.GainDb(loud, tuning), Is.EqualTo(2f).Within(0.01f));
        Assert.That(StageProgram.Clipping(loud, tuning), Is.True);
        var tamed = Chain(Module(ModuleKind.Distortion), Module(ModuleKind.Compressor), Module(ModuleKind.Reverb), Module(ModuleKind.Delay));
        Assert.That(StageProgram.Clipping(tamed, tuning), Is.False, "a Compressor buys headroom");
    }

    [Test]
    public void EnvelopeDrivesTheNextKnobByTheParentsAge() {
        var layout = Chain(Module(ModuleKind.Envelope, (KnobIds.Depth, 1f), (KnobIds.Time, 1f)), Module(ModuleKind.Reverb));
        SignalSpec note = Play(layout)[0];
        float fresh = Fire(layout, note, 0f)[0].radius;
        float old = Fire(layout, note, 5f)[0].radius;
        // A fresh child pushes the Reverb's Linger knob to the top of its window, an old one to the bottom
        ParamDef size = tuning.GetModule(ModuleKind.Reverb).Param(KnobIds.Size);
        Assert.That(fresh, Is.EqualTo(size.high).Within(0.01f));
        Assert.That(old, Is.EqualTo(size.low).Within(0.01f));
    }

    [Test]
    public void NoteModulesChangeStillSignalsToo() {
        var layout = Chain(Module(ModuleKind.Reverb, (KnobIds.Size, 2f)), Module(ModuleKind.Spatial, (KnobIds.Pan, 1f)), Module(ModuleKind.Phaser));
        var pool = Fire(layout, Play(layout)[0])[0];
        Assert.That(pool.drift, Is.GreaterThan(0f), "Spatial makes a pool drift");
        Assert.That(pool.seekRadius, Is.GreaterThan(0f), "Phaser makes it creep");
    }

    [Test]
    public void DescribeReadsTheRackAsStages() {
        var lines = StageProgram.Describe(Chain(Module(ModuleKind.Filter), Module(ModuleKind.Reverb), Module(ModuleKind.Delay)), tuning);
        Assert.That(lines.Count, Is.EqualTo(3));
        Assert.That(lines[0].kind, Is.EqualTo(SignalKind.Note));
        Assert.That(lines[0].trigger, Does.Contain("Reverb makes pools"));
        Assert.That(lines[1].kind, Is.EqualTo(SignalKind.Pool));
        Assert.That(lines[2].kind, Is.EqualTo(SignalKind.Echo));
    }

    [Test]
    public void EveryModuleKindHasADefAndARole() {
        foreach (ModuleKind kind in System.Enum.GetValues(typeof(ModuleKind))) {
            Assert.That(tuning.GetModule(kind), Is.Not.Null, kind.ToString());
            StageRoles.Of(kind);
        }
        Assert.That(StageRoles.Of(ModuleKind.Feedback), Is.EqualTo(ModuleRole.Routing));
    }
}
