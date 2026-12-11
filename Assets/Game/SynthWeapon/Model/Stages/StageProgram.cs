using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Context a stage is built in: Envelope modifiers read it
public struct StageContext
{
    public bool isRoot;
    // The synth envelope's level when the note was played (root stage)
    public float envelopeLevel;
    // Age of the parent signal when it spawned this stage (s)
    public float parentAge;
}

// One stage of a rack as the HUD shows it
public struct StageLine
{
    public int depth;
    public SignalKind kind;
    public string modules;
    // "on hit, Reverb makes pools" (empty when the stage spawns nothing)
    public string trigger;
}

// The Signal Stages rules: reads the rack after the synth left to right and turns a signal into
// the signals it becomes. Six rules:
//  1. Everything is a signal (SignalSpec): notes, pools and echoes alike.
//  2. Read left to right: Note and Hit modules change the current signal, a Split makes copies
//     and the rest of the rack applies to every copy.
//  3. A Spawn ends the stage. It adds a hook to the signal; when the hook fires, Spawn() makes
//     the children and runs everything to the right of the Spawn on them.
//  4. Children are paid for by the parent: their damage is a share of the parent's.
//  5. A Modifier drives the device to its right (LFO and Envelope move a knob, Gate and Clock
//     change a Spawn's hook); one in the last slot wraps to the first device after the synth.
//  6. Budgets: voices (the runtime), gain (above 0 dB the rack clips), depth (stageMaxDepth).
// Routing: Feedback sends a signal back to the first device once.
public static class StageProgram
{
    const int MaxSteps = 32;

    public static int FirstDevice(RackLayout layout) => layout.SynthIndex + 1;

    // ---------------------------------------------------------------- building

    // Runs `seed` through the rack from `start`; returns the signals it becomes
    public static List<SignalSpec> Build(RackLayout layout, int start, SignalSpec seed, StageContext ctx, SynthTuning tuning) {
        var list = new List<SignalSpec> { seed };
        int first = FirstDevice(layout);
        int i = Mathf.Max(start, first);
        for (int steps = 0; i < layout.devices.Count && steps < MaxSteps; steps++) {
            DeviceSlot slot = layout.devices[i];
            switch (StageRoles.Of(slot.Kind)) {
                case ModuleRole.Note:
                    foreach (var s in list)
                        ApplyNote(layout, slot, s, ctx, tuning);
                    break;
                case ModuleRole.Hit:
                    foreach (var s in list)
                        ApplyHit(layout, slot, s, ctx, tuning);
                    break;
                case ModuleRole.Split:
                    list = Split(layout, slot, list, ctx, tuning);
                    break;
                case ModuleRole.Spawn: {
                    var hook = new HookSpec { hook = HookOf(layout, slot), device = i, division = BeatDivision(layout, slot, ctx) };
                    foreach (var s in list)
                        s.hooks.Add(hook);
                    return list;
                }
                case ModuleRole.Routing:
                    if (!list[0].looped) {
                        foreach (var s in list)
                            s.looped = true;
                        i = first;
                        continue;
                    }
                    break;
            }
            i++;
        }
        return list;
    }

    // The signals a hook makes when it fires on `parent`
    public static List<SignalSpec> Spawn(RackLayout layout, SignalSpec parent, HookSpec hook, float parentAge, SynthTuning tuning) {
        var result = new List<SignalSpec>();
        if (parent.depth >= tuning.stageMaxDepth || hook.device < 0 || hook.device >= layout.devices.Count)
            return result;
        DeviceSlot generator = layout.devices[hook.device];
        var ctx = new StageContext { parentAge = parentAge };
        foreach (var child in Children(layout, generator, parent, ctx, tuning))
            result.AddRange(Build(layout, hook.device + 1, child, ctx, tuning));
        return result;
    }

    // The played note before the rack touches it
    public static SignalSpec Root(float damage, float critChance, float level, float speed, float range, float radius, int pierce) {
        return new SignalSpec {
            kind = SignalKind.Note, damage = damage, rootDamage = damage, critChance = critChance, level = level,
            speed = speed, range = range, radius = radius, pierce = pierce, life = 10f,
        };
    }

    public static float GainDb(RackLayout layout, SynthTuning tuning) {
        float gain = tuning.stageGainStart;
        for (int i = FirstDevice(layout); i < layout.devices.Count; i++) {
            ModuleDef def = layout.devices[i].def;
            if (def != null)
                gain += def.gainDb;
        }
        return gain;
    }

    public static bool Clipping(RackLayout layout, SynthTuning tuning) => GainDb(layout, tuning) > 0.001f;

    // ---------------------------------------------------------------- knobs and hooks

