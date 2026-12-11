using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

// What a device does, in numbers, for the rack's hover plate, kept short. Every number is worked
// out by running the real rules (RackEffects, PatchStats) with the knob at nearby notches, so the
// text can't drift from the game. Values that change with the knob read "a/[b]/c": the set notch
// and one either side (inside the knob's window), the set notch lit (rich text colours are passed
// in). Pure C#: the HUD only draws the strings.
public static class DeviceReadout
{
    public struct Text
    {
        public string title;
        public string body;
        public string footer;
    }

    public struct Colors
    {
        public string dim, lit, plain;
    }

    // How many notches a readout shows: the set one and its neighbours
    public const int ShownNotches = 3;

    // The device as it is in this patch (rack device or the Mod Wheel)
    public static Text Describe(SynthPatch patch, SynthTuning tuning, RackLayout layout, DeviceSlot slot, int knob, Colors colors) {
        bool wheel = slot == layout.Wheel;
        if (slot.isSynth)
            return Synth(patch, tuning, layout, slot, knob, colors, true);
        return Module(patch, tuning, layout, slot, colors, true, wheel);
    }

    // A module in the case: what it would do in this patch (an effect at the end of the chain,
    // a modulator in front of the synth); its set notch is not lit, nothing is equipped yet
    public static Text DescribeSpare(SynthPatch patch, SynthTuning tuning, ModuleInstance module, Colors colors) {
        SynthPatch probe = patch.Clone();
        ModuleInstance copy = module.Clone();
        probe.rack.capacity = Mathf.Min(Rack.MaxCapacity, probe.rack.Capacity + 1);
        probe.rack.Insert(copy, copy.IsModulator ? 0 : probe.rack.DeviceCount);
        RackLayout layout = RackLayout.Build(probe, tuning);
        DeviceSlot slot = null;
        foreach (DeviceSlot d in layout.devices)
            if (d.module == copy)
                slot = d;
        if (slot == null)
            return new Text { title = tuning.GetModule(module.kind).displayName.ToUpper(), body = tuning.GetModule(module.kind).subtitle };
        return Module(probe, tuning, layout, slot, colors, false, false);
    }

    // The notches a readout shows for a knob: the set notch and one either side, kept inside its window
    public static Vector2Int Shown(DeviceSlot slot, int knob) {
        Vector2Int window = slot.Window(knob);
        int set = Mathf.Clamp(slot.BaseNotch(knob), window.x, window.y);
        int from = Mathf.Max(window.x, set - ShownNotches / 2);
        int to = Mathf.Min(window.y, from + ShownNotches - 1);
        from = Mathf.Max(window.x, to - (ShownNotches - 1));
        return new Vector2Int(from, to);
    }

    // ---------------------------------------------------------------- modules

