using NUnit.Framework;
using UnityEngine;

// The 2.5D view convention: ground on XY, height on -Z, a fixed three-quarter camera (yaw + pitch)
public class ViewTests
{
    const float Eps = 1e-4f;

    [Test]
    public void CameraLooksDownTheGroundDiagonalAtTheFixedPitch() {
        Quaternion rotation = View.CameraRotation;
        Vector3 forward = rotation * Vector3.forward;
        Assert.That(forward.z, Is.GreaterThan(0f), "looks down at the ground (+Z is below)");
        // Yawed 45 degrees: walls along the world axes run along the screen diagonals
        Assert.That(forward.x, Is.LessThan(0f));
        Assert.That(forward.y, Is.GreaterThan(0f));
        Assert.That(Mathf.Abs(forward.x), Is.EqualTo(Mathf.Abs(forward.y)).Within(Eps));
        Vector3 right = rotation * Vector3.right;
        Assert.That(right.z, Is.EqualTo(0f).Within(Eps), "the horizon stays level");
        Assert.That(Vector2.Distance(right, View.ScreenRight2D), Is.LessThan(Eps));
        Assert.That(Vector3.Angle(forward, new Vector3(forward.x, forward.y, 0f)), Is.EqualTo(View.Pitch).Within(0.01f));
    }

    [Test]
    public void ScreenRelativeInputMovesAlongTheScreenAxes() {
        var go = new GameObject("View test camera");
        try {
            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 8f;
            go.transform.rotation = View.CameraRotation;
            go.transform.position = -View.CameraForward * 30f;
            Vector3 origin = camera.WorldToScreenPoint(Vector3.zero);
            Vector3 up = camera.WorldToScreenPoint(View.InputToGround(Vector2.up)) - origin;
            Vector3 right = camera.WorldToScreenPoint(View.InputToGround(Vector2.right)) - origin;
            Assert.That(up.x, Is.EqualTo(0f).Within(1e-2f), "W goes straight up the screen");
            Assert.That(up.y, Is.GreaterThan(0f));
            Assert.That(right.y, Is.EqualTo(0f).Within(1e-2f), "D goes straight right");
            Assert.That(right.x, Is.GreaterThan(0f));
            Assert.That(View.InputToGround(new Vector2(0.6f, 0.8f)).magnitude, Is.EqualTo(1f).Within(Eps), "speed is the same in every direction");
            Assert.That(Vector2.Distance(View.GroundToScreen(View.InputToGround(new Vector2(0.3f, -0.7f))), new Vector2(0.3f, -0.7f)), Is.LessThan(Eps));
        } finally {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void GroundPointLandsOnThePlaneAlongTheRay() {
        var origin = new Vector3(3f, -10f, -20f);
        Ray ray = new Ray(origin, View.CameraForward);
        Vector2 ground = View.GroundPoint(ray);
        Vector3 onRay = origin + View.CameraForward * (20f / View.CameraForward.z);
        Assert.That(Vector2.Distance(ground, onRay), Is.LessThan(Eps));
    }

    [Test]
    public void CursorAimMatchesTheGroundDirectionUnderATiltedCamera() {
        var go = new GameObject("View test camera");
        try {
            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 8f;
            go.transform.rotation = View.CameraRotation;
            Vector2 player = new Vector2(2f, 1f);
            go.transform.position = (Vector3)player - View.CameraForward * 30f;

            // A ground target projected to the screen must come back to the same ground point
            Vector2 target = player + new Vector2(-3f, 4f);
            Vector3 screen = camera.WorldToScreenPoint(target);
            Vector2 back = View.GroundPoint(camera, screen);
            Assert.That(Vector2.Distance(back, target), Is.LessThan(1e-3f));
        } finally {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void UprightFrameLooksLikeAFlatSpriteOnScreen() {
        // A unit of local height inside an upright frame projects to one unit of screen height
        Vector3 top = View.UprightRotation * Vector3.Scale(View.UprightScale, Vector3.up);
        Assert.That(Vector3.Dot(top, View.CameraUp), Is.EqualTo(1f).Within(Eps));
        Assert.That(top.x, Is.EqualTo(0f).Within(Eps));
        Assert.That(top.y, Is.EqualTo(0f).Within(Eps), "stands vertically, never leaning into walls");
        Vector3 side = View.UprightRotation * Vector3.right;
        Assert.That(Vector3.Distance(side, View.CameraRotation * Vector3.right), Is.LessThan(Eps), "faces the camera squarely");
        Assert.That(Vector3.Distance(View.ScreenUp(1f), top), Is.LessThan(Eps));
    }
}
