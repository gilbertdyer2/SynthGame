using System;
using UnityEngine;

// Every module type that can sit in the rack. LFOs modulate the device after them;
// everything else is an audio effect that reshapes hits and tone (see RackEffects).
// Pitch and later only do something under the Signal Stages rules (see StageRoles).
// Values are stored in assets: append only.
public enum ModuleKind {
    Lfo, Delay, Distortion, Filter, Chorus, Compressor, Reverb,
    Pitch, Spatial, Phaser, Bitcrush, Decay, Arpeggiator, Envelope, Gate, Clock, Feedback,
}

public static class KnobIds
{
    // LFO
    public const string Rate = "rate", Depth = "depth", Wave = "wave";
    // Effects
    public const string Time = "time", Feedback = "feedback", Mix = "mix", Drive = "drive",
                        Cutoff = "cutoff", Resonance = "resonance", Voices = "voices", Spread = "spread",
                        Threshold = "threshold", Ratio = "ratio", Size = "size",
                        Shift = "shift", Pan = "pan", Range = "range", Bits = "bits", Ticks = "ticks",
                        Share = "share", Division = "div";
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
    [Tooltip("Signal Stages: gain this module adds to the rack; above 0 dB in total the rack clips")]
    public float gainDb;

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
                kind = ModuleKind.Delay, gainDb = 2f, displayName = "Delay",
                description = "Repeats every note as echoes, fired in the direction it was played.",
                knobs = new[] {
                    K(KnobIds.Time, "Time", 0.08f, 0.5f, 0.18f, 0.4f, "0.00", " s"),
                    K(KnobIds.Feedback, "Fdbk", 0.15f, 0.8f, 0.4f, 0.4f),
                    K(KnobIds.Mix, "Mix", 0.2f, 1f, 0.6f, 0.4f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Distortion, gainDb = 4f, displayName = "Distortion",
                description = "Lifts quiet hits toward full strength and makes the tone harsher.",
                knobs = new[] {
                    K(KnobIds.Drive, "Drive", 1f, 6f, 2.5f, 0.4f, "0.0"),
                    K(KnobIds.Mix, "Mix", 0.2f, 1f, 0.8f, 0.4f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Filter, gainDb = -1f, displayName = "Filter",
                description = "Low-pass: closing it tames harshness (more range, crit, pierce). Resonance adds crit damage.",
                knobs = new[] {
                    K(KnobIds.Cutoff, "Cutoff", 0f, 1f, 0.5f, 0.4f),
                    K(KnobIds.Resonance, "Reso", 0f, 1f, 0.3f, 0.4f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Chorus, gainDb = 2f, displayName = "Chorus",
                description = "Splits every hit into a fan of quieter voices. Thickens the tone slightly.",
                knobs = new[] {
                    K(KnobIds.Voices, "Voices", 2f, 4f, 2f, 0.4f, "0", step: 1f),
                    K(KnobIds.Spread, "Spread", 4f, 30f, 12f, 0.4f, "0", "°"),
                    K(KnobIds.Mix, "Mix", 0.3f, 0.9f, 0.5f, 0.4f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Compressor, gainDb = -4f, displayName = "Compressor",
                description = "Evens out hit strength: quiet hits come up, nothing gets harsher.",
                knobs = new[] {
                    K(KnobIds.Threshold, "Thresh", 0.2f, 0.9f, 0.5f, 0.4f),
                    K(KnobIds.Ratio, "Ratio", 1.5f, 10f, 4f, 0.4f, "0.0", ":1"),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Reverb, gainDb = 2f, displayName = "Reverb",
                description = "Moves part of each hit's damage into a lingering pool where the note lands.",
                knobs = new[] {
                    K(KnobIds.Size, "Size", 1f, 3.5f, 1.8f, 0.4f, "0.0", " m"),
                    K(KnobIds.Mix, "Mix", 0.1f, 0.6f, 0.3f, 0.4f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Pitch, displayName = "Pitch",
                description = "Note: up = smaller, faster notes that fly further; down = big, slow, short. Shrinks or grows pools.",
                knobs = new[] {
                    K(KnobIds.Shift, "Shift", -12f, 12f, 7f, 0.4f, "+0;-0", " st", step: 1f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Spatial, displayName = "Spatial",
                description = "Note: curves notes sideways (pan sets which way). Still signals drift instead.",
                knobs = new[] {
                    K(KnobIds.Pan, "Pan", -1f, 1f, 0.5f, 0.4f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Phaser, gainDb = 1f, displayName = "Phaser",
                description = "Note: notes phase-snap toward enemies in range. Pools creep toward the nearest enemy.",
                knobs = new[] {
                    K(KnobIds.Range, "Range", 1f, 5f, 2.5f, 0.4f, "0.0", " m"),
                    K(KnobIds.Rate, "Rate", 3f, 12f, 7f, 0.4f, "0", " Hz"),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Bitcrush, gainDb = 1f, displayName = "Bitcrush",
                description = "Hit: slows whatever it hits. Fewer bits slow harder.",
                knobs = new[] {
                    K(KnobIds.Bits, "Bits", 1f, 8f, 4f, 0.4f, "0", step: 1f),
                    K(KnobIds.Time, "Time", 0.5f, 3f, 1.5f, 0.4f, "0.0", " s"),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Decay, displayName = "Decay",
                description = "Hit: whatever it hits keeps taking damage for a few ticks.",
                knobs = new[] {
                    K(KnobIds.Ticks, "Ticks", 2f, 6f, 3f, 0.4f, "0", step: 1f),
                    K(KnobIds.Share, "Share", 0.1f, 0.4f, 0.2f, 0.4f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Arpeggiator, gainDb = 1f, displayName = "Arpeggiator",
                description = "Spawn (on beat): the signal fires a small note at the nearest enemy every few beats. Everything after it shapes those notes.",
                knobs = new[] {
                    K(KnobIds.Division, "Every", 1f, 4f, 1f, 0.4f, "0", " beat", step: 1f),
                    K(KnobIds.Range, "Range", 2f, 8f, 4f, 0.4f, "0.0", " m"),
                    K(KnobIds.Share, "Share", 0.2f, 0.6f, 0.35f, 0.4f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Envelope, displayName = "Envelope",
                description = "Modifier: drives a knob of the next device. Fresh signals push it high, it falls as they age (the note's own envelope for the first stage).",
                knobs = new[] {
                    K(KnobIds.Time, "Time", 0.2f, 2f, 0.8f, 0.4f, "0.0", " s"),
                    K(KnobIds.Depth, "Depth", 0f, 1f, 0.8f, 0.5f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Gate, displayName = "Gate",
                description = "Modifier: the Spawn after it fires when its signal ends instead of on hit.",
            },
            new ModuleDef {
                kind = ModuleKind.Clock, displayName = "Clock",
                description = "Modifier: the Spawn after it fires on the beat while its signal is alive.",
                knobs = new[] {
                    K(KnobIds.Division, "Every", 1f, 4f, 1f, 0.4f, "0", " beat", step: 1f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Feedback, gainDb = 1f, displayName = "Feedback",
                description = "Routing: sends the signal back to the first slot once. Children remember that their parent looped.",
            },
        };
    }
}