    // A module's value for this signal: one of its own knobs (Signal Stages modules), or a hidden
    // parameter its trade-off knob drives (the classic modules), at the knob's live notch (after
    // LFOs), or where an Envelope in front of the device pushes that knob for this signal
    public static float Knob(RackLayout layout, DeviceSlot slot, string id, float fallback, StageContext ctx) {
        ParamDef param = slot.def != null ? slot.def.Param(id) : null;
        int i = param != null ? 0 : slot.IndexOf(id);
        if (i < 0 || i >= slot.defs.Length)
            return param != null ? param.Value(0.5f, slot.rarity) : fallback;
        float notch = slot.liveNotch[i];
        DeviceSlot modifier = layout.ModifierOf(slot);
        if (modifier != null && modifier.Kind == ModuleKind.Envelope && RackModulator.TargetKnob(modifier, slot) == i) {
            float time = Mathf.Max(0.05f, modifier.Live(KnobIds.Time, 0.8f));
            float depth = modifier.Live(KnobIds.Depth, 0.8f);
            float k = ctx.isRoot ? Mathf.Clamp01(ctx.envelopeLevel) : Mathf.Clamp01(1f - ctx.parentAge / time);
            Vector2Int window = slot.Window(i);
            if (modifier.module.invert)
                k = 1f - k;
            notch = Mathf.Round(Mathf.Lerp(notch, Mathf.Lerp(window.x, window.y, k), depth));
        }
        if (param != null)
            return param.Value(notch / Mathf.Max(1f, slot.NotchCount(i) - 1), slot.rarity);
        return slot.ValueAt(i, notch);
    }

    public static SignalHook HookOf(RackLayout layout, DeviceSlot spawn) {
        DeviceSlot modifier = layout.ModifierOf(spawn);
        if (modifier != null && modifier.Kind == ModuleKind.Gate)
            return SignalHook.End;
        if (modifier != null && modifier.Kind == ModuleKind.Clock)
            return SignalHook.Beat;
        return StageRoles.DefaultHook(spawn.Kind);
    }

    static int BeatDivision(RackLayout layout, DeviceSlot spawn, StageContext ctx) {
        DeviceSlot modifier = layout.ModifierOf(spawn);
        float div = modifier != null && modifier.Kind == ModuleKind.Clock
            ? modifier.Live(KnobIds.Division, 1f)
            : Knob(layout, spawn, KnobIds.Division, 1f, ctx);
        return Mathf.Max(1, Mathf.RoundToInt(div));
    }

    // ---------------------------------------------------------------- module behaviour

    static void ApplyNote(RackLayout layout, DeviceSlot slot, SignalSpec s, StageContext ctx, SynthTuning t) {
        bool still = s.speed <= 0f;
        switch (slot.Kind) {
            case ModuleKind.Filter: {
                // Closing the filter: bigger, slower, pierces more; pools spread and linger
                float closed = 1f - Mathf.Clamp01(Knob(layout, slot, KnobIds.Cutoff, 1f, ctx));
                s.radius *= 1f + t.filterGrow * closed;
                if (still) {
                    s.life *= 1f + 0.5f * closed;
                }
                else {
                    s.speed *= 1f - t.filterSlow * closed;
                    s.pierce += Mathf.RoundToInt(t.filterMaxPierce * closed);
                }
                break;
            }
            case ModuleKind.Pitch: {
                float shift = Knob(layout, slot, KnobIds.Shift, 0f, ctx);
                float f = Mathf.Clamp(shift / 12f, -1f, 1f);
                s.pitchShift += shift;
                s.radius *= Mathf.Max(0.2f, 1f - t.pitchSizeCut * f);
                if (still) {
                    s.life *= Mathf.Max(0.3f, 1f + 0.5f * f);
                }
                else {
                    s.speed *= Mathf.Max(0.3f, 1f + t.pitchSpeedGain * f);
                    s.range *= Mathf.Max(0.3f, 1f + t.pitchRangeGain * f);
                }
                break;
            }
            case ModuleKind.Spatial:
                s.turn += Knob(layout, slot, KnobIds.Pan, 0f, ctx) * t.spatialMaxTurn;
                if (still)
                    s.drift = Mathf.Max(s.drift, t.stillDrift);
                break;
            case ModuleKind.Phaser:
                s.seekRadius = Mathf.Max(s.seekRadius, Knob(layout, slot, KnobIds.Range, 2.5f, ctx));
                s.seekRate = Mathf.Max(s.seekRate, Knob(layout, slot, KnobIds.Rate, 7f, ctx));
                break;
        }
    }

