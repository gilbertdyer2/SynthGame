using System;
using TMPro;
using UnityEngine;

// Exit door: a solid blocker while locked; once open, walking into its trigger raises Entered
public class RoomDoor : MonoBehaviour
{
    [SerializeField] Collider2D blocker;
    [SerializeField] SpriteRenderer visual;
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
        if (IsOpen)
            color.a = 0.65f + 0.35f * Mathf.Sin(Time.time * 4f);
        visual.color = color;
    }

    void OnTriggerEnter2D(Collider2D other) => CheckEnter(other);
    void OnTriggerStay2D(Collider2D other) => CheckEnter(other);

    void CheckEnter(Collider2D other) {
        if (IsOpen && other.GetComponentInParent<PlayerController>() is PlayerController player && !player.IsDead)
            Entered?.Invoke();
    }
}
