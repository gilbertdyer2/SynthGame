using UnityEngine;

// Maps mouse input onto the weapon: hold the attack button to play the note, hold
// Special for the mod slot, aim with the cursor.
[RequireComponent(typeof(EnvelopeWeapon))]
public class SynthPlayerInput : MonoBehaviour
{
    [SerializeField] KeyCode attackKey = KeyCode.Mouse0;
    [SerializeField] KeyCode specialKey = KeyCode.Mouse1;
    [SerializeField] Camera aimCamera;

    EnvelopeWeapon weapon;

    // e.g. while a patch bay is open
    public bool InputBlocked { get; set; }

    void Awake() {
        weapon = GetComponent<EnvelopeWeapon>();
    }

    void Update() {
        weapon.Gate = !InputBlocked && Input.GetKey(attackKey);
        weapon.SpecialHeld = !InputBlocked && Input.GetKey(specialKey);

        Camera cam = aimCamera != null ? aimCamera : Camera.main;
        if (cam != null) {
            Vector3 cursor = cam.ScreenToWorldPoint(Input.mousePosition);
            weapon.AimDirection = (Vector2)(cursor - transform.position);
        }
    }

    void OnDisable() {
        if (weapon != null) {
            weapon.Gate = false;
            weapon.SpecialHeld = false;
        }
    }
}
