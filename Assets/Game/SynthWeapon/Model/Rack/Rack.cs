using System;
using System.Collections.Generic;

// The device chain in signal order: [modulators…] -> SYNTH -> modules… Holds `capacity` modules
// (3; a boss reward adds a 4th; the weapon raises it to SynthTuning.stageSlots under the Signal
// Stages rules); only modulators may sit in front of the synth (there's no audio there to process).
// Devices are addressed by position in the chain (the synth is one of them); insert
// positions ("gaps") run from 0 (before the first device) to DeviceCount (after the last).
[Serializable]
public class Rack
{
    public const int DefaultCapacity = 3;
    // The classic rack's most (with the +1 slot reward); the stage rules may go higher
    public const int ClassicMaxCapacity = 4;
    public const int MaxCapacity = 8;
    // Old name of DefaultCapacity (Signal Stages code)
    public const int MaxModules = DefaultCapacity;

    public List<ModuleInstance> modules = new List<ModuleInstance>();
    // How many modules sit in front of the synth
    public int synthIndex;
    [UnityEngine.Tooltip("Module slots (3; the +1 slot boss reward makes it 4)")]
    public int capacity = DefaultCapacity;

    public int Capacity => Math.Max(1, Math.Min(capacity, MaxCapacity));
    public int DeviceCount => modules.Count + 1;
    public bool IsFull => modules.Count >= Capacity;

    public bool IsSynth(int device) => device == synthIndex;

    public ModuleInstance ModuleAt(int device) {
        if (device == synthIndex || device < 0 || device >= DeviceCount)
            return null;
        return modules[device < synthIndex ? device : device - 1];
    }

    public int DeviceOf(ModuleInstance module) {
        int index = modules.IndexOf(module);
        if (index < 0)
            return -1;
        return index < synthIndex ? index : index + 1;
    }

    public bool CanInsert(ModuleInstance module, int gap) {
        if (module == null || IsFull || gap < 0 || gap > DeviceCount)
            return false;
        return gap > synthIndex || module.IsModulator;
    }

    public bool Insert(ModuleInstance module, int gap) {
        if (!CanInsert(module, gap))
            return false;
        if (gap <= synthIndex) {
            modules.Insert(gap, module);
            synthIndex++;
        }
        else {
            modules.Insert(gap - 1, module);
        }
        return true;
    }

    public ModuleInstance RemoveAt(int device) {
        ModuleInstance module = ModuleAt(device);
        if (module == null)
            return null;
        if (device < synthIndex) {
            modules.RemoveAt(device);
            synthIndex--;
        }
        else {
            modules.RemoveAt(device - 1);
        }
        return module;
    }

    // Moves a module to an insert position (as seen before the move). False leaves the rack unchanged.
    public bool Move(int fromDevice, int toGap) {
        ModuleInstance module = ModuleAt(fromDevice);
        if (module == null)
            return false;
        if (toGap == fromDevice || toGap == fromDevice + 1)
            return true;

        RemoveAt(fromDevice);
        int gap = toGap > fromDevice ? toGap - 1 : toGap;
        if (Insert(module, gap))
            return true;
        // Put it back where it was
        Insert(module, fromDevice);
        return false;
    }

    // Puts `incoming` where the module at `device` is and returns the one taken out
    public bool Replace(int device, ModuleInstance incoming, out ModuleInstance removed) {
        removed = null;
        if (incoming == null || ModuleAt(device) == null || (device < synthIndex && !incoming.IsModulator))
            return false;
        int index = device < synthIndex ? device : device - 1;
        removed = modules[index];
        modules[index] = incoming;
        return true;
    }

    public Rack Clone() {
        var copy = new Rack { synthIndex = synthIndex, capacity = capacity, modules = new List<ModuleInstance>(modules.Count) };
        foreach (var module in modules)
            copy.modules.Add(module.Clone());
        return copy;
    }

    // Repairs invalid serialized states (e.g. an effect in front of the synth, or empty entries)
    public void Validate() {
        modules.RemoveAll(m => !ModuleInstance.IsFilled(m));
        capacity = Capacity;
        if (modules.Count > Capacity)
            modules.RemoveRange(Capacity, modules.Count - Capacity);
        synthIndex = Math.Max(0, Math.Min(synthIndex, modules.Count));
        for (int i = 0; i < synthIndex; i++) {
            if (!modules[i].IsModulator) {
                synthIndex = i;
                break;
            }
        }
    }
}