    static Text Module(SynthPatch patch, SynthTuning tuning, RackLayout layout, DeviceSlot slot, Colors c, bool lit, bool wheel) {
        ModuleDef def = slot.def;
        var text = new Text { title = def.displayName.ToUpper() + (def.knobs.Length > 0 ? "  ·  " + def.knobs[0].label : "") };
        if (slot.defs.Length == 0) {
            text.body = def.subtitle;
            return text;
        }

        // One sample per shown notch
        var samples = SampleNotches(layout, slot, 0, () => {
            PatchStats stats = PatchStats.Compute(patch, tuning, layout);
            return new Sample { stats = stats, note = NoteDamage(stats) };
        });
        int set = lit ? slot.BaseNotch(0) - Shown(slot, 0).x : -1;
        string S(Func<Sample, string> value) => Stops(samples, value, set, c);

        string body;
        switch (def.kind) {
            case ModuleKind.Delay:
                body = "Echoes each note " + S(s => Echoes(s, tuning).count.ToString()) + " times, adding "
                     + S(s => Pct(Echoes(s, tuning).share)) + " of its damage.";
                break;
            case ModuleKind.Distortion: {
                float baseMult = WithoutMultiplier(patch, tuning, slot);
                body = "Notes hit " + S(s => Signed(s.stats.Tone.damageMultiplier / baseMult - 1f)) + " harder and quiet hits come up, but reach only "
                     + S(s => F(s.stats.Range, "0.0")) + " m.";
                break;
            }
            case ModuleKind.Filter:
                body = "Notes reach " + S(s => F(s.stats.Range, "0.0")) + " m and crit "
                     + S(s => Pct(s.stats.Tone.critChance)) + " of the time.";
                break;
            case ModuleKind.Chorus:
                body = "Splits each note into " + S(s => Voices(s).ToString()) + " voices, each dealing "
                     + S(s => Pct(PerVoice(s, tuning))) + " of its damage.";
                break;
            case ModuleKind.Compressor:
                body = "Evens out hits: a 30% hit rises to "
                     + S(s => Pct(Mathf.Lerp(0.3f, s.P(KnobIds.Level, 0.8f), s.P(KnobIds.Amount, 0.5f)))) + ", a full note lands at "
                     + S(s => Pct(Mathf.Lerp(1f, s.P(KnobIds.Level, 0.8f), s.P(KnobIds.Amount, 0.5f)))) + ".";
                break;
            case ModuleKind.Reverb:
                body = S(s => Pct(s.P(KnobIds.Mix, 0.3f))) + " of each hit becomes a lingering pool "
                     + S(s => F(s.P(KnobIds.Size, 1.8f), "0.0")) + " m wide; enemies that stay in it take "
                     + Pct(tuning.reverbPoolEfficiency) + " of that.";
                break;
            case ModuleKind.Lfo: {
                string target = TargetName(patch, layout, slot, wheel);
                body = (wheel ? "While you hold RMB, sweeps " : "Sweeps ") + target + " back and forth every "
                     + S(s => F(1f / Mathf.Max(0.01f, s.P(KnobIds.Rate, 0.5f)), "0.0")) + " s.";
                break;
            }
            case ModuleKind.Envelope: {
                string target = TargetName(patch, layout, slot, wheel);
                body = "Pushes " + target + " up " + (wheel ? "when you press RMB" : "as each note starts") + ", over "
                     + S(s => F(s.P(KnobIds.EnvAttack, 0.1f), "0.00")) + " s.";
                break;
            }
            default:
                body = def.subtitle;
                break;
        }
        text.body = body;
        return text;
    }

    // ---------------------------------------------------------------- the synth

    static Text Synth(SynthPatch patch, SynthTuning tuning, RackLayout layout, DeviceSlot slot, int knob, Colors c, bool lit) {
        if (!patch.HasSynth)
            return new Text { title = "NO SYNTH", body = "Nothing plays. Pick a synth up, or drag one here from the case." };
        PatchStats now = PatchStats.Compute(patch, tuning, layout);
        EnvelopeParams env = now.Envelope;
        float mult = now.Tone.damageMultiplier;
        var text = new Text { title = "SYNTH  ·  " + now.Shape.displayName };
        string shape;
        switch (patch.shape) {
            case EnvelopeShapeKind.Pad:
                shape = "Hold to stream " + F(env.streamDamagePerSecond * mult, "0") + " damage a second, for "
                      + F(env.release, "0.00") + " s more after you let go.";
                break;
            case EnvelopeShapeKind.Swell:
                shape = "Hold " + F(env.attack, "0.00") + " s to charge a " + F(env.releaseShotDamage * mult, "0") + "-damage shot, let go to fire.";
                break;
            default:
                shape = "Each press fires a " + F(env.burstDamage * mult, "0") + "-damage burst.";
                break;
        }
        shape += " Notes reach " + F(now.Range, "0.0") + " m.";

        if (knob < 0 || knob >= slot.defs.Length) {
            text.body = shape;
            return text;
        }
        KnobDef def = slot.defs[knob];
        var samples = SampleNotches(layout, slot, knob, () => {
            PatchStats stats = PatchStats.Compute(patch, tuning, layout);
            return new Sample { stats = stats, note = NoteDamage(stats) };
        });
        Vector2Int shown = Shown(slot, knob);
        int set = lit ? slot.BaseNotch(knob) - shown.x : -1;
        var labels = new List<string>();
        for (int n = shown.x; n <= shown.y; n++)
            labels.Add(def.Display(slot.ValueAt(knob, n), n));
        // What the knob changes, of the note's damage and its reach
        var changes = new List<string>();
        if (Moves(samples, s => F(s.note, "0")))
            changes.Add(Stops(samples, s => F(s.note, "0"), set, c) + " damage");
        if (Moves(samples, s => F(s.stats.Range, "0.0")))
            changes.Add("reach " + Stops(samples, s => F(s.stats.Range, "0.0") + " m", set, c));
        string line = def.label + " " + Stops(labels, set, c) + (changes.Count > 0 ? ": " + string.Join(", ", changes) : "") + ".";
        text.body = shape + "\n" + line;
        return text;
    }

