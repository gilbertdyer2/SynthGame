using TMPro;
using UnityEngine;

// A workbench: stand at it and the rack opens for free editing (reorder, swap from the case,
// set notches, widen windows with spare parts, merge duplicates, salvage, aim the Mod Wheel,
// swap synths). A training dummy stands next to it to try the build on. Placeholder look: a
// sprite table in an upright frame with a jade ring on the floor, like the training dummies.
public class Workbench : MonoBehaviour
{
    [SerializeField] float radius = 2.4f;

    static Workbench current;
    PlayerController player;
    SpriteRenderer ring;

    // The bench the player is standing at, or null
    public static Workbench PlayerAtBench => current != null && current.isActiveAndEnabled ? current : null;

    public static Workbench Create(Vector2 position, Transform parent, bool withDummy = true) {
        var root = new GameObject("Workbench");
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(position.x, position.y, 0f);
        var bench = root.AddComponent<Workbench>();

        // Ground: a jade ring marking where the bench works
        bench.ring = RuntimeArt.CreateSprite("Ring", RuntimeArt.Circle, new Color(0.35f, 0.85f, 0.7f, 0.16f),
                                             Vector2.one * bench.radius * 2f, -5, root.transform);
        // The table itself: a low block, legs, and a little synth on top
        Transform frame = View.CreateUprightFrame(root.transform, 0.45f);
        RuntimeArt.CreateSprite("Top", RuntimeArt.Square, new Color(0.36f, 0.27f, 0.2f), new Vector2(1.6f, 0.22f), 0, frame)
                  .transform.localPosition = new Vector3(0f, 0.25f, 0f);
        RuntimeArt.CreateSprite("LegL", RuntimeArt.Square, new Color(0.25f, 0.19f, 0.15f), new Vector2(0.14f, 0.6f), 0, frame)
                  .transform.localPosition = new Vector3(-0.65f, -0.15f, 0f);
        RuntimeArt.CreateSprite("LegR", RuntimeArt.Square, new Color(0.25f, 0.19f, 0.15f), new Vector2(0.14f, 0.6f), 0, frame)
                  .transform.localPosition = new Vector3(0.65f, -0.15f, 0f);
        RuntimeArt.CreateSprite("Synth", RuntimeArt.Square, new Color(0.18f, 0.2f, 0.24f), new Vector2(0.9f, 0.2f), 1, frame)
                  .transform.localPosition = new Vector3(0f, 0.46f, 0f);
        RuntimeArt.CreateSprite("Keys", RuntimeArt.Square, new Color(0.35f, 0.9f, 0.75f), new Vector2(0.7f, 0.05f), 2, frame)
                  .transform.localPosition = new Vector3(0f, 0.44f, 0f);

        var label = CreateLabel(root.transform, "WORKBENCH", new Vector2(0f, -bench.radius * 0.55f));
        label.color = new Color(0.6f, 1f, 0.85f, 0.6f);

        if (withDummy)
            CreateDummy(position + View.ScreenRight2D * 3.2f + View.ScreenUp2D * 0.6f, root.transform);
        return bench;
    }

    // The bench's test dummy (built at runtime the way SceneBuildKit.CreateDummy does in the editor)
    static void CreateDummy(Vector2 position, Transform parent) {
        var root = new GameObject("Bench Dummy");
        root.SetActive(false);
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(position.x, position.y, 0f);
        var size = new Vector2(0.7f, 1.5f);
        root.AddComponent<BoxCollider2D>().size = size;
        root.AddComponent<Health>();
        root.AddComponent<Damageable>();
        RuntimeArt.CreateSprite("Shadow", RuntimeArt.Circle, new Color(0f, 0f, 0f, 0.35f), new Vector2(size.x * 1.3f, size.x * 1.1f), 1, root.transform);
        Transform frame = View.CreateUprightFrame(root.transform, size.y * 0.5f);
        RuntimeArt.CreateSprite("Body", RuntimeArt.Square, new Color(0.85f, 0.55f, 0.35f), size, 0, frame);
        var readout = CreateLabel(frame, "", Vector2.zero, upright: true);
        readout.transform.localPosition = new Vector3(0f, size.y * 0.5f + size.x + 0.4f, 0f);
        var dummy = root.AddComponent<TrainingDummy>();
        dummy.SetReadout(readout);
        root.SetActive(true);
    }

    static TextMeshPro CreateLabel(Transform parent, string text, Vector2 offset, bool upright = false) {
        var go = new GameObject("Label");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(offset.x, offset.y, -0.01f);
        if (!upright)
            go.transform.rotation = View.GroundRotation;
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = 2.4f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.rectTransform.sizeDelta = new Vector2(6f, 1.2f);
        tmp.sortingOrder = 50;
        go.layer = PixelView.OverlayLayer;
        return tmp;
    }

    void Update() {
        if (player == null)
            player = PlayerController.Instance != null ? PlayerController.Instance : FindObjectOfType<PlayerController>();
        if (player == null)
            return;
        bool near = !player.IsDead && ((Vector2)player.transform.position - (Vector2)transform.position).sqrMagnitude <= radius * radius;
        if (near)
            current = this;
        else if (current == this)
            current = null;
        if (ring != null)
            ring.color = new Color(0.35f, 0.85f, 0.7f, near ? 0.3f : 0.16f);
    }

    void OnDisable() {
        if (current == this)
            current = null;
    }
}
