using System;
using UnityEngine;

// Every module type that can sit in the rack. Modulators (LFO, Envelope) move a knob on the
// device after them; everything else is an audio effect that reshapes hits and tone (RackEffects).
// Pitch and later (except Envelope) only do something under the Signal Stages rules (see StageRoles).
// Values are stored in assets: append only.
public enum ModuleKind {
    Lfo, Delay, Distortion, Filter, Chorus, Compressor, Reverb,
    Pitch, Spatial, Phaser, Bitcrush, Decay, Arpeggiator, Envelope, Gate, Clock, Feedback,
}

public static class KnobIds
{
    // Module trade-off knobs (one per module)
    public const string Rate = "rate", EnvShape = "shape", Echoes = "echoes", Grit = "grit", Calm = "calm",
                        SpreadKnob = "spreadknob", Squash = "squash", Linger = "linger";
    // Hidden parameters the trade-off knob drives. The audio ones keep the ids (and, per effect,
    // the order) the Wwise rack RTPCs were made for, see tools/wwise_rack_setup.py.
    public const string Depth = "depth", Time = "time", Feedback = "feedback", Mix = "mix", Drive = "drive",
                        Cutoff = "cutoff", Resonance = "resonance", Voices = "voices", Spread = "spread",
                        Threshold = "threshold", Ratio = "ratio", Size = "size", Repeats = "repeats",
                        Reach = "reach", Amount = "amount", Level = "level",
                        EnvAttack = "envattack", EnvDecay = "envdecay", EnvSustain = "envsustain", EnvRelease = "envrelease";
    // Signal Stages modules (these keep their own knobs, notched)
    public const string Shift = "shift", Pan = "pan", Range = "range", Bits = "bits", Ticks = "ticks",
                        Share = "share", Division = "div";
    // Synth
    public const string Attack = "attack", Decay = "decay", Sustain = "sustain", Release = "release",
                        Detune = "detune", PulseWidth = "pw", Octave = "octave";
}

// A value a module's trade-off knob drives: `low` at the knob's low end, `high` at its high end.
// Rarer copies push the value by `perRarity` (a fraction per rarity tier above Common).
// min/max is the parameter's audible span (Wwise RTPCs are sent as a fraction of it).
[Serializable]
public class ParamDef
{
    public string id;
    public string label;
    public float low;
    public float high;
    [Tooltip("Fraction added per rarity tier above Common (0.1 = +10% at Rare, +20% at Epic...)")]
    public float perRarity;
    [Tooltip("Whole numbers only (voices, repeats)")]
    public bool whole;
    [Tooltip("Sent to the effect's Wwise bus (in this order)")]
    public bool audio;
    public float min;
    public float max = 1f;
    public string format = "0.00";
    public string unit = "";

    public float Value(float t, Rarity rarity) {
        float value = Mathf.Lerp(low, high, Mathf.Clamp01(t)) * (1f + perRarity * (int)rarity);
        return whole ? Mathf.Round(value) : value;
    }

    public float Fraction(float value) {
        return max > min ? Mathf.Clamp01((value - min) / (max - min)) : 0f;
    }

    public ParamDef Clone() => (ParamDef)MemberwiseClone();
}

// A module type: its name, the short combat subtitle, its one trade-off knob and the hidden
// parameters that knob drives. Instances (drops) roll their own knob windows.
[Serializable]
public class ModuleDef
{
    public ModuleKind kind;
    public string displayName;
    [Tooltip("Short combat translation shown under the real name, e.g. \"Echo: repeats each note\"")]
    public string subtitle;
    [TextArea] public string description;
    public KnobDef[] knobs = new KnobDef[0];
    [Tooltip("Hidden values the one trade-off knob drives (empty: the module's knobs are its values, as for the Signal Stages modules)")]
    public ParamDef[] parameters = new ParamDef[0];
    [Tooltip("Signal Stages: gain this module adds to the rack; above 0 dB in total the rack clips")]
    public float gainDb;

    public bool IsModulator => kind == ModuleKind.Lfo || kind == ModuleKind.Envelope;
    public bool IsLfo => kind == ModuleKind.Lfo;

    public int IndexOf(string knobId) {
        for (int i = 0; i < knobs.Length; i++) {
            if (knobs[i].id == knobId)
                return i;
        }
        return -1;
    }

