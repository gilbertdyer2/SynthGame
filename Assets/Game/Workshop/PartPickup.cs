using System.Collections.Generic;
using TMPro;
using UnityEngine;

// A part lying on the ground: a module or a synth. Walk onto it and the hotswap prompt
// (HotswapPrompt) offers to stash it in the case or put it straight into the rack. Whatever a
// hotswap pushes out with nowhere to go is left on the ground as a new pickup.
public class PartPickup : MonoBehaviour
{
    [SerializeField] float radius = 1.1f;

    static readonly List<PartPickup> active = new List<PartPickup>();
    PlayerController player;
    Transform visual;
    TextMeshPro label;
    float spin;

    public ModuleInstance Module { get; private set; }
    public SynthUnit Synth { get; private set; }
    public static IReadOnlyList<PartPickup> Active => active;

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

    public static PartPickup Drop(ModuleInstance module, Vector2 position, SynthTuning tuning) {
        var pickup = Create(position);
        pickup.Module = module;
        ModuleDef def = tuning.GetModule(module.kind);
        pickup.Dress(def.displayName, RarityInfo.DisplayColor(module.rarity), module.IsModulator ? new Color(0.65f, 0.5f, 0.95f) : new Color(0.75f, 0.78f, 0.85f));
        return pickup;
    }

    public static PartPickup Drop(SynthUnit unit, Vector2 position) {
        var pickup = Create(position);
        pickup.Synth = unit;
        pickup.Dress(unit.name, unit.Drifting ? new Color(1f, 0.7f, 0.3f) : new Color(0.35f, 0.9f, 0.75f), new Color(0.2f, 0.22f, 0.27f));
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
        root.transform.position = new Vector3(position.x, position.y, 0f);
        return root.AddComponent<PartPickup>();
    }

    void Dress(string title, Color accent, Color body) {
        RuntimeArt.CreateSprite("Glow", RuntimeArt.Circle, new Color(accent.r, accent.g, accent.b, 0.25f), Vector2.one * 1.3f, -4, transform);
        Transform frame = View.CreateUprightFrame(transform, 0.5f);
        visual = new GameObject("Part").transform;
        visual.SetParent(frame, false);
        RuntimeArt.CreateSprite("Body", RuntimeArt.Square, body, new Vector2(0.55f, 0.4f), 3, visual);
        RuntimeArt.CreateSprite("Edge", RuntimeArt.Square, accent, new Vector2(0.55f, 0.07f), 4, visual)
                  .transform.localPosition = new Vector3(0f, 0.2f, 0f);
        RuntimeArt.CreateSprite("Knob", RuntimeArt.Circle, accent, new Vector2(0.16f, 0.16f), 4, visual);

        var go = new GameObject("Label");
        go.layer = PixelView.OverlayLayer;
        go.transform.SetParent(frame, false);
        go.transform.localPosition = new Vector3(0f, 0.75f, 0f);
        label = go.AddComponent<TextMeshPro>();
        label.text = title;
        label.fontSize = 2f;
        label.color = accent;
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = false;
        label.sortingOrder = 50;
        label.rectTransform.sizeDelta = new Vector2(6f, 1f);
    }

    // Replaces what's lying here (the prompt swapped something out)
    public void Hold(ModuleInstance module, SynthTuning tuning) {
        Vector2 at = transform.position;
        Destroy(gameObject);
        Drop(module, at, tuning);
    }

    public void Hold(SynthUnit unit) {
        Vector2 at = transform.position;
        Destroy(gameObject);
        Drop(unit, at);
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
        spin += Time.deltaTime;
        if (visual != null)
            visual.localPosition = new Vector3(0f, Mathf.Sin(spin * 2.2f) * 0.08f, 0f);
    }
}
