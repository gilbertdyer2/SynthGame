using UnityEngine;

public struct DamageInfo
{
    public float amount;
    // The part of `amount` a Distortion added: shown as a separate light red number
    public float bonus;
    public bool isCrit;
    public bool isEcho;
    public Vector2 point;
    public Vector2 direction;
    public GameObject source;
}