    public ParamDef Param(string id) {
        foreach (var p in parameters) {
            if (p.id == id)
                return p;
        }
        return null;
    }

    // A def saved before the trade-off knobs (or otherwise out of step with the code's layout of
    // the module) can't drive it: its knob ids and parameter count must match the code default
    public bool Matches(ModuleDef code) {
        if (code == null || knobs == null || parameters == null || knobs.Length != code.knobs.Length || parameters.Length != code.parameters.Length)
            return false;
        for (int i = 0; i < knobs.Length; i++) {
            if (knobs[i] == null || knobs[i].id != code.knobs[i].id)
                return false;
        }
        return true;
    }

    // A knob that is its own value (Signal Stages modules): `steps` > 0 gives whole-number notches
    static KnobDef K(string id, string label, float min, float max, float value, string format = "0.00", string unit = "", float step = 0f) {
        var def = new KnobDef { id = id, label = label, min = min, max = max, defaultValue = value, format = format, unit = unit };
        if (step > 0f) {
            int count = Mathf.RoundToInt((max - min) / step) + 1;
            var notches = new System.Collections.Generic.List<float>();
            if (count <= 9) {
                for (int n = 0; n < count; n++)
                    notches.Add(min + n * step);
            }
            else {
                for (int n = 0; n < 9; n++)
                    notches.Add(min + Mathf.Round((max - min) * n / 8f / step) * step);
            }
            def.notchValues = notches.ToArray();
        }
        return def;
    }

    static KnobDef TradeOff(string id, string label, string lowEnd, string highEnd) {
        return new KnobDef {
            id = id, label = label, min = 0f, max = 1f, defaultValue = 0.5f, format = "0.00",
            lowEnd = lowEnd, highEnd = highEnd,
        };
    }

    static ParamDef P(string id, string label, float low, float high, float min, float max,
                      bool audio = false, float perRarity = 0f, bool whole = false, string format = "0.00", string unit = "") {
        return new ParamDef {
            id = id, label = label, low = low, high = high, min = min, max = max,
            audio = audio, perRarity = perRarity, whole = whole, format = format, unit = unit,
        };
    }

    public static readonly string[] LfoWaveNames = { "Sine", "Tri", "Square", "Saw" };

