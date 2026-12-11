// When the rack may be edited. For now the rack can be edited anywhere (DevEditAnywhere starts on;
// the F1 dev panel turns it off). With it off, a run locks the rack except at a workbench (parts can
// still be hotswapped in when picked up); scenes without a run (the ADSR practice arena) are a
// practice room where everything is editable, and so is the tutorial while it runs (PracticeArea,
// set by TutorialDirector).
public static class RackRules
{
    // Edit anywhere (knobs, the synth, effects); on by default for now, off = only at workbenches
    public static bool DevEditAnywhere = true;
    // Dev: widening windows costs no spare parts
    public static bool DevFreeUpgrades;
    // Dev: the synth's shape and waveforms can be changed by hand (normally they come with the synth)
    public static bool DevFreeSynth;
    // The tutorial: its lessons are taught by editing the rack wherever the player stands
    public static bool PracticeArea;

    public static bool PracticeRoom => RunManager.Instance == null;
    public static bool AtBench => Workbench.PlayerAtBench != null;
    public static bool CanEdit => DevEditAnywhere || PracticeRoom || PracticeArea || AtBench;
    public static bool CanUpgrade => DevFreeUpgrades || CanEdit;
}
