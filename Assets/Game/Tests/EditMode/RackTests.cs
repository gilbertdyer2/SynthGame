using NUnit.Framework;
using UnityEngine;

// Rack structure, inventory moves, and knob windows (rolls, rarity, levels)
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
        return ModuleInstance.Create(tuning.GetModule(kind), rarity);
    }

    [Test]
    public void OnlyLfosCanSitInFrontOfTheSynth() {
        var rack = new Rack();
        Assert.That(rack.Insert(M(ModuleKind.Delay), 0), Is.False);
        Assert.That(rack.Insert(M(ModuleKind.Lfo), 0), Is.True);
        Assert.That(rack.synthIndex, Is.EqualTo(1));
        Assert.That(rack.IsSynth(1), Is.True);
        Assert.That(rack.Insert(M(ModuleKind.Delay), 2), Is.True);
        Assert.That(rack.ModuleAt(2).kind, Is.EqualTo(ModuleKind.Delay));
    }

    [Test]
    public void TheRackHoldsThreeModules() {
        var rack = new Rack();
        for (int i = 0; i < Rack.MaxModules; i++)
            Assert.That(rack.Insert(M(ModuleKind.Filter), rack.DeviceCount), Is.True);
        Assert.That(rack.Insert(M(ModuleKind.Filter), rack.DeviceCount), Is.False);
        Assert.That(rack.DeviceCount, Is.EqualTo(Rack.MaxModules + 1));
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
    public void RarityAndLevelsWidenKnobWindows() {
        KnobDef def = tuning.GetModule(ModuleKind.Delay).knobs[0];
        float common = tuning.KnobWidth(def, Rarity.Common, 0);
        Assert.That(tuning.KnobWidth(def, Rarity.Legendary, 0), Is.GreaterThan(common));
        Assert.That(tuning.KnobWidth(def, Rarity.Common, 2), Is.GreaterThan(common));

        var knob = new Knob { center = 0.3f };
        Vector2 narrow = knob.Range(def, common);
        Vector2 wide = knob.Range(def, tuning.KnobWidth(def, Rarity.Common, 2));
        Assert.That(wide.x, Is.LessThanOrEqualTo(narrow.x));
        Assert.That(wide.y, Is.GreaterThanOrEqualTo(narrow.y));
    }

    [Test]
    public void RolledWindowsAndValuesStayInsideTheKnobsSpan() {
        var rng = new System.Random(7);
        foreach (ModuleDef def in tuning.modules) {
            for (int n = 0; n < 50; n++) {
                var module = ModuleInstance.Roll(def, (Rarity)(n % 4), rng, tuning);
                for (int i = 0; i < def.knobs.Length; i++) {
                    KnobDef k = def.knobs[i];
                    Vector2 range = module.knobs[i].Range(k, tuning.KnobWidth(k, module.rarity, 0));
                    Assert.That(range.x, Is.GreaterThanOrEqualTo(k.min - 1e-4f), def.displayName + " " + k.id);
                    Assert.That(range.y, Is.LessThanOrEqualTo(k.max + 1e-4f), def.displayName + " " + k.id);
                    Assert.That(module.knobs[i].value, Is.InRange(range.x - 1e-4f, range.y + 1e-4f), def.displayName + " " + k.id);
                }
            }
        }
    }

    [Test]
    public void SteppedKnobsOnlyExposeWholeSteps() {
        KnobDef wave = tuning.GetModule(ModuleKind.Lfo).knobs[2];
        for (float center = 0f; center <= 1f; center += 0.05f) {
            Vector2 range = new Knob { center = center }.Range(wave, tuning.KnobWidth(wave, Rarity.Common, 0));
            Assert.That(range.x, Is.EqualTo(Mathf.Round(range.x)).Within(1e-4f));
            Assert.That(range.y, Is.EqualTo(Mathf.Round(range.y)).Within(1e-4f));
            Assert.That(range.y, Is.GreaterThanOrEqualTo(range.x));
        }
    }

    [Test]
    public void TurningAKnobIsClampedToItsWindow() {
        var patch = new SynthPatch().WithModules(M(ModuleKind.Delay));
        DeviceSlot delay = RackLayout.Build(patch, tuning).devices[1];
        Vector2 range = delay.Range(0);
        delay.Set(0, 99f);
        Assert.That(delay.Base(0), Is.EqualTo(range.y).Within(1e-5f));
        Assert.That(patch.rack.modules[0].knobs[0].value, Is.EqualTo(range.y).Within(1e-5f), "edits write through to the patch");
    }

    [Test]
    public void ChangingShapeResetsTheSynthKnobs() {
        var patch = new SynthPatch { shape = EnvelopeShapeKind.Pad }.With(KnobIds.Release, 1.2f);
        Assert.That(RackLayout.Build(patch, tuning).Synth.Live(KnobIds.Release, 0f), Is.EqualTo(1.2f).Within(1e-4f));
        patch.shape = EnvelopeShapeKind.Swell;
        float swellRelease = RackLayout.Build(patch, tuning).Synth.Live(KnobIds.Release, 0f);
        Assert.That(swellRelease, Is.EqualTo(tuning.GetShape(EnvelopeShapeKind.Swell).release).Within(1e-4f));
    }

    [Test]
    public void ClonedPatchesShareNoModuleState() {
        var patch = new SynthPatch().WithModules(M(ModuleKind.Delay));
        var copy = patch.Clone();
        copy.rack.modules[0].knobs[0].value = 0.42f;
        copy.rack.modules[0].level = 2;
        Assert.That(patch.rack.modules[0].knobs[0].value, Is.Not.EqualTo(0.42f));
        Assert.That(patch.rack.modules[0].level, Is.EqualTo(0));
    }
}
