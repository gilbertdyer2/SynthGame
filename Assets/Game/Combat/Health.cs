using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class Health : MonoBehaviour
{
    [SerializeField] float maxHp = 100;
    float hp;
    public UnityEvent onHealthZero = new UnityEvent();

    public float Current => hp;
    public float Max => maxHp;
    public bool IsDead => hp <= 0;

    void Awake() {
        hp = maxHp;
    }

    public void ChangeHealth(float amt) {
        hp += amt;

        if (hp <= 0) {
            onHealthZero.Invoke();
        }
    }

    public void Heal(float amt) {
        if (!IsDead)
            hp = Mathf.Min(hp + amt, maxHp);
    }

    // Changes the maximum and keeps the fraction that is left (balance tuning)
    public void SetMax(float max) {
        max = Mathf.Max(1f, max);
        float fraction = maxHp > 0f ? hp / maxHp : 1f;
        maxHp = max;
        hp = max * fraction;
    }

    public void ResetHealth() {
        hp = maxHp;
    }
}
