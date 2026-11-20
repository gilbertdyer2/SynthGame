using System;
using UnityEngine;

// Every module type that can sit in the rack. LFOs modulate the device after them;
// everything else is an audio effect that reshapes hits and tone (see RackEffects).
public enum ModuleKind { Lfo, Delay, Distortion, Filter, Chorus, Compressor, Reverb }

public static class KnobIds
{
    // LFO
    public const string Rate = "rate", Depth = "depth", Wave = "wave";
    // Effects
    public const string Time = "time", Feedback = "feedback", Mix = "mix", Drive = "drive",
                        Cutoff = "cutoff", Resonance = "resonance", Voices = "voices", Spread = "spread",
                        Threshold = "threshold", Ratio = "ratio", Size = "size";
    // Synth
    public const string Attack = "attack", Decay = "decay", Sustain = "sustain", Release = "release",
                        Detune = "detune", PulseWidth = "pw", Octave = "octave";
}

// A module type: its name and knobs. Instances (drops) roll their own windows on these.
[Serializable]
public class ModuleDef
{
    public ModuleKind kind;
    public string displayName;
    [TextArea] public string description;
    public KnobDef[] knobs = new KnobDef[0];

    public bool IsLfo => kind == ModuleKind.Lfo;

    public int IndexOf(string knobId) {
        for (int i = 0; i < knobs.Length; i++) {
            if (knobs[i].id == knobId)
                return i;
        }
        return -1;
    }

    static KnobDef K(string id, string label, float min, float max, float value, float startWidth,
                     string format = "0.00", string unit = "", float step = 0f, string[] names = null) {
        return new KnobDef {
            id = id, label = label, min = min, max = max, defaultValue = value, startWidth = startWidth,
            format = format, unit = unit, step = step, names = names,
        };
    }

    public static readonly string[] LfoWaveNames = { "Sine", "Tri", "Square", "Saw" };

    public static ModuleDef[] Defaults() {
        return new[] {
            new ModuleDef {
                kind = ModuleKind.Lfo, displayName = "LFO",
                description = "Sweeps a knob on the next device. Put it before the synth to move a synth knob.",
                knobs = new[] {
                    K(KnobIds.Rate, "Rate", 0.2f, 6f, 1.5f, 0.4f, "0.0", " Hz"),
                    K(KnobIds.Depth, "Depth", 0f, 1f, 0.6f, 0.5f),
                    K(KnobIds.Wave, "Wave", 0f, 3f, 0f, 0.34f, step: 1f, names: LfoWaveNames),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Delay, displayName = "Delay",
                description = "Repeats every note as echoes, fired in the direction it was played.",
                knobs = new[] {
                    K(KnobIds.Time, "Time", 0.08f, 0.5f, 0.18f, 0.4f, "0.00", " s"),
                    K(KnobIds.Feedback, "Fdbk", 0.15f, 0.8f, 0.4f, 0.4f),
                    K(KnobIds.Mix, "Mix", 0.2f, 1f, 0.6f, 0.4f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Distortion, displayName = "Distortion",
                description = "Lifts quiet hits toward full strength and makes the tone harsher.",
                knobs = new[] {
                    K(KnobIds.Drive, "Drive", 1f, 6f, 2.5f, 0.4f, "0.0"),
                    K(KnobIds.Mix, "Mix", 0.2f, 1f, 0.8f, 0.4f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Filter, displayName = "Filter",
                description = "Low-pass: closing it tames harshness (more range, crit, pierce). Resonance adds crit damage.",
                knobs = new[] {
                    K(KnobIds.Cutoff, "Cutoff", 0f, 1f, 0.5f, 0.4f),
                    K(KnobIds.Resonance, "Reso", 0f, 1f, 0.3f, 0.4f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Chorus, displayName = "Chorus",
                description = "Splits every hit into a fan of quieter voices. Thickens the tone slightly.",
                knobs = new[] {
                    K(KnobIds.Voices, "Voices", 2f, 4f, 2f, 0.4f, "0", step: 1f),
                    K(KnobIds.Spread, "Spread", 4f, 30f, 12f, 0.4f, "0", "°"),
                    K(KnobIds.Mix, "Mix", 0.3f, 0.9f, 0.5f, 0.4f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Compressor, displayName = "Compressor",
                description = "Evens out hit strength: quiet hits come up, nothing gets harsher.",
                knobs = new[] {
                    K(KnobIds.Threshold, "Thresh", 0.2f, 0.9f, 0.5f, 0.4f),
                    K(KnobIds.Ratio, "Ratio", 1.5f, 10f, 4f, 0.4f, "0.0", ":1"),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Reverb, displayName = "Reverb",
                description = "Moves part of each hit's damage into a lingering pool where the note lands.",
                knobs = new[] {
                    K(KnobIds.Size, "Size", 1f, 3.5f, 1.8f, 0.4f, "0.0", " m"),
                    K(KnobIds.Mix, "Mix", 0.1f, 0.6f, 0.3f, 0.4f),
                },
            },
        };
    }
}