    static void ApplyHit(RackLayout layout, DeviceSlot slot, SignalSpec s, StageContext ctx, SynthTuning t) {
        switch (slot.Kind) {
            case ModuleKind.Distortion: {
                float added = Knob(layout, slot, KnobIds.Drive, 2.5f, ctx) * Knob(layout, slot, KnobIds.Mix, 1f, ctx) * t.distortionFlatDamage;
                s.damage += added;
                s.bonus += added;
                s.harsh = true;
                break;
            }
            case ModuleKind.Compressor: {
                // Weak signals (echoes, split voices, pool ticks) are pulled up toward the note they came from
                float threshold = Knob(layout, slot, KnobIds.Threshold, 0.5f, ctx);
                float ratio = Mathf.Max(1f, Knob(layout, slot, KnobIds.Ratio, 4f, ctx));
                float floor = s.rootDamage * threshold;
                if (s.damage < floor)
                    s.damage += (floor - s.damage) * (1f - 1f / ratio);
                break;
            }
            case ModuleKind.Bitcrush: {
                float bits = Knob(layout, slot, KnobIds.Bits, 4f, ctx);
                s.slowFactor = Mathf.Min(s.slowFactor, Mathf.Lerp(0.35f, 0.85f, (bits - 1f) / 7f));
                s.slowSeconds = Mathf.Max(s.slowSeconds, Knob(layout, slot, KnobIds.Time, 1.5f, ctx));
                break;
            }
            case ModuleKind.Decay:
                s.decayTicks += Mathf.RoundToInt(Knob(layout, slot, KnobIds.Ticks, 3f, ctx));
                s.decayShare = Mathf.Max(s.decayShare, Knob(layout, slot, KnobIds.Share, 0.2f, ctx) * t.decayDamageScale);
                break;
        }
    }

    // Chorus: moving signals fan out across the spread; still ones are copied onto an arc ahead
    // of where they were made, so a split echo or pool reaches the enemies behind the target
    static List<SignalSpec> Split(RackLayout layout, DeviceSlot slot, List<SignalSpec> list, StageContext ctx, SynthTuning t) {
        int voices = Mathf.Max(1, Mathf.RoundToInt(Knob(layout, slot, KnobIds.Voices, 2f, ctx)));
        if (voices <= 1)
            return list;
        float spread = Knob(layout, slot, KnobIds.Spread, 12f, ctx);
        float mix = Knob(layout, slot, KnobIds.Mix, 0.5f, ctx);
        float perVoice = (1f + mix * (voices - 1) * t.chorusVoiceShare) / voices;
        const float StillArc = 100f;

        var result = new List<SignalSpec>(list.Count * voices);
        foreach (var s in list) {
            for (int v = 0; v < voices; v++) {
                SignalSpec copy = s.Clone();
                float u = v - (voices - 1) * 0.5f;
                copy.damage = s.damage * perVoice;
                copy.bonus = s.bonus * perVoice;
                copy.isSplit = s.isSplit || v > 0;
                if (s.speed > 0f) {
                    copy.angle = s.angle + u * spread;
                }
                else {
                    float a = u * StillArc / (voices - 1) * Mathf.Deg2Rad;
                    float distance = 0.9f + s.radius * 0.6f;
                    copy.offset = s.offset + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * distance;
                    copy.radius = s.radius * 0.72f;
                }
                result.Add(copy);
            }
        }
        return result;
    }

    static IEnumerable<SignalSpec> Children(RackLayout layout, DeviceSlot generator, SignalSpec parent, StageContext ctx, SynthTuning t) {
        SignalSpec Child(SignalKind kind) {
            return new SignalSpec {
                kind = kind, depth = parent.depth + 1, looped = parent.looped, rootDamage = parent.rootDamage,
                level = parent.level, pitchShift = parent.pitchShift, critChance = 0f,
            };
        }

        switch (generator.Kind) {
            case ModuleKind.Reverb: {
                float size = Knob(layout, generator, KnobIds.Size, 1.8f, ctx);
                float mix = Knob(layout, generator, KnobIds.Mix, 0.3f, ctx);
                float life = size * t.reverbPoolSecondsPerMetre;
                int ticks = Mathf.Max(1, Mathf.RoundToInt(life / Mathf.Max(0.05f, t.stagePoolTick)));
                SignalSpec pool = Child(SignalKind.Pool);
                pool.radius = size;
                pool.life = ticks * t.stagePoolTick;
                pool.damage = parent.damage * mix * t.reverbPoolEfficiency / ticks;
                yield return pool;
                break;
            }
            case ModuleKind.Delay: {
                float time = Knob(layout, generator, KnobIds.Time, 0.18f, ctx);
                float feedback = Knob(layout, generator, KnobIds.Feedback, 0.4f, ctx);
                float level = Knob(layout, generator, KnobIds.Mix, 0.6f, ctx);
                for (int repeat = 1; repeat <= t.delayMaxRepeats && level >= t.delayMinLevel; repeat++) {
                    SignalSpec echo = Child(SignalKind.Echo);
                    echo.damage = parent.damage * level * t.delayDamageScale;
                    echo.level = parent.level * level;
                    echo.delay = time * repeat;
                    echo.radius = t.echoRadius;
                    echo.life = 0.2f;
                    yield return echo;
                    level *= feedback;
                }
                break;
            }
            case ModuleKind.Arpeggiator: {
                SignalSpec note = Child(SignalKind.Note);
                note.damage = parent.damage * Knob(layout, generator, KnobIds.Share, 0.35f, ctx) * t.arpDamageScale;
                note.range = Knob(layout, generator, KnobIds.Range, 4f, ctx);
                note.speed = t.arpNoteSpeed;
                note.radius = 0.1f;
                note.life = 10f;
                note.aimNearest = true;
                note.isSplit = true;
                yield return note;
                break;
            }
        }
    }

