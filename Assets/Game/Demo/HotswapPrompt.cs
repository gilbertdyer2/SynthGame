using System.Collections.Generic;
using UnityEngine;

// The hotswap prompt: stand on a part lying on the ground and this offers what you can do with
// it right now: stash it in the case [E], or put it straight into the rack ([1]..[9]: into a free
// slot at any position, or in place of a module, which goes to the case). A found synth can be
// stashed or played at once. Each option shows the chain it makes and its estimated DPS, so the
// order choice is visible. Reordering everything else waits for a workbench.
public class HotswapPrompt : MonoBehaviour
{
    [SerializeField] EnvelopeWeapon weapon;
    [SerializeField] SynthPlayerInput playerInput;
    [SerializeField] KeyCode stashKey = KeyCode.E;

    const float RefWidth = 1600f, RefHeight = 900f;
    const float Width = 520f, RowHeight = 24f;

    PartPickup shown;
    List<HotswapOption> options = new List<HotswapOption>();
    readonly List<string> labels = new List<string>();
    readonly List<float> dps = new List<float>();
    float currentDps;
    Rect panel;
    float scale = 1f;
    GUIStyle title, body, row, tiny;

    void Awake() {
        if (weapon == null)
            weapon = FindObjectOfType<EnvelopeWeapon>();
        if (playerInput == null && weapon != null)
            playerInput = weapon.GetComponent<SynthPlayerInput>();
    }

    void OnDisable() {
        if (playerInput != null)
            playerInput.SetBlocked(this, false);
    }

    void Update() {
        if (weapon == null)
            return;
        PartPickup nearby = PartPickup.Nearby;
        if (nearby != shown) {
            shown = nearby;
            Rebuild();
        }
        if (shown == null) {
            if (playerInput != null)
                playerInput.SetBlocked(this, false);
            return;
        }

        Vector2 m = Input.mousePosition;
        m = new Vector2(m.x, Screen.height - m.y) / scale;
        if (playerInput != null && !Input.GetMouseButton(0))
            playerInput.SetBlocked(this, panel.Contains(m));

        if (Input.GetKeyDown(stashKey))
            Choose(0);
        for (int i = 1; i < options.Count && i <= 9; i++) {
            if (Input.GetKeyDown(KeyCode.Alpha0 + i))
                Choose(i);
        }
    }

    void Rebuild() {
        options.Clear();
        labels.Clear();
        dps.Clear();
        if (shown == null)
            return;
        SynthTuning tuning = weapon.Tuning;
        currentDps = DpsEstimator.Estimate(weapon.Stats, tuning);
        options = shown.Module != null ? Hotswap.OptionsFor(weapon.Patch.rack, shown.Module) : Hotswap.OptionsFor(shown.Synth);
        foreach (var option in options) {
            SynthPatch trial = weapon.Patch.Clone();
            ModuleInventory trialCase = weapon.Inventory.Clone();
            ModuleInstance part = shown.Module?.Clone();
            bool ok = part != null
                ? Hotswap.Apply(trial, trialCase, part, option, out _)
                : Hotswap.Apply(trial, trialCase, shown.Synth.Clone(), option, out _);
            dps.Add(ok ? DpsEstimator.Estimate(PatchStats.Compute(trial, tuning), tuning) : 0f);
            labels.Add(Describe(option, trial, part));
        }
    }

    string Describe(HotswapOption option, SynthPatch result, ModuleInstance part) {
        ModuleInventory inventory = weapon.Inventory;
        switch (option.action) {
            case HotswapAction.Stash:
                return shown.Module != null
                    ? "Stash in the case (" + inventory.Count + "/" + inventory.Capacity + ")" + (inventory.IsFull ? ": full, it stays here" : "")
                    : "Stash in the case (synths)";
            case HotswapAction.EquipSynth:
                return "Play it now (yours goes to the case)";
            case HotswapAction.Replace:
                string replaced = weapon.Tuning.GetModule(weapon.Patch.rack.ModuleAt(option.device).kind).displayName;
                return "Replace " + replaced + ":  " + Chain(result, part);
            default:
                return "Add:  " + Chain(result, part);
        }
    }

