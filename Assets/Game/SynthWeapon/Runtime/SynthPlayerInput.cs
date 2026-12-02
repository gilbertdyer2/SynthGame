using System.Collections.Generic;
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
    readonly HashSet<object> blockers = new HashSet<object>();

    // True while any UI (rack strip, HUD toggle…) has claimed the mouse
    public bool InputBlocked => blockers.Count > 0;

    public void SetBlocked(object source, bool blocked) {
        if (blocked)
            blockers.Add(source);
        else
            blockers.Remove(source);
    }

    void Awake() {
        weapon = GetComponent<EnvelopeWeapon>();
    }

    void Update() {
        weapon.Gate = !InputBlocked && Input.GetKey(attackKey);
        weapon.SpecialHeld = !InputBlocked && Input.GetKey(specialKey);

        Camera cam = aimCamera != null ? aimCamera : Camera.main;
        if (cam != null) {
            // The camera is tilted: aim at where the cursor's ray meets the plane the player stands on
            Vector2 cursor = View.GroundPoint(cam, Input.mousePosition, StandOnGround.HeightOf(transform));
            weapon.AimDirection = cursor - (Vector2)transform.position;
        }
    }

    void OnDisable() {
        if (weapon != null) {
            weapon.Gate = false;
            weapon.SpecialHeld = false;
        }
    }
}
