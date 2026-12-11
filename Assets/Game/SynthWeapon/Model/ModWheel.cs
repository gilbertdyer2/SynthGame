using System.Collections.Generic;

// The Mod Wheel: a performance slot outside the rack (the default character starts with an
// LFO in it). Its modulator moves one knob anywhere in the chain, but only answers to RMB: an
// LFO there runs while RMB is held, an Envelope there plays on RMB (press, hold, let go).
// Which knob it moves is marked on that device (SynthDevice.wheelKnob / ModuleInstance.wheelTarget)
// so the aim survives reordering. Aiming is a workbench choice.
public static class ModWheel
{
    public static void ClearAim(SynthPatch patch) {
        if (patch.synth != null)
            patch.synth.wheelKnob = "";
        foreach (var module in patch.rack.modules)
            module.wheelTarget = false;
    }

    public static void AimAtSynth(SynthPatch patch, string knobId) {
        ClearAim(patch);
        patch.synth.wheelKnob = knobId ?? "";
    }

    public static void AimAtModule(SynthPatch patch, ModuleInstance module) {
        ClearAim(patch);
        if (module != null && patch.rack.modules.Contains(module))
            module.wheelTarget = true;
    }

    // Every knob the wheel could move, in chain order: (device index, knob index)
    public static List<(int device, int knob)> Targets(RackLayout layout) {
        var targets = new List<(int, int)>();
        foreach (var device in layout.devices) {
            for (int k = 0; k < device.defs.Length; k++) {
                if (device.defs[k].fullRange)
                    continue;
                targets.Add((device.device, k));
            }
        }
        return targets;
    }

    // Moves the aim to the next knob in chain order (wrapping to none)
    public static void CycleAim(SynthPatch patch, RackLayout layout, int direction = 1) {
        var targets = Targets(layout);
        DeviceSlot current = layout.WheelTarget(patch, out int knob);
        int index = -1;
        if (current != null)
            index = targets.FindIndex(t => t.device == current.device && t.knob == knob);
        int count = targets.Count + 1;   // +1: aimed at nothing
        int next = ((index + 1 + direction) % count + count) % count - 1;
        if (next < 0) {
            ClearAim(patch);
            return;
        }
        DeviceSlot device = layout.devices[targets[next].device];
        if (device.isSynth)
            AimAtSynth(patch, device.defs[targets[next].knob].id);
        else
            AimAtModule(patch, device.module);
    }

    public static string AimLabel(SynthPatch patch, RackLayout layout) {
        DeviceSlot target = layout.WheelTarget(patch, out int knob);
        if (target == null)
            return "nothing";
        return target.name + ": " + target.defs[knob].label;
    }
}
