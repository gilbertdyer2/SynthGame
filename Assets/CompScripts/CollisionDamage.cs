using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CollisionDamage : MonoBehaviour
{   
    public float dmgAmount;
    
    private void OnCollisionEnter(Collision collision) {
        GameObject hitObject = collision.gameObject;
        TryDamageObject(hitObject);
    }

    void TryDamageObject(GameObject objectToDamage) {
        if (objectToDamage.TryGetComponent(out Damageable damageableObject)) {
            damageableObject.DealDamage(-dmgAmount);
        }
        else {
            Debug.Log($"ERR: Tried to damage '{objectToDamage.name}' but failed");
        }
    }
}
