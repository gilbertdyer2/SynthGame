using System;

// The player's stash of modules that aren't in the rack: a fixed number of slots, which
// is what makes choosing what to keep a decision.
[Serializable]
public class ModuleInventory
{
    public const int DefaultCapacity = 8;

    public ModuleInstance[] slots = new ModuleInstance[DefaultCapacity];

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
        var copy = new ModuleInventory { slots = new ModuleInstance[slots.Length] };
        for (int i = 0; i < slots.Length; i++)
            copy.slots[i] = Get(i)?.Clone();
        return copy;
    }

    // Unity serializes empty array entries as default-constructed objects, which have no knobs
    static bool IsFilled(ModuleInstance module) {
        return module != null && module.knobs != null && module.knobs.Length > 0;
    }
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