    static bool Moves(List<Sample> samples, Func<Sample, string> value) {
        foreach (Sample s in samples)
            if (value(s) != value(samples[0]))
                return true;
        return false;
    }

    // ---------------------------------------------------------------- sampling

    struct Sample
    {
        public PatchStats stats;
        public float note;
        // The module's hidden parameters at this notch
        public Dictionary<string, float> param;

        public float P(string id, float fallback) => param != null && param.TryGetValue(id, out float v) ? v : fallback;
    }

    // Runs `measure` with the knob at each shown notch (everything else at its set notch), then
    // puts every live notch back as it was
    static List<Sample> SampleNotches(RackLayout layout, DeviceSlot slot, int knob, Func<Sample> measure) {
        var saved = new List<float[]>();
        foreach (DeviceSlot d in layout.devices)
            saved.Add((float[])d.liveNotch.Clone());
        float[] savedWheel = layout.Wheel != null ? (float[])layout.Wheel.liveNotch.Clone() : null;
        var result = new List<Sample>();
        try {
            layout.ResetLive();
            if (layout.Wheel != null)
                layout.Wheel.ResetLive();
            Vector2Int shown = Shown(slot, knob);
            for (int n = shown.x; n <= shown.y; n++) {
                slot.SetLiveNotch(knob, n);
                Sample s = measure();
                if (slot.def != null) {
                    s.param = new Dictionary<string, float>();
                    foreach (ParamDef p in slot.def.parameters)
                        s.param[p.id] = slot.Param(p.id, 0f);
                }
                result.Add(s);
            }
        }
        finally {
            for (int i = 0; i < layout.devices.Count; i++)
                for (int k = 0; k < saved[i].Length; k++)
                    layout.devices[i].SetLiveNotch(k, saved[i][k]);
            if (savedWheel != null)
                for (int k = 0; k < savedWheel.Length; k++)
                    layout.Wheel.SetLiveNotch(k, savedWheel[k]);
        }
        return result;
    }

    // The note's main hit: a Pluck's burst, a Swell's full shot, a Pad's strongest stream tick
    static float NoteDamage(PatchStats stats) {
        EnvelopeParams env = stats.Envelope;
        float tick = env.streamRate > 0f ? env.streamDamagePerSecond / env.streamRate : 0f;
        return Mathf.Max(env.burstDamage, Mathf.Max(env.releaseShotDamage, tick)) * stats.Tone.damageMultiplier;
    }

    // The tone's damage multiplier with this module taken out of the rack
    static float WithoutMultiplier(SynthPatch patch, SynthTuning tuning, DeviceSlot slot) {
        SynthPatch without = patch.Clone();
        without.rack.RemoveAt(slot.device);
        return Mathf.Max(0.0001f, PatchStats.Compute(without, tuning).Tone.damageMultiplier);
    }

