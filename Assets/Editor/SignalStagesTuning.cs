using System.Collections.Generic;
using UnityEditor;

// Adds the Signal Stages modules to SynthTuning.asset and copies each module's gain from the code
// defaults, leaving every other saved value (knob spans, shapes) as it is. Unlike
// SynthTuningDefaults it doesn't overwrite tuned modules.
public static class SignalStagesTuning
{
    [MenuItem("SynthGame/Add Signal Stages Modules To Synth Tuning")]
    public static void ApplyFromMenu() {
        Apply();
    }

    // tools/unity.sh method SignalStagesTuning.ApplyFromCommandLine
    public static void ApplyFromCommandLine() {
        Apply();
    }

    static void Apply() {
        SynthTuning tuning = SceneBuildKit.EnsureTuning();
        var modules = new List<ModuleDef>(tuning.modules ?? new ModuleDef[0]);
        int added = 0;
        foreach (var def in ModuleDef.Defaults()) {
            ModuleDef existing = modules.Find(m => m.kind == def.kind);
            if (existing == null) {
                modules.Add(def);
                added++;
            }
            else {
                existing.gainDb = def.gainDb;
            }
        }
        tuning.modules = modules.ToArray();
        EditorUtility.SetDirty(tuning);
        AssetDatabase.SaveAssets();
        UnityEngine.Debug.Log("SynthTuning: added " + added + " Signal Stages modules, gains set from code defaults");
    }
}
