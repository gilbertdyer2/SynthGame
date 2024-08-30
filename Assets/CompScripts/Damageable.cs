using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Health))]
public class Damageable : MonoBehaviour
{
    Health health;

    private void Awake() {
        health = GetComponent<Health>();
    }

    public void DealDamage(float amt) {
        health.ChangeHealth(amt);
    }
}
