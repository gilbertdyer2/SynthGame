using System;
using TMPro;
using UnityEngine;

// Exit door: a solid blocker while locked; once open, walking into its trigger raises Entered
public class RoomDoor : MonoBehaviour
{
    [SerializeField] Collider2D blocker;
    [SerializeField] Renderer visual;
    [SerializeField] TextMeshPro label;
    [SerializeField] Color lockedColor = new Color(0.55f, 0.18f, 0.22f);
    [SerializeField] Color openColor = new Color(0.3f, 0.95f, 0.6f);
    [SerializeField] string lockedText = "LOCKED";
    [SerializeField] string openText = "EXIT";

    public bool IsOpen { get; private set; }
    public event Action Entered;

    void Awake() {
        SetOpen(false);
    }

    // For doors assembled at runtime (VoxelRoom)
    public void Setup(Collider2D doorBlocker, Renderer doorVisual, TextMeshPro doorLabel, string textWhenOpen = null) {
        blocker = doorBlocker;
        visual = doorVisual;
        label = doorLabel;
        if (!string.IsNullOrEmpty(textWhenOpen))
            openText = textWhenOpen;
        SetOpen(IsOpen);
    }

    public void Open() {
        if (!IsOpen) {
            SetOpen(true);
            Fx.Ring(transform.position, 2.5f, openColor, 0.5f, 0.15f);
        }
    }

    public void Close() => SetOpen(false);

    void SetOpen(bool open) {
        IsOpen = open;
        if (blocker != null)
            blocker.enabled = !open;
        if (label != null)
            label.text = open ? openText : lockedText;
    }

    void Update() {
        if (visual == null)
            return;
        Color color = IsOpen ? openColor : lockedColor;
        // Pulse brightness (the door is an opaque block, so alpha would do nothing)
        if (IsOpen)
            color *= 0.75f + 0.25f * Mathf.Sin(Time.time * 4f);
        color.a = 1f;
        RuntimeArt.SetColor(visual, color);
    }

    void OnTriggerEnter2D(Collider2D other) => CheckEnter(other);
    void OnTriggerStay2D(Collider2D other) => CheckEnter(other);

    void CheckEnter(Collider2D other) {
        if (IsOpen && other.GetComponentInParent<PlayerController>() is PlayerController player && !player.IsDead)
            Entered?.Invoke();
    }
}
