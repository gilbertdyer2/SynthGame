using UnityEngine;

// Faint ring showing how far the current patch's notes reach (harsh = shorter)
[RequireComponent(typeof(LineRenderer))]
public class RangeIndicator : MonoBehaviour
{
    [SerializeField] EnvelopeWeapon weapon;
    [SerializeField] int segments = 64;
    [SerializeField] Color pureColor = new Color(0.4f, 0.85f, 1f, 0.25f);
    [SerializeField] Color harshColor = new Color(1f, 0.35f, 0.45f, 0.25f);

    LineRenderer line;

    void Awake() {
        line = GetComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = segments;
        if (weapon == null)
            weapon = GetComponentInParent<EnvelopeWeapon>();
    }

    void OnEnable() {
        if (weapon != null)
            weapon.PatchChanged += Redraw;
        HudVisibility.Changed += ShowOrHide;
        ShowOrHide();
    }

    void OnDisable() {
        if (weapon != null)
            weapon.PatchChanged -= Redraw;
        HudVisibility.Changed -= ShowOrHide;
    }

    // Part of the HUD: hidden with it
    void ShowOrHide() {
        if (line != null)
            line.enabled = !HudVisibility.Hidden;
    }

    void Start() {
        if (weapon != null && weapon.Stats != null)
            Redraw(weapon.Stats);
    }

    void Redraw(PatchStats stats) {
        // The ring is drawn in local space; undo any scale on the parent
        Vector3 scale = transform.lossyScale;
        float radius = stats.Range + weapon.MuzzleOffset;
        for (int i = 0; i < segments; i++) {
            float angle = i * Mathf.PI * 2f / segments;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius / scale.x, Mathf.Sin(angle) * radius / scale.y, 0f));
        }
        Color color = Color.Lerp(pureColor, harshColor, stats.Tone.harshness);
        line.startColor = color;
        line.endColor = color;
    }
}
