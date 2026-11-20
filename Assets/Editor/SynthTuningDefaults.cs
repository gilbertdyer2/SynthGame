using UnityEditor;
using UnityEngine;

// Writes the code defaults for envelope shapes and rack modules into SynthTuning.asset.
// Run it after changing EnvelopeShapeDef.Defaults() or ModuleDef.Defaults() (assets keep
// their saved arrays otherwise). Scalar tuning values are left as they are.
public static class SynthTuningDefaults
{
    [MenuItem("SynthGame/Reset Synth Tuning Shapes + Modules To Code Defaults")]
    public static void ResetFromMenu() {
        if (EditorUtility.DisplayDialog("Reset shapes and modules?",
                                        "Overwrites the shapes and modules arrays in " + SceneBuildKit.TuningPath + " with the code defaults.",
                                        "Reset", "Cancel"))
            Apply();
    }

    // Unity -batchmode -executeMethod SynthTuningDefaults.ApplyFromCommandLine -quit
    public static void ApplyFromCommandLine() {
        Apply();
    }

    static void Apply() {
        SynthTuning tuning = SceneBuildKit.EnsureTuning();
        tuning.shapes = EnvelopeShapeDef.Defaults();
        tuning.modules = ModuleDef.Defaults();
        EditorUtility.SetDirty(tuning);
        AssetDatabase.SaveAssets();
        Debug.Log("SynthTuning shapes and modules reset to code defaults");
    }
}
