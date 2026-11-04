using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Health))]
public class Damageable : MonoBehaviour
{
    Health health;

    // Raised for every hit that lands, e.g. for damage numbers / hit flashes
    public event Action<DamageInfo> Hit;

    // While set, hits are ignored entirely (e.g. the player's dash i-frames)
    public bool Invulnerable { get; set; }

    private void Awake() {
        health = GetComponent<Health>();
    }

    // Legacy entry point: amt is a health delta, so damage is negative
    public void DealDamage(float amt) {
        if (amt < 0 && Invulnerable)
            return;
        health.ChangeHealth(amt);

        if (amt < 0) {
            Hit?.Invoke(new DamageInfo { amount = -amt, point = transform.position });
        }
    }

    // Returns false if the hit was ignored, so e.g. bullets can fly on through a dash
    public bool TakeHit(DamageInfo info) {
        if (Invulnerable)
            return false;
        health.ChangeHealth(-info.amount);
        Hit?.Invoke(info);
        return true;
    }
}
