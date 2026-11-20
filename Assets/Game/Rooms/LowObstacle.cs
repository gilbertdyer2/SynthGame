using UnityEngine;

// Marks this object's colliders as low obstacles (water, drops): they stop anything that
// walks but shots pass over them. See Obstacles.
public class LowObstacle : MonoBehaviour
{
    Collider2D[] colliders;

    void OnEnable() {
        colliders = GetComponents<Collider2D>();
        foreach (var c in colliders)
            Obstacles.RegisterLow(c);
    }

    void OnDisable() {
        if (colliders == null)
            return;
        foreach (var c in colliders)
            Obstacles.UnregisterLow(c);
    }
}
