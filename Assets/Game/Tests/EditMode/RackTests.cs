using NUnit.Framework;
using UnityEngine;

// Rack structure, the case (inventory, merging, salvage), notched knob windows, hotswaps,
// found synths and the Mod Wheel's aim
public class RackTests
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

    ModuleInstance M(ModuleKind kind, Rarity rarity = Rarity.Common) {
        return ModuleInstance.Create(tuning.GetModule(kind), rarity, tuning);
    }

    // ---------------------------------------------------------------- structure

    [Test]
    public void OnlyModulatorsCanSitInFrontOfTheSynth() {
        var rack = new Rack();
        Assert.That(rack.Insert(M(ModuleKind.Delay), 0), Is.False);
        Assert.That(rack.Insert(M(ModuleKind.Lfo), 0), Is.True);
        Assert.That(rack.Insert(M(ModuleKind.Envelope), 0), Is.True);
        Assert.That(rack.synthIndex, Is.EqualTo(2));
        Assert.That(rack.IsSynth(2), Is.True);
        Assert.That(rack.Insert(M(ModuleKind.Delay), 3), Is.True);
        Assert.That(rack.ModuleAt(3).kind, Is.EqualTo(ModuleKind.Delay));
    }

    [Test]
    public void TheRackHoldsThreeModulesUntilTheExtraSlotReward() {
        var rack = new Rack();
        for (int i = 0; i < Rack.DefaultCapacity; i++)
            Assert.That(rack.Insert(M(ModuleKind.Filter), rack.DeviceCount), Is.True);
        Assert.That(rack.Insert(M(ModuleKind.Filter), rack.DeviceCount), Is.False);

        rack.capacity = Rack.ClassicMaxCapacity;
        Assert.That(rack.Insert(M(ModuleKind.Filter), rack.DeviceCount), Is.True);
        Assert.That(rack.DeviceCount, Is.EqualTo(Rack.ClassicMaxCapacity + 1));
        Assert.That(rack.Clone().capacity, Is.EqualTo(Rack.ClassicMaxCapacity));
    }

    [Test]
    public void MovingReordersAndRefusesToPutAnEffectBeforeTheSynth() {
        var rack = new Rack();
        var delay = M(ModuleKind.Delay);
        var dist = M(ModuleKind.Distortion);
        rack.Insert(delay, 1);
        rack.Insert(dist, 2);

        Assert.That(rack.Move(1, 3), Is.True);   // delay to the end
        Assert.That(rack.ModuleAt(1), Is.SameAs(dist));
        Assert.That(rack.ModuleAt(2), Is.SameAs(delay));

        Assert.That(rack.Move(2, 0), Is.False);  // delay in front of the synth
        Assert.That(rack.ModuleAt(2), Is.SameAs(delay));
        Assert.That(rack.synthIndex, Is.EqualTo(0));
    }

    [Test]
    public void AnLfoCanMoveAcrossTheSynth() {
        var rack = new Rack();
        var lfo = M(ModuleKind.Lfo);
        rack.Insert(lfo, 1);
        Assert.That(rack.Move(1, 0), Is.True);
        Assert.That(rack.synthIndex, Is.EqualTo(1));
        Assert.That(rack.ModuleAt(0), Is.SameAs(lfo));
    }

    // ---------------------------------------------------------------- case

    [Test]
    public void StashAndEquipMoveModulesBetweenRackAndInventory() {
        var rack = new Rack();
        var inventory = new ModuleInventory();
        var delay = M(ModuleKind.Delay);
        rack.Insert(delay, 1);

        Assert.That(RackEditing.Stash(rack, 1, inventory), Is.True);
        Assert.That(rack.modules, Is.Empty);
        Assert.That(inventory.Get(0), Is.SameAs(delay));

        Assert.That(RackEditing.Equip(inventory, 0, rack, 0), Is.False, "effects can't go in front of the synth");
        Assert.That(RackEditing.Equip(inventory, 0, rack, 1), Is.True);
        Assert.That(inventory.Count, Is.EqualTo(0));
        Assert.That(rack.ModuleAt(1), Is.SameAs(delay));
    }

    [Test]
    public void SwappingInFromTheInventoryExchangesModules() {
        var rack = new Rack();
        var inventory = new ModuleInventory();
        var delay = M(ModuleKind.Delay);
        var reverb = M(ModuleKind.Reverb);
        rack.Insert(delay, 1);
        inventory.Add(reverb);

        Assert.That(RackEditing.SwapIn(inventory, 0, rack, 1), Is.True);
        Assert.That(rack.ModuleAt(1), Is.SameAs(reverb));
        Assert.That(inventory.Get(0), Is.SameAs(delay));
    }

    [Test]
    public void TheInventoryHasLimitedSlots() {
        var inventory = new ModuleInventory();
        for (int i = 0; i < inventory.Capacity; i++)
            Assert.That(inventory.Add(M(ModuleKind.Chorus)), Is.True);
        Assert.That(inventory.IsFull, Is.True);
        Assert.That(inventory.Add(M(ModuleKind.Chorus)), Is.False);
    }

    [Test]
    public void TwoMatchingModulesMergeOneRarityUpKeepingTheWiderWindow() {
        var inventory = new ModuleInventory();
        var a = M(ModuleKind.Delay, Rarity.Rare);
        var b = M(ModuleKind.Delay, Rarity.Rare);
        b.knobs[0].Widen(+1, 9, 7);
        inventory.Add(a);
        inventory.Add(b);
        inventory.Add(M(ModuleKind.Delay, Rarity.Common));

        Assert.That(inventory.Merge(2, 0), Is.False, "different rarities don't merge");
        Assert.That(inventory.Merge(1, 0), Is.True);
        Assert.That(inventory.Get(1), Is.Null);
        Assert.That(a.rarity, Is.EqualTo(Rarity.Epic));
        Assert.That(a.knobs[0].width, Is.EqualTo(tuning.windowNotches + 1));
        Assert.That(ModuleInventory.CanMerge(M(ModuleKind.Delay, Rarity.Legendary), M(ModuleKind.Delay, Rarity.Legendary)), Is.False);
    }

    [Test]
    public void SalvageTurnsModulesIntoSpareParts() {
        var inventory = new ModuleInventory();
        inventory.Add(M(ModuleKind.Chorus, Rarity.Epic));
        Assert.That(inventory.Salvage(0), Is.EqualTo(3));
        Assert.That(inventory.spareParts, Is.EqualTo(3));
        Assert.That(inventory.Count, Is.EqualTo(0));
    }

    // ---------------------------------------------------------------- notches and windows

    [Test]
    public void AFreshKnobExposesFiveOfNineNotchesAroundItsDefault() {
        KnobDef echoes = tuning.GetModule(ModuleKind.Delay).knobs[0];
        Knob knob = M(ModuleKind.Delay).knobs[0];
        Assert.That(echoes.NotchCount(tuning.knobNotches), Is.EqualTo(9));
        Assert.That(knob.width, Is.EqualTo(5));
        Assert.That(knob.notch, Is.EqualTo(4));
        Assert.That(knob.lo, Is.EqualTo(2));
    }

    [Test]
    public void KnobDefaultsSitOnTheMiddleNotchWithEvenStepsEitherSide() {
        var def = new KnobDef { min = 0.1f, max = 1.5f, defaultValue = 0.4f };
        Assert.That(def.NotchValue(0, 9), Is.EqualTo(0.1f).Within(1e-5f));
        Assert.That(def.NotchValue(4, 9), Is.EqualTo(0.4f).Within(1e-5f));
        Assert.That(def.NotchValue(8, 9), Is.EqualTo(1.5f).Within(1e-5f));
        Assert.That(def.NotchValue(2, 9), Is.EqualTo(0.25f).Within(1e-5f));
        Assert.That(def.NotchValue(6, 9), Is.EqualTo(0.95f).Within(1e-5f));
        Assert.That(def.NearestNotch(1.2f, 9), Is.EqualTo(7));
    }

    [Test]
    public void DetuneNotchesWalkUpTheNamedRoughnessPoints() {
        var defs = SynthKnobs.Defs(tuning.GetShape(EnvelopeShapeKind.Pluck), tuning);
        KnobDef detune = System.Array.Find(defs, d => d.id == KnobIds.Detune);
        foreach (DetuneNotch notch in System.Enum.GetValues(typeof(DetuneNotch)))
            Assert.That(detune.NotchValue((int)notch * 2, tuning.knobNotches), Is.EqualTo(DetuneInfo.ToCents(notch)));
    }

    [Test]
    public void WideningGrowsTheWindowOneNotchAtATimeUpToTheMax() {
        var knob = Knob.Centered("x", 4, 5, 9);
        Assert.That(knob.Widen(-1, 9, 7), Is.True);
        Assert.That(knob.lo, Is.EqualTo(1));
        Assert.That(knob.Widen(+1, 9, 7), Is.True);
        Assert.That(knob.Hi, Is.EqualTo(7));
        Assert.That(knob.width, Is.EqualTo(7));
        Assert.That(knob.Widen(+1, 9, 7), Is.False, "seven notches is the widest");

        var edge = Knob.Centered("y", 0, 5, 9);
        Assert.That(edge.CanWiden(-1, 9, 7), Is.False, "can't widen past the end of the span");
    }

    [Test]
    public void RolledWindowsAndSettingsStayInsideTheKnobsSpan() {
        var rng = new System.Random(7);
        foreach (ModuleDef def in ModuleDef.Defaults()) {
            for (int n = 0; n < 50; n++) {
                var module = ModuleInstance.Roll(def, (Rarity)(n % 4), rng, tuning);
                for (int k = 0; k < def.knobs.Length; k++) {
                    Knob knob = module.knobs[k];
                    Assert.That(knob.lo, Is.GreaterThanOrEqualTo(0), def.displayName);
                    Assert.That(knob.Hi, Is.LessThan(def.knobs[k].NotchCount(tuning.knobNotches)), def.displayName);
                    Assert.That(knob.notch, Is.InRange(knob.lo, knob.Hi), def.displayName);
                }
                if (def.kind == ModuleKind.Lfo)
                    Assert.That(module.wave, Is.InRange(0, 3));
            }
        }
    }

    [Test]
    public void SettingAKnobIsClampedToItsWindow() {
        var patch = new SynthPatch().WithModules(M(ModuleKind.Delay));
        DeviceSlot delay = RackLayout.Build(patch, tuning).devices[1];
        Vector2Int window = delay.Window(0);
        delay.SetNotch(0, 99);
        Assert.That(delay.BaseNotch(0), Is.EqualTo(window.y));
        Assert.That(patch.rack.modules[0].knobs[0].notch, Is.EqualTo(window.y), "edits write through to the patch");
    }

    [Test]
    public void TheTradeOffKnobMovesItsHiddenParametersBetweenTheirEnds() {
        ModuleDef delay = tuning.GetModule(ModuleKind.Delay);
        var low = M(ModuleKind.Delay);
        var high = M(ModuleKind.Delay);
        low.knobs[0] = new Knob { id = low.knobs[0].id, lo = 0, width = 5, notch = 0 };
        high.knobs[0] = new Knob { id = high.knobs[0].id, lo = 4, width = 5, notch = 8 };
        DeviceSlot a = RackLayout.Build(new SynthPatch().WithModules(low), tuning).devices[1];
        DeviceSlot b = RackLayout.Build(new SynthPatch().WithModules(high), tuning).devices[1];

        Assert.That(a.Param(KnobIds.Repeats, 0f), Is.EqualTo(delay.Param(KnobIds.Repeats).low));
        Assert.That(b.Param(KnobIds.Repeats, 0f), Is.EqualTo(delay.Param(KnobIds.Repeats).high));
        Assert.That(a.Param(KnobIds.Mix, 0f), Is.GreaterThan(b.Param(KnobIds.Mix, 0f)), "one strong echo vs many faint ones");
        Assert.That(a.Live(KnobIds.Mix, 0f), Is.EqualTo(a.Param(KnobIds.Mix, 0f)), "Live falls back to parameters");
    }

    [Test]
    public void RarerModulesHaveStrongerParameters() {
        DeviceSlot common = RackLayout.Build(new SynthPatch().WithModules(M(ModuleKind.Reverb)), tuning).devices[1];
        DeviceSlot epic = RackLayout.Build(new SynthPatch().WithModules(M(ModuleKind.Reverb, Rarity.Epic)), tuning).devices[1];
        Assert.That(epic.Param(KnobIds.Size, 0f), Is.GreaterThan(common.Param(KnobIds.Size, 0f)));
        Assert.That(tuning.ModReach(Rarity.Epic), Is.GreaterThan(tuning.ModReach(Rarity.Common)));
    }

    [Test]
    public void ChangingShapeResetsTheSynthKnobs() {
        var patch = new SynthPatch { shape = EnvelopeShapeKind.Pad }.With(KnobIds.Release, 1.2f);
        DeviceSlot synth = RackLayout.Build(patch, tuning).Synth;
        int release = synth.IndexOf(KnobIds.Release);
        Assert.That(synth.Live(KnobIds.Release, 0f), Is.EqualTo(synth.ValueAt(release, synth.defs[release].NearestNotch(1.2f, 9))).Within(1e-4f));
        patch.shape = EnvelopeShapeKind.Swell;
        float swellRelease = RackLayout.Build(patch, tuning).Synth.Live(KnobIds.Release, 0f);
        Assert.That(swellRelease, Is.EqualTo(tuning.GetShape(EnvelopeShapeKind.Swell).release).Within(1e-4f));
    }

    [Test]
    public void ClonedPatchesShareNoModuleState() {
        var patch = new SynthPatch().WithModules(M(ModuleKind.Delay));
        var copy = patch.Clone();
        copy.rack.modules[0].knobs[0].notch = 6;
        copy.rack.modules[0].rarity = Rarity.Epic;
        Assert.That(patch.rack.modules[0].knobs[0].notch, Is.EqualTo(4));
        Assert.That(patch.rack.modules[0].rarity, Is.EqualTo(Rarity.Common));
    }

    [Test]
    public void AModuleSavedBeforeTradeOffKnobsIsLaidOutAgain() {
        var old = new ModuleInstance { kind = ModuleKind.Filter, knobs = new[] { new Knob { id = "cutoff" }, new Knob { id = "resonance" } } };
        DeviceSlot slot = RackLayout.Build(new SynthPatch().WithModules(old), tuning).devices[1];
        Assert.That(slot.knobs.Length, Is.EqualTo(1));
        Assert.That(slot.knobs[0].LaidOut, Is.True);
    }

    // ---------------------------------------------------------------- hotswap

    [Test]
    public void AHotswapCanStashInsertAnywhereOrReplace() {
        var patch = new SynthPatch().WithModules(M(ModuleKind.Delay));
        var inventory = new ModuleInventory();
        var options = Hotswap.OptionsFor(patch.rack, M(ModuleKind.Filter));
        Assert.That(options[0].action, Is.EqualTo(HotswapAction.Stash));
        Assert.That(options.FindAll(o => o.action == HotswapAction.Insert).Count, Is.EqualTo(2), "after the synth or after the delay");
        Assert.That(options.FindAll(o => o.action == HotswapAction.Replace).Count, Is.EqualTo(1));

        var filter = M(ModuleKind.Filter);
        var insertFirst = options.Find(o => o.action == HotswapAction.Insert && o.gap == 1);
        Assert.That(Hotswap.Apply(patch, inventory, filter, insertFirst, out _), Is.True);
        Assert.That(patch.rack.ModuleAt(1), Is.SameAs(filter), "the new part goes where you chose");
        Assert.That(patch.rack.ModuleAt(2).kind, Is.EqualTo(ModuleKind.Delay), "the rest keep their order");

        var reverb = M(ModuleKind.Reverb);
        Assert.That(Hotswap.Apply(patch, inventory, reverb, new HotswapOption { action = HotswapAction.Replace, device = 2 }, out var displaced), Is.True);
        Assert.That(displaced, Is.Null);
        Assert.That(inventory.Get(0).kind, Is.EqualTo(ModuleKind.Delay), "the replaced module goes to the case");
    }

    [Test]
    public void AHotswapIntoAFullCaseLeavesThePartOnTheGround() {
        var patch = new SynthPatch().WithModules(M(ModuleKind.Delay));
        var inventory = new ModuleInventory();
        for (int i = 0; i < inventory.Capacity; i++)
            inventory.Add(M(ModuleKind.Chorus));

        var filter = M(ModuleKind.Filter);
        Hotswap.Apply(patch, inventory, filter, new HotswapOption { action = HotswapAction.Stash }, out var stashed);
        Assert.That(stashed, Is.SameAs(filter));
        Hotswap.Apply(patch, inventory, filter, new HotswapOption { action = HotswapAction.Replace, device = 1 }, out var replaced);
        Assert.That(replaced.kind, Is.EqualTo(ModuleKind.Delay));
    }

    [Test]
    public void AFoundSynthCanBePlayedAndTheOldOneGoesToTheCase() {
        var rng = new System.Random(3);
        var patch = new SynthPatch { synthName = "Starter" };
        RackLayout.Build(patch, tuning);
        var inventory = new ModuleInventory();
        SynthUnit found = SynthUnit.Roll(rng, tuning, EnvelopeShapeKind.Swell, 1f);
        Assert.That(found.Drifting, Is.True);
        Assert.That(found.shape, Is.EqualTo(EnvelopeShapeKind.Swell));

        Assert.That(Hotswap.Apply(patch, inventory, found, new HotswapOption { action = HotswapAction.EquipSynth }, out SynthUnit left), Is.True);
        Assert.That(left, Is.Null);
        Assert.That(patch.shape, Is.EqualTo(EnvelopeShapeKind.Swell));
        Assert.That(patch.synth.drift.on, Is.True);
        Assert.That(inventory.GetSynth(0).name, Is.EqualTo("Starter"));
        Assert.That(RackLayout.Build(patch, tuning).Synth.knobs[0].LaidOut, Is.True);
    }

    [Test]
    public void TheSynthCanBeTakenOutAndAFoundOneIsPlayedWithNothingToStash() {
        var patch = new SynthPatch { synthName = "Starter", shape = EnvelopeShapeKind.Pad };
        var inventory = new ModuleInventory();
        SynthUnit taken = SynthUnit.TakeFrom(patch);
        Assert.That(taken.name, Is.EqualTo("Starter"));
        Assert.That(taken.shape, Is.EqualTo(EnvelopeShapeKind.Pad));
        Assert.That(patch.HasSynth, Is.False);
        Assert.That(patch.Clone().HasSynth, Is.False, "a copy has no synth either");
        Assert.That(SynthUnit.TakeFrom(patch), Is.Null, "nothing more to take");

        SynthUnit found = SynthUnit.Roll(new System.Random(3), tuning, EnvelopeShapeKind.Swell, 0f);
        Assert.That(Hotswap.Apply(patch, inventory, found, new HotswapOption { action = HotswapAction.EquipSynth }, out SynthUnit left), Is.True);
        Assert.That(left, Is.Null);
        Assert.That(patch.HasSynth, Is.True);
        Assert.That(patch.shape, Is.EqualTo(EnvelopeShapeKind.Swell));
        Assert.That(inventory.GetSynth(0), Is.Null, "no synth was playing, so none goes to the case");
    }

    [Test]
    public void ClockGateAndArpeggiatorDontDropInARun() {
        var kinds = RunWorkshop.DroppedKinds;
        Assert.That(kinds, Has.No.Member(ModuleKind.Clock));
        Assert.That(kinds, Has.No.Member(ModuleKind.Gate));
        Assert.That(kinds, Has.No.Member(ModuleKind.Arpeggiator));
        Assert.That(kinds, Has.Member(ModuleKind.Delay));
        Assert.That(kinds.Count, Is.EqualTo(System.Enum.GetValues(typeof(ModuleKind)).Length - 3));
    }

    [Test]
    public void TheRackCanBeEditedAnywhereByDefault() {
        Assert.That(RackRules.DevEditAnywhere, Is.True);
    }

    [Test]
    public void FoundSynthsRollTheirShapeUnlessAskedToKeepIt() {
        var rng = new System.Random(11);
        var shapes = new System.Collections.Generic.HashSet<EnvelopeShapeKind>();
        for (int i = 0; i < 40; i++)
            shapes.Add(SynthUnit.Roll(rng, tuning, null, 0f).shape);
        Assert.That(shapes.Count, Is.EqualTo(3));
    }

    // ---------------------------------------------------------------- mod wheel

    [Test]
    public void TheModWheelsAimCyclesThroughEveryKnobAndFollowsItsModule() {
        var delay = M(ModuleKind.Delay);
        var patch = new SynthPatch().WithModules(delay).WithWheel(M(ModuleKind.Lfo), KnobIds.Detune);
        RackLayout layout = RackLayout.Build(patch, tuning);
        Assert.That(ModWheel.AimLabel(patch, layout), Is.EqualTo("Synth: Detune"));

        for (int i = 0; i < 10 && !delay.wheelTarget; i++)
            ModWheel.CycleAim(patch, layout);
        Assert.That(delay.wheelTarget, Is.True);
        Assert.That(patch.synth.wheelKnob, Is.Empty, "only one knob is aimed at");

        patch.rack.Insert(M(ModuleKind.Filter), 1);   // reorder around it
        layout = RackLayout.Build(patch, tuning);
        Assert.That(layout.WheelTarget(patch, out int knob), Is.SameAs(layout.devices[2]));
        Assert.That(knob, Is.EqualTo(0));
    }
}
