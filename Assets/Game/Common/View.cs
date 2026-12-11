using UnityEngine;
using UnityEngine.Rendering;

// The 2.5D view convention. Gameplay (2D physics, nav, aim) lives on the XY plane at z = 0;
// height is -Z. The camera is a Hades-style three-quarter view: yawed 45 degrees so axis-aligned
// walls run along the screen diagonals, at a fixed pitch. It never turns, so "stand up" is a
// fixed rotation instead of a per-frame billboard.
public static class View
{
    // Camera elevation above the ground plane in degrees (90 = straight top-down).
    // 36.87 = asin(0.6): ground depth is drawn at 0.6 and height at 0.8 of its width, which
    // matches the lookbook's wall-to-floor proportions and gives regular 5:3 pixel stairs.
    public const float Pitch = 36.87f;

    // Rotation of the camera about the height axis (0 = looking north, +Y)
    public const float Yaw = 45f;

    // World "up" (height above the ground)
    public static readonly Vector3 Up = new Vector3(0f, 0f, -1f);

    static float Rad => Pitch * Mathf.Deg2Rad;
    static float YawRad => Yaw * Mathf.Deg2Rad;

    // Ground directions that read as "right" and "up" on screen
    public static Vector2 ScreenRight2D => new Vector2(Mathf.Cos(YawRad), Mathf.Sin(YawRad));
    public static Vector2 ScreenUp2D => new Vector2(-Mathf.Sin(YawRad), Mathf.Cos(YawRad));

    public static Vector3 CameraForward => (Vector3)ScreenUp2D * Mathf.Cos(Rad) + new Vector3(0f, 0f, Mathf.Sin(Rad));
    public static Vector3 CameraUp => (Vector3)ScreenUp2D * Mathf.Sin(Rad) - new Vector3(0f, 0f, Mathf.Cos(Rad));
    public static Quaternion CameraRotation => Quaternion.LookRotation(CameraForward, CameraUp);

    // Vertical plane facing the camera: local X = screen right on the ground, local Y = height (-Z)
    public static Quaternion UprightRotation => Quaternion.LookRotation(ScreenUp2D, Up);

    // Flat on the ground, turned so local X runs along screen right (floor text, decals)
    public static Quaternion GroundRotation => Quaternion.Euler(0f, 0f, Yaw);

    // Screen-relative input (x = right, y = up) as a ground direction; lengths are preserved
    public static Vector2 InputToGround(Vector2 input) => ScreenRight2D * input.x + ScreenUp2D * input.y;

    // How far right on screen a ground direction points (sprite facing)
    public static float ScreenX(Vector2 ground) => Vector2.Dot(ground, ScreenRight2D);

    // A ground direction as it points on screen (inside an upright frame: local x right, y up)
    public static Vector2 GroundToScreen(Vector2 ground) =>
        new Vector2(Vector2.Dot(ground, ScreenRight2D), Vector2.Dot(ground, ScreenUp2D));

    // A vertical plane is foreshortened by cos(pitch) on screen; stretching it by the inverse
    // makes upright sprites look like flat camera-facing sprites without leaning into walls
    public static float UprightStretch => 1f / Mathf.Max(0.2f, Mathf.Cos(Rad));
    public static Vector3 UprightScale => new Vector3(1f, UprightStretch, 1f);

    // Voxel / 3D models are authored Y-up; parent them with this to stand them on the ground
    public static Quaternion ModelRotation => Quaternion.Euler(-90f, 0f, 0f);

    // Sorting order shared by every standing actor so they sort by depth against each other
    public const int ActorOrder = 10;

    // Height at which projectiles fly (presentation only: hits are swept on the ground plane)
    public const float ShotHeight = 0.6f;

    // A point `height` above the floor under `ground` (the floor is raised where Ground says so)
    public static Vector3 Lift(Vector2 ground, float height) => new Vector3(ground.x, ground.y, -(Ground.HeightAt(ground) + height));

    // World offset that appears `screenHeight` units above a ground point on screen
    // (the same as local y inside an upright frame)
    public static Vector3 ScreenUp(float screenHeight) => Up * (screenHeight * UprightStretch);

    // Where a ray meets the ground plane (z = 0, or the plane `height` metres up); falls back to
    // the ray origin when parallel
    public static Vector2 GroundPoint(Ray ray, float height = 0f) {
        if (Mathf.Abs(ray.direction.z) < 1e-5f)
            return ray.origin;
        float t = (-height - ray.origin.z) / ray.direction.z;
        return ray.origin + ray.direction * t;
    }

    // Screen position (e.g. the mouse) to the ground. Cameras that render the low-resolution
    // pixel view convert through their PixelView, since their own pixels aren't screen pixels,
    // and the point is taken back through the depth lean the pixel view draws with.
    public static Vector2 GroundPoint(Camera camera, Vector2 screenPosition, float height = 0f) {
        PixelView pixels = PixelView.For(camera);
        if (pixels == null)
            return GroundPoint(camera.ScreenPointToRay(screenPosition), height);
        Vector2 drawn = GroundPoint(pixels.ScreenRay(screenPosition), height);
        return DepthLean.Remove(new Vector3(drawn.x, drawn.y, -height));
    }

    // Turns a transform into an upright frame: its local XY becomes a vertical plane facing the
    // camera. Children placed at local y = h stand h above the ground (before the stretch).
    public static void Stand(Transform frame) {
        frame.localRotation = UprightRotation;
        Vector3 scale = frame.localScale;
        frame.localScale = new Vector3(scale.x, scale.y * UprightStretch, scale.z);
    }

    // Creates an upright child frame that sorts as one unit against other actors
    // `lift` is how far (in frame units) the frame's origin sits above the ground, e.g. half
    // the height of a body centred on the origin.
    public static Transform CreateUprightFrame(Transform parent, float lift, string name = "Upright") {
        var frame = new GameObject(name).transform;
        frame.SetParent(parent, false);
        frame.localPosition = ScreenUp(lift);
        Stand(frame);
        var group = frame.gameObject.AddComponent<SortingGroup>();
        group.sortingOrder = ActorOrder;
        return frame;
    }
}
