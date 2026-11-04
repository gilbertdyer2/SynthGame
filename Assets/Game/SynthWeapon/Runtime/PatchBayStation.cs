using UnityEngine;

// The only place gameplay patch settings can be changed. Tracks which weapon is
// standing in it; the UI decides how editing is presented.
[RequireComponent(typeof(Collider2D))]
public class PatchBayStation : MonoBehaviour
{
    public EnvelopeWeapon Visitor { get; private set; }

    void Reset() {
        GetComponent<Collider2D>().isTrigger = true;
    }

    void OnTriggerEnter2D(Collider2D other) {
        var weapon = other.GetComponentInParent<EnvelopeWeapon>();
        if (weapon != null)
            Visitor = weapon;
    }

    void OnTriggerExit2D(Collider2D other) {
        var weapon = other.GetComponentInParent<EnvelopeWeapon>();
        if (weapon != null && weapon == Visitor)
            Visitor = null;
    }
}
