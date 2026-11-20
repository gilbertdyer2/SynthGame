using System;
using UnityEngine;

// What a knob controls and the widest range it can ever reach. A particular device only
// exposes a window inside [min, max]: rolled when the module drops, widened by its level.
[Serializable]
public class KnobDef
{
    public string id;
    public string label;
    public float min;
    public float max = 1f;
    public float defaultValue;
    [Tooltip("Snap to multiples of this from min (0 = continuous)")]
    public float step;
    [Tooltip("Fraction of the full span a Common, level-0 copy exposes")]
    [Range(0, 1)] public float startWidth = 0.4f;
    [Tooltip("Sound-only knobs always expose their whole span")]
    public bool fullRange;
    public string format = "0.00";
    public string unit = "";
    [Tooltip("Names for stepped knobs, indexed by (value - min) / step")]
    public string[] names;

    public float Span => max - min;
    public bool Stepped => step > 0f;

    public float Snap(float value) {
        value = Mathf.Clamp(value, min, max);
        if (step > 0f)
            value = Mathf.Clamp(min + Mathf.Round((value - min) / step) * step, min, max);
        return value;
    }

    public float Fraction(float value) {
        return Span > 0f ? Mathf.Clamp01((value - min) / Span) : 0f;
    }

    public string Display(float value) {
        if (names != null && names.Length > 0 && step > 0f) {
            int index = Mathf.Clamp(Mathf.RoundToInt((value - min) / step), 0, names.Length - 1);
            return names[index];
        }
        return value.ToString(format) + unit;
    }

    public KnobDef Clone() {
        var copy = (KnobDef)MemberwiseClone();
        copy.names = names != null ? (string[])names.Clone() : null;
        return copy;
    }
}

// One knob's state on a device: where its window was rolled and the value the player set
[Serializable]
public class Knob
{
    public string id;
    [Tooltip("Centre of the exposed window, as a fraction of the knob's full span")]
    [Range(0, 1)] public float center = 0.5f;
    public float value;

    public Knob Clone() {
        return (Knob)MemberwiseClone();
    }

    // Window of `width` (fraction of span) around center, slid inside [0, 1]
    public static Vector2 WindowFractions(float center, float width) {
        width = Mathf.Clamp01(width);
        float lo = Mathf.Clamp(center - width * 0.5f, 0f, 1f - width);
        return new Vector2(lo, lo + width);
    }

    public Vector2 Range(KnobDef def, float width) {
        if (def.fullRange)
            return new Vector2(def.min, def.max);
        Vector2 f = WindowFractions(center, width);
        float lo = def.min + def.Span * f.x;
        float hi = def.min + def.Span * f.y;
        if (def.step > 0f) {
            // Stepped knobs expose whole steps only, and always at least one
            lo = def.min + Mathf.Ceil((lo - def.min) / def.step - 1e-4f) * def.step;
            hi = def.min + Mathf.Floor((hi - def.min) / def.step + 1e-4f) * def.step;
            if (hi < lo) {
                float mid = def.Snap(def.min + def.Span * center);
                lo = hi = mid;
            }
        }
        return new Vector2(lo, hi);
    }

    public float Clamped(KnobDef def, float width) {
        Vector2 range = Range(def, width);
        return def.Snap(Mathf.Clamp(value, range.x, range.y));
    }
}
