// What each module type does under the Signal Stages rules (docs: the "Signal Stages" design
// page). The role decides how the rack is read; a module's own code only says what it does to
// a signal.
//  - Note:     changes how the current signal moves (size, speed, range, curve, seeking)
//  - Hit:      changes what happens to whatever the current signal hits
//  - Split:    turns the current signal into several; the rest of the rack applies to each
//  - Spawn:    makes a new signal at a hook and ends the stage: everything to its right belongs
//              to the child, the parent keeps only what came before
//  - Modifier: drives the device to its right (the last slot wraps to the first)
//  - Routing:  changes how the rack is read
public enum ModuleRole { Modifier, Note, Hit, Split, Spawn, Routing }

public static class StageRoles
{
    public static ModuleRole Of(ModuleKind kind) {
        switch (kind) {
            case ModuleKind.Lfo:
            case ModuleKind.Envelope:
            case ModuleKind.Gate:
            case ModuleKind.Clock:
                return ModuleRole.Modifier;
            case ModuleKind.Filter:
            case ModuleKind.Pitch:
            case ModuleKind.Spatial:
            case ModuleKind.Phaser:
                return ModuleRole.Note;
            case ModuleKind.Distortion:
            case ModuleKind.Compressor:
            case ModuleKind.Bitcrush:
            case ModuleKind.Decay:
                return ModuleRole.Hit;
            case ModuleKind.Chorus:
                return ModuleRole.Split;
            case ModuleKind.Delay:
            case ModuleKind.Reverb:
            case ModuleKind.Arpeggiator:
                return ModuleRole.Spawn;
            default:
                return ModuleRole.Routing;
        }
    }

    public static bool IsModifier(ModuleKind kind) => Of(kind) == ModuleRole.Modifier;

    // The hook a Spawn listens to unless a Gate or Clock in front of it changes it
    public static SignalHook DefaultHook(ModuleKind kind) {
        return kind == ModuleKind.Arpeggiator ? SignalHook.Beat : SignalHook.Hit;
    }

    // What a Spawn makes
    public static SignalKind ChildKind(ModuleKind kind) {
        switch (kind) {
            case ModuleKind.Reverb: return SignalKind.Pool;
            case ModuleKind.Delay:  return SignalKind.Echo;
            default:                return SignalKind.Note;
        }
    }

    // Module types that have an effect ShareSet in the Wwise project (tools/wwise_rack_setup.py)
    public static bool HasShareSet(ModuleKind kind) {
        switch (kind) {
            case ModuleKind.Delay:
            case ModuleKind.Distortion:
            case ModuleKind.Filter:
            case ModuleKind.Chorus:
            case ModuleKind.Compressor:
            case ModuleKind.Reverb:
                return true;
            default:
                return false;
        }
    }

    public static string Name(ModuleRole role) {
        return role == ModuleRole.Modifier ? "Modifier" : role.ToString();
    }
}