    public static ModuleDef[] Defaults() {
        return new[] {
            new ModuleDef {
                kind = ModuleKind.Lfo, displayName = "LFO", subtitle = "Wobble: keeps moving one knob",
                description = "Sweeps the next device's knob back and forth, all the time. Before the synth it moves a synth knob. Its wave is fixed when it drops.",
                knobs = new[] { TradeOff(KnobIds.Rate, "Rate", "slow, wide sweep", "fast flutter") },
                parameters = new[] {
                    P(KnobIds.Rate, "Rate", 0.125f, 2f, 0.1f, 3f, format: "0.00", unit: " Hz"),
                    P(KnobIds.Depth, "Depth", 1f, 0.6f, 0f, 1f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Envelope, displayName = "Envelope", subtitle = "Follow: moves a knob with your note",
                description = "Pushes the next device's knob toward the top of its window while a note plays. In the Mod Wheel it follows RMB instead.",
                knobs = new[] { TradeOff(KnobIds.EnvShape, "Shape", "snap: jumps at the note's start", "swell: builds while you hold") },
                parameters = new[] {
                    P(KnobIds.EnvAttack, "Attack", 0.02f, 1.2f, 0f, 2f, unit: " s"),
                    P(KnobIds.EnvDecay, "Decay", 0.35f, 0.35f, 0f, 2f, unit: " s"),
                    P(KnobIds.EnvSustain, "Sustain", 0f, 1f, 0f, 1f),
                    P(KnobIds.EnvRelease, "Release", 0.1f, 0.3f, 0f, 2f, unit: " s"),
                    P(KnobIds.Depth, "Depth", 1f, 1f, 0f, 1f),
                    // Signal Stages: how long a fresh signal takes to fall back (snap short, swell long)
                    P(KnobIds.Time, "Time", 0.2f, 2f, 0.2f, 2f, unit: " s"),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Delay, gainDb = 2f, displayName = "Delay", subtitle = "Echo: repeats each note",
                description = "Repeats every note as echoes, fired the way it was played.",
                knobs = new[] { TradeOff(KnobIds.Echoes, "Echoes", "1 strong echo", "many faint echoes") },
                parameters = new[] {
                    P(KnobIds.Time, "Time", 0.18f, 0.18f, 0.08f, 0.5f, audio: true, unit: " s"),
                    P(KnobIds.Feedback, "Feedback", 0f, 0.7f, 0.15f, 0.8f, audio: true),
                    P(KnobIds.Mix, "Mix", 0.9f, 0.4f, 0.2f, 1f, audio: true, perRarity: 0.06f),
                    P(KnobIds.Repeats, "Repeats", 1f, 5f, 1f, 5f, whole: true, format: "0"),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Distortion, gainDb = 4f, displayName = "Distortion", subtitle = "Grit: harsher, hits harder up close",
                description = "Lifts quiet hits toward full strength and makes the tone harsher. Driven hard, it hits much harder but notes don't fly as far.",
                knobs = new[] { TradeOff(KnobIds.Grit, "Grit", "a slight edge, full reach", "huge hits, short reach") },
                parameters = new[] {
                    P(KnobIds.Drive, "Drive", 1.5f, 6f, 1f, 6f, audio: true, perRarity: 0.08f, format: "0.0"),
                    P(KnobIds.Mix, "Mix", 0.6f, 1f, 0.2f, 1f, audio: true),
                    P(KnobIds.Reach, "Reach", 1f, 0.7f, 0.5f, 1.5f, format: "×0.00"),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Filter, gainDb = -1f, displayName = "Filter", subtitle = "Calm: softer tone, longer reach, more crits",
                description = "Low-pass. Open, its resonance adds crits and the tone keeps its bite; closed, it tames harshness and notes fly further.",
                knobs = new[] { TradeOff(KnobIds.Calm, "Calm", "open: keeps the bite", "closed: calm, long reach") },
                parameters = new[] {
                    P(KnobIds.Cutoff, "Cutoff", 1f, 0.1f, 0f, 1f, audio: true),
                    P(KnobIds.Resonance, "Resonance", 0.8f, 0.2f, 0f, 1f, audio: true, perRarity: 0.1f),
                    P(KnobIds.Reach, "Reach", 1f, 1.25f, 0.5f, 1.5f, perRarity: 0.03f, format: "×0.00"),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Chorus, gainDb = 2f, displayName = "Chorus", subtitle = "Spread: splits into a fan",
                description = "Splits every hit into a fan of quieter voices. Tight, they all land on one target; wide, they cover a crowd.",
                knobs = new[] { TradeOff(KnobIds.SpreadKnob, "Spread", "tight, focused fan", "wide spray of weak voices") },
                parameters = new[] {
                    P(KnobIds.Voices, "Voices", 2f, 4f, 2f, 4f, audio: true, whole: true, format: "0"),
                    P(KnobIds.Spread, "Spread", 5f, 28f, 4f, 30f, audio: true, format: "0", unit: "°"),
                    P(KnobIds.Mix, "Mix", 0.7f, 0.45f, 0.3f, 0.9f, audio: true, perRarity: 0.06f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Compressor, gainDb = -4f, displayName = "Compressor", subtitle = "Steady: weak hits come up",
                description = "Pulls every hit toward the same strength: quiet hits (echoes, fan voices) come up, big single shots come down a little.",
                knobs = new[] { TradeOff(KnobIds.Squash, "Squash", "light touch", "every hit the same") },
                parameters = new[] {
                    P(KnobIds.Threshold, "Threshold", 0.8f, 0.25f, 0.2f, 0.9f, audio: true),
                    P(KnobIds.Ratio, "Ratio", 1.5f, 10f, 1.5f, 10f, audio: true, format: "0.0", unit: ":1"),
                    P(KnobIds.Amount, "Amount", 0.3f, 0.95f, 0f, 1f),
                    P(KnobIds.Level, "Level", 0.8f, 0.8f, 0f, 1f, perRarity: 0.05f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Reverb, gainDb = 2f, displayName = "Reverb", subtitle = "Linger: leaves a damaging pool",
                description = "Moves part of each hit's damage into a pool where the note lands. The pool pays back more, but only while enemies stand in it.",
                knobs = new[] { TradeOff(KnobIds.Linger, "Linger", "strong hits, small pool", "weak hits, big lasting pool") },
                parameters = new[] {
                    P(KnobIds.Size, "Size", 1.2f, 3.2f, 1f, 3.5f, audio: true, perRarity: 0.06f, format: "0.0", unit: " m"),
                    P(KnobIds.Mix, "Mix", 0.1f, 0.6f, 0.1f, 0.6f, audio: true),
                },
            },
            // ---- Signal Stages modules: only active under the stage rules; their knobs are their values
            new ModuleDef {
                kind = ModuleKind.Pitch, displayName = "Pitch", subtitle = "Shift: small and fast, or big and slow",
                description = "Note: up = smaller, faster notes that fly further; down = big, slow, short. Shrinks or grows pools.",
                knobs = new[] { K(KnobIds.Shift, "Shift", -12f, 12f, 7f, "+0;-0", " st", step: 1f) },
            },
            new ModuleDef {
                kind = ModuleKind.Spatial, displayName = "Spatial", subtitle = "Curve: notes bend sideways",
                description = "Note: curves notes sideways (pan sets which way). Still signals drift instead.",
                knobs = new[] { K(KnobIds.Pan, "Pan", -1f, 1f, 0.5f) },
            },
            new ModuleDef {
                kind = ModuleKind.Phaser, gainDb = 1f, displayName = "Phaser", subtitle = "Seek: notes snap toward enemies",
                description = "Note: notes phase-snap toward enemies in range. Pools creep toward the nearest enemy.",
                knobs = new[] { K(KnobIds.Range, "Range", 1f, 5f, 2.5f, "0.0", " m"), K(KnobIds.Rate, "Rate", 3f, 12f, 7f, "0", " Hz") },
            },
            new ModuleDef {
                kind = ModuleKind.Bitcrush, gainDb = 1f, displayName = "Bitcrush", subtitle = "Crush: hits slow enemies",
                description = "Hit: slows whatever it hits. Fewer bits slow harder.",
                knobs = new[] { K(KnobIds.Bits, "Bits", 1f, 8f, 4f, "0", step: 1f), K(KnobIds.Time, "Time", 0.5f, 3f, 1.5f, "0.0", " s") },
            },
            new ModuleDef {
                kind = ModuleKind.Decay, displayName = "Decay", subtitle = "Ring out: hits keep hurting",
                description = "Hit: whatever it hits keeps taking damage for a few ticks.",
                knobs = new[] { K(KnobIds.Ticks, "Ticks", 2f, 6f, 3f, "0", step: 1f), K(KnobIds.Share, "Share", 0.1f, 0.4f, 0.2f) },
            },
            new ModuleDef {
                kind = ModuleKind.Arpeggiator, gainDb = 1f, displayName = "Arpeggiator", subtitle = "Arp: small notes at the nearest enemy",
                description = "Spawn (on beat): the signal fires a small note at the nearest enemy every few beats. Everything after it shapes those notes.",
                knobs = new[] {
                    K(KnobIds.Division, "Every", 1f, 4f, 1f, "0", " beat", step: 1f),
                    K(KnobIds.Range, "Range", 2f, 8f, 4f, "0.0", " m"),
                    K(KnobIds.Share, "Share", 0.2f, 0.6f, 0.35f),
                },
            },
            new ModuleDef {
                kind = ModuleKind.Gate, displayName = "Gate", subtitle = "Gate: the next spawn fires when its signal ends",
                description = "Modifier: the Spawn after it fires when its signal ends instead of on hit.",
            },
            new ModuleDef {
                kind = ModuleKind.Clock, displayName = "Clock", subtitle = "Clock: the next spawn fires on the beat",
                description = "Modifier: the Spawn after it fires on the beat while its signal is alive.",
                knobs = new[] { K(KnobIds.Division, "Every", 1f, 4f, 1f, "0", " beat", step: 1f) },
            },
            new ModuleDef {
                kind = ModuleKind.Feedback, gainDb = 1f, displayName = "Feedback", subtitle = "Loop: the signal goes round once more",
                description = "Routing: sends the signal back to the first slot once. Children remember that their parent looped.",
            },
        };
    }
}
