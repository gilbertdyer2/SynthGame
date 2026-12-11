using UnityEngine;

// Smoothly follows the player from the fixed 2.5D angle (View), with screen shake for hits and
// stomps. With a PixelView on the same camera, the position computed here is the smooth one and
// PixelView snaps the actual render to the pixel grid.
public class FollowCamera : MonoBehaviour
{
    [SerializeField] Transform target;
    [SerializeField] float smoothTime = 0.08f;
    [SerializeField] float distance = 60f;
    [Tooltip("Where the target sits on screen, as a fraction of the view from the centre (x right, y up)")]
    [SerializeField] Vector2 framing = Vector2.zero;

    static FollowCamera instance;

    Vector3 velocity;
    Vector3 smooth;
    float focusVelocity;
    bool hasSmooth;
    float shakeAmount;
    float shakeLeft;
    float shakeDuration;

    public Transform Target {
        get => target;
        set => target = value;
    }

    // The camera position before pixel snapping (follow + shake)
    public Vector3 Position { get; private set; }

    // Height of the floor the camera follows (the target's, eased like the position): the floor
    // the depth lean leaves in place
    public float FocusHeight { get; private set; }

    void OnEnable() {
        instance = this;
        Position = transform.position;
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
        focusVelocity = 0f;
        smooth = Goal();
        FocusHeight = StandOnGround.HeightOf(target);
        hasSmooth = true;
        Apply(smooth);
    }

    void LateUpdate() {
        if (target == null)
            return;
        if (!hasSmooth) {
            smooth = Goal();
            FocusHeight = StandOnGround.HeightOf(target);
            hasSmooth = true;
        }
        // Smooth the un-shaken position so shake never feeds back into the follow
        smooth = Vector3.SmoothDamp(smooth, Goal(), ref velocity, smoothTime);
        FocusHeight = Mathf.SmoothDamp(FocusHeight, StandOnGround.HeightOf(target), ref focusVelocity, smoothTime);
        shakeLeft = Mathf.Max(0f, shakeLeft - Time.deltaTime);
        Apply(smooth + NextShake());
    }

    void Apply(Vector3 position) {
        Position = position;
        transform.rotation = View.CameraRotation;
        transform.position = position;
    }

    Vector3 NextShake() {
        if (shakeLeft <= 0f)
            return Vector3.zero;
        float strength = shakeAmount * (shakeLeft / shakeDuration);
        Vector2 offset = Random.insideUnitCircle * strength;
        // Shake in screen space so it reads the same at any camera angle
        return View.CameraRotation * new Vector3(offset.x, offset.y, 0f);
    }

    // Camera position that frames the target's ground point
    Vector3 Goal() {
        // The floor the target stands on (raised floors: its own height)
        Vector3 ground = new Vector3(target.position.x, target.position.y, -StandOnGround.HeightOf(target));
        Quaternion rotation = View.CameraRotation;
        Vector3 offset = Vector3.zero;
        if (framing != Vector2.zero && TryGetComponent(out Camera camera) && camera.orthographic) {
            float halfHeight = camera.orthographicSize, halfWidth = halfHeight * camera.aspect;
            offset = rotation * new Vector3(-framing.x * halfWidth, -framing.y * halfHeight, 0f);
        }
        return ground + offset - rotation * Vector3.forward * distance;
    }
}
