using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class Health : MonoBehaviour
{
    float hp = 100;
    public UnityEvent onHealthZero;


    public void ChangeHealth(float amt) {
        hp += amt;

        if (hp <= 0) {
            onHealthZero.Invoke();
        }
    }
}
