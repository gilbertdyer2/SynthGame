using System;

// The player's case: modules that aren't in the rack (a fixed number of slots, which is what
// makes choosing what to keep a decision), spare synths to pivot to, and spare parts (salvage,
// spent to widen a knob's window at a workbench).
[Serializable]
public class ModuleInventory
{
    public const int DefaultCapacity = 8;
    public const int DefaultSynthCapacity = 2;

    public ModuleInstance[] slots = new ModuleInstance[DefaultCapacity];
    public SynthUnit[] synths = new SynthUnit[DefaultSynthCapacity];
    [UnityEngine.Tooltip("Salvaged parts; one widens a knob's window by a notch")]
    public int spareParts;

    public int Capacity => slots.Length;

    public int Count {
        get {
            int count = 0;
            foreach (var slot in slots) {
                if (IsFilled(slot))
                    count++;
            }
            return count;
        }
    }

    public bool IsFull => Count >= Capacity;

    public ModuleInstance Get(int slot) {
        return slot >= 0 && slot < slots.Length && IsFilled(slots[slot]) ? slots[slot] : null;
    }

    // Into the first free slot; false when full
    public bool Add(ModuleInstance module) {
        if (module == null)
            return false;
        for (int i = 0; i < slots.Length; i++) {
            if (!IsFilled(slots[i])) {
                slots[i] = module;
                return true;
            }
        }
        return false;
    }

    public ModuleInstance Take(int slot) {
        ModuleInstance module = Get(slot);
        if (module != null)
            slots[slot] = null;
        return module;
    }

    // Puts a module in a slot and returns whatever was there
    public ModuleInstance Put(int slot, ModuleInstance module) {
        ModuleInstance previous = Get(slot);
        slots[slot] = module;
        return previous;
    }

    public void Swap(int a, int b) {
        ModuleInstance first = Get(a);
        slots[a] = Get(b);
        slots[b] = first;
    }

    public ModuleInventory Clone() {
        var copy = new ModuleInventory { slots = new ModuleInstance[slots.Length], spareParts = spareParts };
        for (int i = 0; i < slots.Length; i++)
            copy.slots[i] = Get(i)?.Clone();
        EnsureSynthSlots();
        copy.synths = new SynthUnit[synths.Length];
        for (int i = 0; i < synths.Length; i++)
            copy.synths[i] = GetSynth(i)?.Clone();
        return copy;
    }

    // ---------------------------------------------------------------- spare synths

    public int SynthCapacity {
        get {
            EnsureSynthSlots();
            return synths.Length;
        }
    }

    public SynthUnit GetSynth(int slot) {
        EnsureSynthSlots();
        return slot >= 0 && slot < synths.Length && SynthUnit.IsFilled(synths[slot]) ? synths[slot] : null;
    }

    public bool AddSynth(SynthUnit unit) {
        EnsureSynthSlots();
        if (!SynthUnit.IsFilled(unit))
            return false;
        for (int i = 0; i < synths.Length; i++) {
            if (!SynthUnit.IsFilled(synths[i])) {
                synths[i] = unit;
                return true;
            }
        }
        return false;
    }

    public SynthUnit TakeSynth(int slot) {
        SynthUnit unit = GetSynth(slot);
        if (unit != null)
            synths[slot] = null;
        return unit;
    }

    void EnsureSynthSlots() {
        if (synths == null || synths.Length == 0)
            synths = new SynthUnit[DefaultSynthCapacity];
    }

    // ---------------------------------------------------------------- workbench

    // Two copies of the same module at the same rarity become one copy a rarity higher. The
    // result keeps `into`'s setting with the wider of the two windows. False if they can't merge.
    public static bool CanMerge(ModuleInstance from, ModuleInstance into) {
        return from != null && into != null && from != into && from.kind == into.kind
            && from.rarity == into.rarity && into.rarity < Rarity.Legendary;
    }

    public bool Merge(int fromSlot, int intoSlot) {
        ModuleInstance from = Get(fromSlot), into = Get(intoSlot);
        if (!CanMerge(from, into))
            return false;
        MergeInto(from, into);
        Take(fromSlot);
        return true;
    }

    public static void MergeInto(ModuleInstance from, ModuleInstance into) {
        into.rarity++;
        for (int i = 0; i < into.knobs.Length && i < from.knobs.Length; i++) {
            Knob a = into.knobs[i], b = from.knobs[i];
            if (b.width > a.width) {
                a.lo = b.lo;
                a.width = b.width;
                a.notch = UnityEngine.Mathf.Clamp(a.notch, a.lo, a.Hi);
            }
        }
        into.cable |= from.cable;
    }

    // Breaks a module down for spare parts (rarer modules give more)
    public int Salvage(int slot) {
        ModuleInstance module = Take(slot);
        if (module == null)
            return 0;
        int parts = SalvageValue(module);
        spareParts += parts;
        return parts;
    }

    public static int SalvageValue(ModuleInstance module) => 1 + (int)module.rarity;

    static bool IsFilled(ModuleInstance module) => ModuleInstance.IsFilled(module);
}

// Moves modules between the rack and the inventory. Every operation either fully succeeds
// or leaves both untouched.
public static class RackEditing
{
    // Rack -> inventory slot (swapping with what's there if the incoming module fits)
    public static bool Stash(Rack rack, int device, ModuleInventory inventory, int slot) {
        ModuleInstance module = rack.ModuleAt(device);
        if (module == null)
            return false;
        ModuleInstance occupant = inventory.Get(slot);
        if (occupant != null)
            return rack.Replace(device, occupant, out _) && inventory.Put(slot, module) == occupant;
        rack.RemoveAt(device);
        inventory.Put(slot, module);
        return true;
    }

    // Rack -> first free inventory slot
    public static bool Stash(Rack rack, int device, ModuleInventory inventory) {
        ModuleInstance module = rack.ModuleAt(device);
        if (module == null || inventory.IsFull)
            return false;
        rack.RemoveAt(device);
        inventory.Add(module);
        return true;
    }

    // Inventory slot -> insert position in the rack
    public static bool Equip(ModuleInventory inventory, int slot, Rack rack, int gap) {
        ModuleInstance module = inventory.Get(slot);
        if (module == null || !rack.Insert(module, gap))
            return false;
        inventory.Take(slot);
        return true;
    }

    // Inventory slot <-> the module at `device`
    public static bool SwapIn(ModuleInventory inventory, int slot, Rack rack, int device) {
        ModuleInstance module = inventory.Get(slot);
        if (module == null || !rack.Replace(device, module, out ModuleInstance removed))
            return false;
        inventory.Put(slot, removed);
        return true;
    }
}
