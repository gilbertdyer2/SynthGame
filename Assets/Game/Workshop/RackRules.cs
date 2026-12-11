// When the rack may be edited. In a run the rack is locked except at a workbench (parts can still
// be hotswapped in when picked up). Scenes without a run (the ADSR practice arena) are a practice
// room where everything is editable. Dev toggles override both.
public static class RackRules
{
    // Dev: edit anywhere, as before workbenches
    public static bool DevEditAnywhere;
    // Dev: widening windows costs no spare parts
    public static bool DevFreeUpgrades;
    // Dev: the synth's shape and waveforms can be changed by hand (normally they come with the synth)
    public static bool DevFreeSynth;

    public static bool PracticeRoom => RunManager.Instance == null;
    public static bool AtBench => Workbench.PlayerAtBench != null;
    public static bool CanEdit => DevEditAnywhere || PracticeRoom || AtBench;
    public static bool CanUpgrade => DevFreeUpgrades || CanEdit;
}
