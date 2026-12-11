using System;
using System.Collections.Generic;
using UnityEngine;

// The generator's knobs (the launch menu's settings panel and the Room Generator window edit
// these). Saved to PlayerPrefs as JSON. Values mirror the Room Kit mock's controls.
[Serializable]
public class StretchSettings
{
    public const string PrefsKey = "SynthGame.StretchSettings";

    public static readonly string[] Flows = { "breathing", "fork", "spine", "crescendo" };
    public static readonly string[] FlowNames = { "Breathing climb", "Fork and rejoin", "Terrace spine", "Crescendo" };
    public static readonly string[] Climbs = { "terraced", "rolling", "steady" };
    public static readonly string[] IndoorModes = { "side", "both", "path" };
    public static readonly string[] VeilModes = { "all", "exit", "off" };

    [Tooltip("0 = a new random seed every run")]
    public int seed = 0;
    public string area = "low";
    public string flow = "breathing";
    [Tooltip("Rooms on the main path (before the finale)")]
    [Range(3, 14)] public int rooms = 7;
    [Range(0f, 1f)] public float specials = 0.45f;
    [Range(0f, 1f)] public float stairFights = 0.5f;
    [Range(0f, 1f)] public float indoor = 0.18f;
    [Tooltip("Size multiplier for open and middle rooms")]
    [Range(0.9f, 1.8f)] public float size = 1.3f;
    [Range(0f, 1f)] public float alleys = 0.35f;
    [Tooltip("Chance of a run of 2-3 close indoor rooms on the path")]
    [Range(0f, 1f)] public float indoorRuns = 0.6f;
    [Tooltip("side: indoor rooms are side rooms / fork branches; path: on the main path; both")]
    public string indoorAs = "side";
    public string climb = "terraced";
    [Tooltip("Empty = the area's own")]
    public string time = "";
    public string weather = "";
    [Tooltip("Red veils that seal a room during its fight: all openings, the exit only, or none")]
    public string veils = "all";
    [Tooltip("Enemies at all (off = walk the stretch)")]
    public bool fights = true;
    public bool ending = true;
    [Tooltip("Room types switched off for this run (ids)")]
    public List<string> disabled = new List<string>();
    [Tooltip("Use authored variants where a type has them")]
    public bool useVariants = true;
    [Tooltip("Generate just this type between two landings (editor previews)")]
    public string single = "";
    [Tooltip("Build the tutorial's fixed chain of rooms instead of a generated climb (TutorialStretch)")]
    public bool tutorial;

    public bool Disabled(string type) => disabled != null && disabled.Contains(type);

    public void SetDisabled(string type, bool off) {
        disabled ??= new List<string>();
        if (off && !disabled.Contains(type))
            disabled.Add(type);
        else if (!off)
            disabled.Remove(type);
    }

    public StretchSettings Clone() {
        var copy = (StretchSettings)MemberwiseClone();
        copy.disabled = new List<string>(disabled ?? new List<string>());
        return copy;
    }

    public int ResolveSeed() => seed != 0 ? seed : UnityEngine.Random.Range(1, 99999);

    public static StretchSettings Load() {
        string json = PlayerPrefs.GetString(PrefsKey, "");
        if (!string.IsNullOrEmpty(json)) {
            try {
                var s = JsonUtility.FromJson<StretchSettings>(json);
                if (s != null)
                    return s;
            } catch (Exception) {
                // stale or broken prefs: fall back to defaults
            }
        }
        return new StretchSettings();
    }

    public void Save() {
        PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
    }
}
