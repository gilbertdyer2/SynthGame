using System.Collections.Generic;
using TMPro;
using UnityEngine;

// A part lying on the ground: a module or a synth. Walk onto it and the hotswap prompt
// (HotswapPrompt) offers to stash it in the case or put it straight into the rack. Whatever a
// hotswap pushes out with nowhere to go is left on the ground as a new pickup. Its look is
// DropVisual's (bobbing on the music, a floor ring, beams by rarity); its name shows only when the
// player is near, so a room full of loot doesn't fill with text.
public class PartPickup : MonoBehaviour
{
    [SerializeField] float radius = 1.1f;
    [Tooltip("The name shows when the player is this close (and not standing on it: the prompt names it then)")]
    [SerializeField] float labelRange = 3.5f;

    static readonly List<PartPickup> active = new List<PartPickup>();
    PlayerController player;
    DropVisual visual;
    TextMeshPro label;
    Color labelColor;
    float labelAlpha;

    public ModuleInstance Module { get; private set; }
    public SynthUnit Synth { get; private set; }
    public static IReadOnlyList<PartPickup> Active => active;
    public DropVisual Visual => visual;
    public bool LabelShown => label != null && label.enabled;

    // The pickup the player is standing on (closest one), or null
    public static PartPickup Nearby {
        get {
            PartPickup best = null;
            float bestDistance = float.MaxValue;
            foreach (var pickup in active) {
                if (pickup == null || pickup.player == null)
                    continue;
                float d = ((Vector2)pickup.player.transform.position - (Vector2)pickup.transform.position).sqrMagnitude;
                if (d <= pickup.radius * pickup.radius && d < bestDistance) {
                    bestDistance = d;
                    best = pickup;
                }
            }
            return best;
        }
    }

    public static PartPickup Drop(ModuleInstance module, Vector2 position, SynthTuning tuning, bool landing = true) {
        var pickup = Create(position);
        pickup.Module = module;
        ModuleDef def = tuning.GetModule(module.kind);
        pickup.Dress(DropLook.Of(module), def.displayName, RarityInfo.DisplayColor(module.rarity), landing);
        return pickup;
    }

    public static PartPickup Drop(SynthUnit unit, Vector2 position, bool landing = true) {
        var pickup = Create(position);
        pickup.Synth = unit;
        pickup.Dress(DropLook.Of(unit), unit.name, unit.Drifting ? new Color(1f, 0.7f, 0.3f) : new Color(0.35f, 0.9f, 0.75f), landing);
        return pickup;
    }

    public static void ClearAll() {
        foreach (var pickup in active.ToArray()) {
            if (pickup != null)
                Destroy(pickup.gameObject);
        }
        active.Clear();
    }

    static PartPickup Create(Vector2 position) {
        var root = new GameObject("Part Pickup");
        root.transform.position = Ground.On(position);
        return root.AddComponent<PartPickup>();
    }

    void Dress(DropLook look, string title, Color accent, bool landing) {
        visual = gameObject.AddComponent<DropVisual>();
        visual.Init(look, landing);

        Transform frame = View.CreateUprightFrame(transform, 0f);
        var go = new GameObject("Label");
        go.layer = PixelView.OverlayLayer;
        go.transform.SetParent(frame, false);
        go.transform.localPosition = new Vector3(0f, visual.TopHeight + 0.15f, 0f);
        label = go.AddComponent<TextMeshPro>();
        label.text = title;
        label.fontSize = 2f;
        label.color = accent;
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = false;
        label.sortingOrder = 50;
        label.rectTransform.sizeDelta = new Vector2(6f, 1f);
        labelColor = accent;
        SetLabelAlpha(0f);
    }

    void SetLabelAlpha(float a) {
        labelAlpha = a;
        label.color = new Color(labelColor.r, labelColor.g, labelColor.b, labelColor.a * a);
        label.enabled = a > 0.01f;
    }

    // Replaces what's lying here (the prompt swapped something out)
    public void Hold(ModuleInstance module, SynthTuning tuning) {
        Vector2 at = transform.position;
        Destroy(gameObject);
        Drop(module, at, tuning, false);
    }

    public void Hold(SynthUnit unit) {
        Vector2 at = transform.position;
        Destroy(gameObject);
        Drop(unit, at, false);
    }

    void OnEnable() {
        active.Add(this);
    }

    void OnDisable() {
        active.Remove(this);
    }

    void Update() {
        if (player == null)
            player = PlayerController.Instance != null ? PlayerController.Instance : FindObjectOfType<PlayerController>();
        if (label == null)
            return;
        bool near = player != null && Nearby != this
            && ((Vector2)player.transform.position - (Vector2)transform.position).sqrMagnitude <= labelRange * labelRange;
        float target = near ? 1f : 0f;
        if (!Mathf.Approximately(labelAlpha, target))
            SetLabelAlpha(Mathf.MoveTowards(labelAlpha, target, Time.deltaTime * 6f));
    }
}
