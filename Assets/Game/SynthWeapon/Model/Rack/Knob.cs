using System;
using UnityEngine;

// What a knob controls. Knobs are notched: a knob has a fixed number of notches across its
// span (SynthTuning.knobNotches, 9 by default) and a device only exposes a window of them
// (5 to start, widened one notch at a time at a workbench). By default the knob's default
// value sits on the middle notch and the notches are spread evenly on each side of it; a knob
// can list its own notch values instead (detune follows the roughness curve, octave is whole steps).
[Serializable]
public class KnobDef
{
    public string id;
    public string label;
    public float min;
    public float max = 1f;
    public float defaultValue;
    [Tooltip("Own notch values, low to high (empty = the tuning's notch count across min..max)")]
    public float[] notchValues;
    [Tooltip("Sound-only knobs always expose every notch")]
    public bool fullRange;
    public string format = "0.00";
    public string unit = "";
    [Tooltip("Names per notch, for knobs whose notches are choices")]
    public string[] names;
    [Tooltip("What the low and high ends do in a fight (trade-off knobs)")]
    public string lowEnd = "", highEnd = "";

    public float Span => max - min;
    public bool HasOwnNotches => notchValues != null && notchValues.Length > 1;

    public int NotchCount(int tuningNotches) {
        return HasOwnNotches ? notchValues.Length : Mathf.Max(2, tuningNotches);
    }

    // Value at a (possibly fractional) notch
    public float NotchValue(float notch, int tuningNotches) {
        int count = NotchCount(tuningNotches);
        notch = Mathf.Clamp(notch, 0f, count - 1);
        if (HasOwnNotches) {
            int i = Mathf.Min(Mathf.FloorToInt(notch), count - 2);
            return Mathf.Lerp(notchValues[i], notchValues[i + 1], notch - i);
        }
        float d = Mathf.Clamp(defaultValue, min, max);
        int mid = (count - 1) / 2;
        // A default at either end can't be the middle notch: spread evenly instead
        if (mid <= 0 || d - min < 1e-5f || max - d < 1e-5f)
            return Mathf.Lerp(min, max, notch / (count - 1));
        if (notch <= mid)
            return Mathf.Lerp(min, d, notch / mid);
        return Mathf.Lerp(d, max, (notch - mid) / (count - 1 - mid));
    }

    // The notch whose value is closest to `value`
    public int NearestNotch(float value, int tuningNotches) {
        int count = NotchCount(tuningNotches);
        int best = 0;
        float bestDistance = float.MaxValue;
        for (int n = 0; n < count; n++) {
            float distance = Mathf.Abs(NotchValue(n, tuningNotches) - value);
            if (distance < bestDistance - 1e-6f) {
                bestDistance = distance;
                best = n;
            }
        }
        return best;
    }

    public int DefaultNotch(int tuningNotches) => NearestNotch(defaultValue, tuningNotches);

    public float Fraction(float value) {
        return Span > 0f ? Mathf.Clamp01((value - min) / Span) : 0f;
    }

    public string Display(float value, int notch) {
        if (names != null && notch >= 0 && notch < names.Length)
            return names[notch];
        return value.ToString(format) + unit;
    }

    public KnobDef Clone() {
        var copy = (KnobDef)MemberwiseClone();
        copy.notchValues = notchValues != null ? (float[])notchValues.Clone() : null;
        copy.names = names != null ? (string[])names.Clone() : null;
        return copy;
    }
}

// One knob's state on a device: the window of notches it exposes and the notch it is set to
[Serializable]
public class Knob
{
    public string id;
    [Tooltip("First notch of the exposed window")]
    public int lo;
    [Tooltip("Notches in the window (0 = not laid out yet)")]
    public int width;
    [Tooltip("The notch the knob is set to (inside the window)")]
    public int notch;

    public int Hi => lo + width - 1;
    public bool LaidOut => width > 0;

    public Knob Clone() {
        return (Knob)MemberwiseClone();
    }

    // A window of `width` notches centred on `centre`, slid inside [0, count), set to `centre`
    public static Knob Centered(string id, int centre, int width, int count) {
        width = Mathf.Clamp(width, 1, count);
        int lo = Mathf.Clamp(centre - (width - 1) / 2, 0, count - width);
        return new Knob { id = id, lo = lo, width = width, notch = Mathf.Clamp(centre, lo, lo + width - 1) };
    }

    // Keeps the window and the set notch inside [0, count). The notch isn't pulled into the
    // window here: DeviceSlot.BaseNotch clamps it when read, so a notch set with every notch
    // open (dev) survives a rebuild and comes back into the window when that's switched off.
    public void Clamp(int count) {
        width = Mathf.Clamp(width, 1, count);
        lo = Mathf.Clamp(lo, 0, count - width);
        notch = Mathf.Clamp(notch, 0, count - 1);
    }

    // Window [lo, hi] as notches; full-range knobs (or the dev override) expose them all
    public Vector2Int Window(KnobDef def, int tuningNotches, bool full) {
        int count = def.NotchCount(tuningNotches);
        if (full || def.fullRange || !LaidOut)
            return new Vector2Int(0, count - 1);
        return new Vector2Int(Mathf.Clamp(lo, 0, count - 1), Mathf.Clamp(Hi, 0, count - 1));
    }

    // Can the window grow by one notch on this side (-1 low, +1 high)?
    public bool CanWiden(int side, int count, int maxWidth) {
        if (!LaidOut || width >= maxWidth)
            return false;
        return side < 0 ? lo > 0 : Hi < count - 1;
    }

    public bool Widen(int side, int count, int maxWidth) {
        if (!CanWiden(side, count, maxWidth))
            return false;
        if (side < 0)
            lo--;
        width++;
        return true;
    }
}