    // "LFO › Synth › Delay › Filter", with the new part marked
    string Chain(SynthPatch patch, ModuleInstance part) {
        var parts = new List<string>();
        Rack rack = patch.rack;
        for (int d = 0; d < rack.DeviceCount; d++) {
            if (rack.IsSynth(d)) {
                parts.Add("Synth");
                continue;
            }
            ModuleInstance m = rack.ModuleAt(d);
            string name = weapon.Tuning.GetModule(m.kind).displayName;
            parts.Add(m == part ? "[" + name + "]" : name);
        }
        return string.Join(" › ", parts);
    }

    void Choose(int index) {
        if (shown == null || index < 0 || index >= options.Count)
            return;
        PartPickup pickup = shown;
        bool ok;
        if (pickup.Module != null) {
            ok = Hotswap.Apply(weapon.Patch, weapon.Inventory, pickup.Module, options[index], out ModuleInstance displaced);
            if (!ok)
                return;
            if (displaced != null)
                pickup.Hold(displaced, weapon.Tuning);
            else
                Destroy(pickup.gameObject);
        }
        else {
            ok = Hotswap.Apply(weapon.Patch, weapon.Inventory, pickup.Synth, options[index], out SynthUnit displaced);
            if (!ok)
                return;
            if (displaced != null)
                pickup.Hold(displaced);
            else
                Destroy(pickup.gameObject);
        }
        weapon.RackChanged();
        shown = null;
    }

    void OnGUI() {
        if (shown == null || weapon == null)
            return;
        EnsureStyles();
        scale = Mathf.Clamp(Mathf.Min(Screen.width / RefWidth, Screen.height / RefHeight), 0.7f, 3f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;

        SynthTuning tuning = weapon.Tuning;
        string heading, subtitle, detail;
        if (shown.Module != null) {
            ModuleDef def = tuning.GetModule(shown.Module.kind);
            heading = def.displayName + "  ·  " + shown.Module.rarity;
            subtitle = def.subtitle;
            KnobDef k = def.knobs.Length > 0 ? def.knobs[0] : null;
            detail = k != null ? k.label + ": " + k.lowEnd + "  ◂  " + Pips(shown.Module.knobs[0], k, tuning) + "  ▸  " + k.highEnd : "";
            if (shown.Module.IsLfo)
                detail += "   (" + ModuleDef.LfoWaveNames[Mathf.Clamp(shown.Module.wave, 0, 3)] + " wave)";
        }
        else {
            heading = shown.Synth.name;
            subtitle = shown.Synth.Summary(tuning);
            detail = shown.Synth.Drifting ? "Old and unstable: its " + shown.Synth.device.drift.knob + " drifts a notch past its window both ways." : "A found synth: its knob windows were rolled when it dropped.";
        }

        float height = 86f + options.Count * RowHeight;
        panel = new Rect((width - Width) * 0.5f, 90f, Width, height);
        HudDraw.Fill(panel, new Color(0.08f, 0.09f, 0.12f, 0.92f));
        HudDraw.Outline(panel, shown.Module != null ? RarityInfo.DisplayColor(shown.Module.rarity) : new Color(0.35f, 0.9f, 0.75f), 2f);
        GUI.Label(new Rect(panel.x + 12, panel.y + 8, Width - 24, 22), heading, title);
        GUI.Label(new Rect(panel.x + 12, panel.y + 30, Width - 24, 18), subtitle, body);
        GUI.Label(new Rect(panel.x + 12, panel.y + 50, Width - 24, 30), detail, tiny);

        float y = panel.y + 82f;
        for (int i = 0; i < options.Count; i++) {
            string key = i == 0 ? "[E]" : "[" + i + "]";
            float delta = dps[i] - currentDps;
            string est = options[i].action == HotswapAction.Stash ? "" : "  est. DPS " + dps[i].ToString("0") + " (" + (delta >= 0f ? "+" : "") + delta.ToString("0") + ")";
            if (GUI.Button(new Rect(panel.x + 8, y, Width - 16, RowHeight - 2), key + "  " + labels[i] + est, row))
                Choose(i);
            y += RowHeight;
        }
    }

    static string Pips(Knob knob, KnobDef def, SynthTuning tuning) {
        int count = def.NotchCount(tuning.knobNotches);
        var chars = new char[count];
        for (int n = 0; n < count; n++)
            chars[n] = n == knob.notch ? '●' : (n >= knob.lo && n <= knob.Hi ? '○' : '·');
        return new string(chars);
    }

    void EnsureStyles() {
        if (title != null)
            return;
        title = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
        body = new GUIStyle(GUI.skin.label) { fontSize = 12 };
        tiny = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
        row = new GUIStyle(GUI.skin.button) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
    }
}
