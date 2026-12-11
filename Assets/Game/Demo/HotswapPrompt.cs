using System.Collections.Generic;
using UnityEngine;

// The hotswap prompt: stand on a part lying on the ground and this offers what you can do with
// it right now: stash it in the case [E], or put it straight into the rack ([1]..[9]: into a free
// slot at any position, or in place of a module, which goes to the case). A found synth can be
// stashed or played at once. A small plate floats over the part; the numbered places show in the
// synth bar itself (RackHUD draws a triangle per free slot and a badge on each module it could
// replace, with the change in estimated DPS), so the order choice is visible where the chain is.
// Reordering everything else waits for a workbench.
public class HotswapPrompt : MonoBehaviour
{
    [SerializeField] EnvelopeWeapon weapon;
    [SerializeField] SynthPlayerInput playerInput;
    [SerializeField] KeyCode stashKey = KeyCode.E;


    PartPickup shown;
    List<HotswapOption> options = new List<HotswapOption>();
    readonly List<string> labels = new List<string>();
    readonly List<float> dps = new List<float>();
    float currentDps;
    Rect panel;
    float scale = 1f;
    GUIStyle title, body, row, rarityStyle;

    void Awake() {
        if (weapon == null)
            weapon = FindObjectOfType<EnvelopeWeapon>();
        if (playerInput == null && weapon != null)
            playerInput = weapon.GetComponent<SynthPlayerInput>();
    }

    void OnDisable() {
        if (Active == this)
            Active = null;
        if (playerInput != null)
            playerInput.SetBlocked(this, false);
    }

    // The prompt on screen now (null when not standing on a part), for the synth bar
    public static HotswapPrompt Active { get; private set; }
    public IReadOnlyList<HotswapOption> Options => options;
    // Estimated DPS change of option i
    public float DpsChange(int i) => i >= 0 && i < dps.Count ? dps[i] - currentDps : 0f;
    public bool ForModule => shown != null && shown.Module != null;

    void Update() {
        if (weapon == null)
            return;
        Active = shown != null ? this : (Active == this ? null : Active);
        PartPickup nearby = PartPickup.Nearby;
        if (nearby != shown) {
            shown = nearby;
            Rebuild();
        }
        if (shown == null) {
            if (Active == this)
                Active = null;
            if (playerInput != null)
                playerInput.SetBlocked(this, false);
            return;
        }
        Active = this;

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
                return weapon.Patch.HasSynth ? "Play it now (yours goes to the case)" : "Play it now";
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

    public void Choose(int index) {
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
        if (shown == null || weapon == null || HudVisibility.Hidden)
            return;
        EnsureStyles();
        scale = Faceplate.GuiScale();
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

        SynthTuning tuning = weapon.Tuning;
        string heading, subtitle;
        Color rim;
        if (shown.Module != null) {
            ModuleDef def = tuning.GetModule(shown.Module.kind);
            heading = def.displayName.ToUpper();
            subtitle = def.subtitle;
            rim = Faceplate.RarityColor(shown.Module.rarity);
        }
        else {
            heading = shown.Synth.name.ToUpper();
            subtitle = shown.Synth.Summary(tuning);
            rim = Faceplate.Jade;
        }
        int places = options.Count - 1;
        string keys = shown.Module != null
            ? "[E] stash" + (places > 0 ? "   [1" + (places > 1 ? "–" + Mathf.Min(9, places) : "") + "] slot in" : "")
            : "[E] stash   [1] play it";

        // A small plate floating over the part
        Vector2 screen = PixelView.ScreenOf(View.Lift(shown.transform.position, 0.9f));
        float w = Mathf.Max(220f, HudDraw.TextWidth(body, subtitle) + 24f), h = 74f;
        var plate = new Rect(Mathf.Round(screen.x / scale - w * 0.5f), Mathf.Round((Screen.height - screen.y) / scale - h), w, h);
        plate.x = Mathf.Clamp(plate.x, 8f, Screen.width / scale - w - 8f);
        plate.y = Mathf.Clamp(plate.y, 8f, Screen.height / scale - h - 170f);
        panel = plate;
        HudDraw.Fill(new Rect(plate.x, plate.y + 3f, plate.width, plate.height), new Color(0f, 0f, 0f, 0.5f));
        HudDraw.Fill(plate, rim);
        HudDraw.Fill(Faceplate.Inset(plate, 2f), Faceplate.Tw1);
        GUI.Label(new Rect(plate.x + 10f, plate.y + 5f, w - 20f, 22f), heading, title);
        if (shown.Module != null)
            GUI.Label(new Rect(plate.x + 10f, plate.y + 5f, w - 20f, 22f), shown.Module.rarity.ToString().ToUpper(), rarityStyle);
        GUI.Label(new Rect(plate.x + 10f, plate.y + 27f, w - 20f, 18f), subtitle, body);
        GUI.Label(new Rect(plate.x + 10f, plate.y + 48f, w - 20f, 20f), keys, row);
        if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && plate.Contains(Event.current.mousePosition)) {
            Choose(0);
            Event.current.Use();
        }
    }

    void EnsureStyles() {
        if (title != null)
            return;
        title = Faceplate.Label(16, Faceplate.Br6);
        rarityStyle = Faceplate.Label(12, Faceplate.Pa1, TextAnchor.MiddleRight);
        body = Faceplate.Label(13, Faceplate.Tw6);
        row = Faceplate.Readout(15, Faceplate.Le3);
    }
}
