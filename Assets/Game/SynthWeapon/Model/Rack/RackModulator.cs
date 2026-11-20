using UnityEngine;

// Runs the rack's LFOs. Each LFO sweeps one knob on the device right after it, within that
// knob's current window, so upgrades widen the sweep too. Evaluated left to right, so an
// LFO in front of another LFO modulates it (e.g. its rate) before it runs.
public class RackModulator
{
    readonly RackLayout layout;
    readonly float[] phases;

    public RackModulator(RackLayout layout) {
        this.layout = layout;
        phases = new float[layout.devices.Count];
    }

    public bool Active => layout.HasModulation;

    public void Tick(float dt) {
        layout.ResetLive();
        foreach (var lfo in layout.devices) {
            if (!lfo.IsLfo)
                continue;
            float rate = lfo.Live(KnobIds.Rate, 1f);
            float depth = lfo.Live(KnobIds.Depth, 0f);
            int wave = Mathf.RoundToInt(lfo.Live(KnobIds.Wave, 0f));
            phases[lfo.device] = Mathf.Repeat(phases[lfo.device] + rate * dt, 1f);

            DeviceSlot target = layout.ModTarget(lfo);
            int knob = TargetKnob(lfo, target);
            if (knob < 0)
                continue;
            Vector2 range = target.Range(knob);
            float swing = Wave(wave, phases[lfo.device]) * depth * (range.y - range.x) * 0.5f;
            target.live[knob] = Mathf.Clamp(target.live[knob] + swing, range.x, range.y);
        }
    }

    public float Phase(int device) => phases[device];

    // Index of the knob this LFO drives on `target`, or -1 if there's nothing to drive
    public static int TargetKnob(DeviceSlot lfo, DeviceSlot target) {
        if (target == null || target.defs.Length == 0)
            return -1;
        int index = target.IndexOf(lfo.module.lfoTarget);
        return index >= 0 ? index : 0;
    }

    // -1..1
    public static float Wave(int wave, float phase) {
        switch (wave) {
            case 1:  return 1f - 4f * Mathf.Abs(phase - 0.5f);           // triangle, peak mid-cycle
            case 2:  return phase < 0.5f ? 1f : -1f;                      // square
            case 3:  return 2f * phase - 1f;                              // saw up
            default: return Mathf.Sin(phase * 2f * Mathf.PI);             // sine
        }
    }
}