    // Delay: how many echoes sound and their summed strength, as RackEffects plays them
    static (int count, float share) Echoes(Sample s, SynthTuning tuning) {
        float feedback = s.P(KnobIds.Feedback, 0.4f);
        float level = s.P(KnobIds.Mix, 0.6f);
        int repeats = Mathf.Clamp(Mathf.RoundToInt(s.P(KnobIds.Repeats, 3f)), 1, tuning.delayMaxRepeats);
        int count = 0;
        float share = 0f;
        for (int r = 1; r <= repeats && level >= tuning.delayMinLevel; r++) {
            share += level * tuning.delayDamageScale;
            count++;
            level *= feedback;
        }
        return (count, share);
    }

    static int Voices(Sample s) => Mathf.Max(1, Mathf.RoundToInt(s.P(KnobIds.Voices, 2f)));

    static float PerVoice(Sample s, SynthTuning tuning) {
        int voices = Voices(s);
        float mix = s.P(KnobIds.Mix, 0.5f);
        return voices <= 1 ? 1f : (1f + mix * (voices - 1) * tuning.chorusVoiceShare) / voices;
    }

    static string TargetName(SynthPatch patch, RackLayout layout, DeviceSlot slot, bool wheel) {
        DeviceSlot target;
        int knob;
        if (wheel) {
            target = layout.WheelTarget(patch, out knob);
        }
        else {
            target = layout.ModTarget(slot);
            knob = target == null ? -1 : target.isSynth ? target.TargetKnob(slot.module.lfoTarget) : 0;
        }
        if (target == null || knob < 0)
            return "nothing yet (it moves the device after it)";
        string device = target.isSynth ? "the synth's" : target.name + "'s";
        return device + " " + target.defs[knob].label;
    }

    // ---------------------------------------------------------------- formatting

    // "a/b/[c]/d": one value per sample, the set one lit; a value that never changes is shown once
    static string Stops(List<Sample> samples, Func<Sample, string> value, int set, Colors c) {
        var values = new List<string>(samples.Count);
        foreach (Sample s in samples)
            values.Add(value(s));
        return Stops(values, set, c);
    }

    public static string Stops(IList<string> values, int set, Colors c) {
        if (values.Count == 0)
            return "";
        bool same = true;
        for (int i = 1; i < values.Count; i++)
            same &= values[i] == values[0];
        if (same)
            return Colour(values[0], c.plain);
        // A unit every value shares ("%", " m", " s") is written once, after the last
        string unit = values[0];
        int cut = unit.Length;
        while (cut > 0 && !char.IsDigit(unit[cut - 1]))
            cut--;
        unit = unit.Substring(cut);
        foreach (string v in values)
            if (!v.EndsWith(unit) || v.Length == unit.Length)
                unit = "";
        var sb = new StringBuilder();
        for (int i = 0; i < values.Count; i++) {
            if (i > 0)
                sb.Append(Colour("/", c.dim));
            string v = values[i].Substring(0, values[i].Length - unit.Length);
            sb.Append(i == set ? "<b>" + Colour(v, c.lit) + "</b>" : Colour(v, c.dim));
        }
        if (unit.Length > 0)
            sb.Append(Colour(unit, c.dim));
        return sb.ToString();
    }

    static string Colour(string text, string colour) => string.IsNullOrEmpty(colour) ? text : "<color=" + colour + ">" + text + "</color>";

    static string F(float value, string format) => value.ToString(format, CultureInfo.InvariantCulture);
    static string Pct(float fraction) => Mathf.RoundToInt(fraction * 100f) + "%";
    static string Signed(float fraction) {
        int p = Mathf.RoundToInt(fraction * 100f);
        return (p >= 0 ? "+" : "") + p + "%";
    }
}
