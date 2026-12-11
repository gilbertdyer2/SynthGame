using System.Collections.Generic;

// What can happen when you pick a part up mid-run (a "hotswap"): stash it in the case, or put
// it straight into the rack: into a free slot at any position, or in place of a module that's
// there (which goes to the case). A synth either goes to the case or replaces the playing one
// (or is simply played, when no synth is equipped).
// Reordering everything else waits for a workbench. Anything the case can't hold is handed
// back as `displaced` so the caller can leave it on the ground.
public enum HotswapAction { Stash, Insert, Replace, EquipSynth }

public struct HotswapOption
{
    public HotswapAction action;
    public int gap;      // Insert: insert position in the rack
    public int device;   // Replace: the device to replace

    public override string ToString() => action + (action == HotswapAction.Insert ? " @" + gap : action == HotswapAction.Replace ? " #" + device : "");
}

public static class Hotswap
{
    public static List<HotswapOption> OptionsFor(Rack rack, ModuleInstance module) {
        var options = new List<HotswapOption> { new HotswapOption { action = HotswapAction.Stash } };
        if (module == null)
            return options;
        if (!rack.IsFull) {
            for (int gap = 0; gap <= rack.DeviceCount; gap++) {
                if (rack.CanInsert(module, gap))
                    options.Add(new HotswapOption { action = HotswapAction.Insert, gap = gap });
            }
        }
        for (int device = 0; device < rack.DeviceCount; device++) {
            if (rack.IsSynth(device) || (device < rack.synthIndex && !module.IsModulator))
                continue;
            options.Add(new HotswapOption { action = HotswapAction.Replace, device = device });
        }
        return options;
    }

    public static List<HotswapOption> OptionsFor(SynthUnit unit) {
        return new List<HotswapOption> {
            new HotswapOption { action = HotswapAction.Stash },
            new HotswapOption { action = HotswapAction.EquipSynth },
        };
    }

    // Applies a module option. False leaves everything as it was.
    public static bool Apply(SynthPatch patch, ModuleInventory inventory, ModuleInstance module, HotswapOption option,
                             out ModuleInstance displaced) {
        displaced = null;
        Rack rack = patch.rack;
        switch (option.action) {
            case HotswapAction.Stash:
                if (!inventory.Add(module))
                    displaced = module;
                return true;
            case HotswapAction.Insert:
                return rack.Insert(module, option.gap);
            case HotswapAction.Replace:
                if (!rack.Replace(option.device, module, out ModuleInstance removed))
                    return false;
                // The Mod Wheel's mark belongs to the slot's job, not the module: hand it over
                if (removed.wheelTarget) {
                    removed.wheelTarget = false;
                    module.wheelTarget = true;
                }
                if (!inventory.Add(removed))
                    displaced = removed;
                return true;
        }
        return false;
    }

    // Applies a synth option. False leaves everything as it was.
    public static bool Apply(SynthPatch patch, ModuleInventory inventory, SynthUnit unit, HotswapOption option,
                             out SynthUnit displaced) {
        displaced = null;
        switch (option.action) {
            case HotswapAction.Stash:
                if (!inventory.AddSynth(unit))
                    displaced = unit;
                return true;
            case HotswapAction.EquipSynth:
                SynthUnit current = SynthUnit.TakeFrom(patch);
                unit.ApplyTo(patch);
                if (current != null && !inventory.AddSynth(current))
                    displaced = current;
                return true;
        }
        return false;
    }
}
