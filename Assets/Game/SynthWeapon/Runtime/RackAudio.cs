using UnityEngine;

// Makes the rack audible. The player's synth sounds run through three Wwise busses in
// series (FX_Slot1 -> FX_Slot2 -> FX_Slot3); each post-synth rack slot puts its effect's
// ShareSet on the matching bus, so the order you hear is the rack's order. The effect's audio
// parameters (what its trade-off knob drives, after modulation) go out every frame as
// FX_S{slot}_K{n}, 0-100 = the parameter's span, n in ModuleDef parameter order.
// Objects are created by tools/wwise_rack_setup.py.
[RequireComponent(typeof(EnvelopeWeapon))]
public class RackAudio : MonoBehaviour
{
    public const int Slots = 3;
    // Wwise Delay's time can't take an RTPC, so there are fixed-time variants (seconds); must
    // match DELAY_VARIANTS in tools/wwise_rack_setup.py
    static readonly (string name, float seconds)[] DelayVariants = {
        ("DelayShort", 0.12f), ("DelayMid", 0.22f), ("DelayLong", 0.38f),
    };

    EnvelopeWeapon weapon;
    readonly string[] applied = new string[Slots];
    readonly float[,] sent = new float[Slots, 4];
    bool dirty = true;
    bool warned;
    bool failedThisPass;

    // True if the last attempt to put a ShareSet on a slot bus failed (missing Wwise objects)
    public bool LastApplyFailed { get; private set; }
    // ShareSet currently on each slot bus (null = empty)
    public string AppliedShareSet(int slot) => applied[slot];

    void Awake() {
        weapon = GetComponent<EnvelopeWeapon>();
    }

    void OnEnable() {
        weapon.PatchChanged += OnPatchChanged;
        dirty = true;
    }

    void OnDisable() {
        weapon.PatchChanged -= OnPatchChanged;
        for (int s = 0; s < Slots; s++) {
            if (applied[s] != null)
                SynthAudio.SetSlotEffect(s + 1, null);
            applied[s] = null;
        }
    }

    void OnPatchChanged(PatchStats stats) {
        dirty = true;
    }

    void LateUpdate() {
        if (!SynthAudio.Ready || weapon.Layout == null)
            return;

        failedThisPass = false;
        int slot = 0;
        // The first three devices that have a Wwise effect take the three slot busses, in order
        foreach (var device in weapon.Layout.PostSynth()) {
            if (slot >= Slots)
                break;
            if (!device.IsEffect || !StageRoles.HasShareSet(device.Kind))
                continue;
            ApplySlot(slot, device);
            slot++;
        }
        for (; slot < Slots; slot++)
            ApplySlot(slot, null);
        dirty = false;
        if (failedThisPass)
            LastApplyFailed = true;
        else if (applied[0] != null || applied[1] != null || applied[2] != null)
            LastApplyFailed = false;
    }

    void ApplySlot(int slot, DeviceSlot device) {
        string shareSet = device != null && device.IsEffect && StageRoles.HasShareSet(device.Kind) ? ShareSetFor(device, slot + 1) : null;
        if (dirty || shareSet != applied[slot]) {
            bool ok = SynthAudio.SetSlotEffect(slot + 1, shareSet);
            if (!ok)
                failedThisPass = true;
            if (!ok && !warned) {
                warned = true;
                Debug.LogWarning("RackAudio: couldn't put " + (shareSet ?? "nothing") + " on FX_Slot" + (slot + 1)
                               + ". Run tools/wwise_rack_setup.py and regenerate the banks.");
            }
            applied[slot] = shareSet;
            for (int k = 0; k < sent.GetLength(1); k++)
                sent[slot, k] = -1f;
        }
        if (shareSet == null)
            return;

        int knob = 0;
        foreach (ParamDef p in device.def.parameters) {
            if (!p.audio || knob >= sent.GetLength(1))
                continue;
            float value = p.Fraction(device.Param(p.id, p.low)) * 100f;
            if (Mathf.Abs(value - sent[slot, knob]) >= 0.05f) {
                sent[slot, knob] = value;
                SynthAudio.SetRackKnob(slot + 1, knob + 1, value);
            }
            knob++;
        }
    }

    static string ShareSetFor(DeviceSlot device, int slot) {
        if (device.Kind != ModuleKind.Delay)
            return "FX_" + device.Kind + "_S" + slot;
        float time = device.Param(KnobIds.Time, 0.18f);
        string best = DelayVariants[0].name;
        float bestDistance = float.MaxValue;
        foreach (var (name, seconds) in DelayVariants) {
            float distance = Mathf.Abs(seconds - time);
            if (distance < bestDistance) {
                bestDistance = distance;
                best = name;
            }
        }
        return "FX_" + best + "_S" + slot;
    }
}