    // ---------------------------------------------------------------- description

    // The rack as stages, for the HUD
    public static List<StageLine> Describe(RackLayout layout, SynthTuning tuning) {
        var lines = new List<StageLine>();
        int first = FirstDevice(layout);
        int start = first;
        int depth = 0;
        bool looped = false;
        SignalKind kind = SignalKind.Note;
        var names = new StringBuilder();

        for (int guard = 0; guard <= tuning.stageMaxDepth + 1; guard++) {
            names.Clear();
            string trigger = "";
            int next = -1;
            SignalKind nextKind = kind;
            int i = start;
            for (int steps = 0; i < layout.devices.Count && steps < MaxSteps; steps++) {
                DeviceSlot slot = layout.devices[i];
                ModuleRole role = StageRoles.Of(slot.Kind);
                if (role == ModuleRole.Note || role == ModuleRole.Hit || role == ModuleRole.Split) {
                    Append(names, slot.name);
                }
                else if (role == ModuleRole.Spawn) {
                    SignalHook hook = HookOf(layout, slot);
                    nextKind = StageRoles.ChildKind(slot.Kind);
                    string when = hook == SignalHook.Hit ? "on hit" : hook == SignalHook.End ? "when it ends" : "on the beat";
                    trigger = when + ", " + slot.name + " makes " + Plural(nextKind);
                    if (depth >= tuning.stageMaxDepth)
                        trigger += " (depth limit: never fires)";
                    next = i + 1;
                    break;
                }
                else if (role == ModuleRole.Routing && !looped) {
                    looped = true;
                    Append(names, "↻ back to slot 1");
                    i = first;
                    continue;
                }
                i++;
            }
            lines.Add(new StageLine { depth = depth, kind = kind, modules = names.Length > 0 ? names.ToString() : "plain", trigger = trigger });
            if (next < 0 || depth >= tuning.stageMaxDepth)
                break;
            start = next;
            kind = nextKind;
            depth++;
        }
        return lines;
    }

    // What each modifier is doing, for the HUD
    public static List<string> DescribeModifiers(RackLayout layout) {
        var notes = new List<string>();
        for (int i = FirstDevice(layout); i < layout.devices.Count; i++) {
            DeviceSlot slot = layout.devices[i];
            if (!layout.IsModifier(slot))
                continue;
            DeviceSlot target = layout.ModTarget(slot);
            if (target == null) {
                notes.Add(slot.name + ": nothing to drive");
                continue;
            }
            string wrap = target.device < slot.device ? " (wraps to slot 1)" : "";
            switch (slot.Kind) {
                case ModuleKind.Gate:
                case ModuleKind.Clock:
                    notes.Add(StageRoles.Of(target.Kind) == ModuleRole.Spawn
                        ? slot.name + " → " + target.name + wrap + ": fires " + (slot.Kind == ModuleKind.Gate ? "when its signal ends" : "on the beat")
                        : slot.name + " → " + target.name + wrap + ": does nothing (needs a Spawn)");
                    break;
                default: {
                    int knob = RackModulator.TargetKnob(slot, target);
                    notes.Add(knob < 0
                        ? slot.name + " → " + target.name + wrap + ": does nothing (no knob)"
                        : slot.name + " → " + target.name + wrap + ": " + (slot.IsLfo ? "sweeps " : "drives ") + target.defs[knob].label);
                    break;
                }
            }
        }
        return notes;
    }

    static void Append(StringBuilder names, string name) {
        if (names.Length > 0)
            names.Append(" → ");
        names.Append(name);
    }

    static string Plural(SignalKind kind) {
        return kind == SignalKind.Pool ? "pools" : kind == SignalKind.Echo ? "echoes" : "notes";
    }
}
