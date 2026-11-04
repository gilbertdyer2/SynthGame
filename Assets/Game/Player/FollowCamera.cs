using UnityEngine;

// Smoothly follows the player, with screen shake for hits and stomps
public class FollowCamera : MonoBehaviour
{
    [SerializeField] Transform target;
    [SerializeField] float smoothTime = 0.08f;
    [SerializeField] float zOffset = -10f;

    static FollowCamera instance;

    Vector3 velocity;
    Vector3 lastShake;
    float shakeAmount;
    float shakeLeft;
    float shakeDuration;

    public Transform Target {
        get => target;
        set => target = value;
    }

    void OnEnable() {
        instance = this;
    }

    void OnDisable() {
        if (instance == this)
            instance = null;
    }

    public static void Shake(float amount, float duration) {
        if (instance == null)
            return;
        if (amount >= instance.shakeAmount * (instance.shakeLeft / Mathf.Max(0.01f, instance.shakeDuration))) {
            instance.shakeAmount = amount;
            instance.shakeDuration = duration;
            instance.shakeLeft = duration;
        }
    }

    // Jump straight to the target (room transitions)
    public void SnapToTarget() {
        if (target == null)
            return;
        velocity = Vector3.zero;
        transform.position = new Vector3(target.position.x, target.position.y, zOffset);
    }

    void LateUpdate() {
        if (target == null)
            return;
        Vector3 goal = new Vector3(target.position.x, target.position.y, zOffset);
        // Smooth the un-shaken position so shake never feeds back into the follow
        Vector3 position = Vector3.SmoothDamp(transform.position - lastShake, goal, ref velocity, smoothTime);

        shakeLeft = Mathf.Max(0f, shakeLeft - Time.deltaTime);
        transform.position = position + NextShake();
    }

    Vector3 NextShake() {
        if (shakeLeft <= 0f) {
            lastShake = Vector3.zero;
            return lastShake;
        }
        float strength = shakeAmount * (shakeLeft / shakeDuration);
        lastShake = (Vector3)(Random.insideUnitCircle * strength);
        return lastShake;
    }
}
