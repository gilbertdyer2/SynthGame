using NUnit.Framework;
using UnityEngine;

// The depth lean (DepthLean, drawn by CityLean.hlsl): tall things lean outward from the view's
// centre, drops pull inward, the reference floor and gameplay positions never move
public class DepthLeanTests
{
    const float Eps = 1e-4f;

    static DepthLean.State Lean(float strength = 0.004f, float referenceHeight = 2f) => new DepthLean.State {
        centre = new Vector3(100f, -40f, -referenceHeight),
        right = View.CameraRotation * Vector3.right,
        referenceHeight = referenceHeight,
        strength = strength,
    };

    static float Along(Vector3 p, DepthLean.State s) => Vector3.Dot(p - s.centre, s.right);

    static Vector3 Point(DepthLean.State s, float metresRight, float metresDeep, float height) {
        Vector3 deep = Vector3.Cross(s.right, Vector3.forward).normalized;
        Vector3 p = s.centre + s.right * metresRight + deep * metresDeep;
        p.z = -height;
        return p;
    }

    [Test]
    public void OffDrawsEverythingWhereItIs() {
        DepthLean.State s = Lean(strength: 0f);
        var p = new Vector3(12f, 3f, -15f);
        Assert.That(DepthLean.Apply(p, s), Is.EqualTo(p));
        Assert.That(DepthLean.Remove(p, s), Is.EqualTo(p));
    }

    [Test]
    public void TheReferenceFloorAndTheCentreStayPut() {
        DepthLean.State s = Lean();
        Vector3 floor = Point(s, 9f, 4f, s.referenceHeight);
        Assert.That(Vector3.Distance(DepthLean.Apply(floor, s), floor), Is.LessThan(Eps), "the floor you stand on");
        Vector3 middle = Point(s, 0f, -6f, 30f);
        Assert.That(Vector3.Distance(DepthLean.Apply(middle, s), middle), Is.LessThan(Eps), "straight up the middle of the view");
    }

    [Test]
    public void TallThingsLeanOutwardAndDropsPullInward() {
        DepthLean.State s = Lean();
        foreach (float side in new[] { -1f, 1f }) {
            Vector3 roof = Point(s, 8f * side, 2f, s.referenceHeight + 15f);
            float pushed = Along(DepthLean.Apply(roof, s), s) - Along(roof, s);
            Assert.That(pushed * side, Is.GreaterThan(0f), "a roof leans away from the centre");
            Assert.That(Mathf.Abs(pushed), Is.EqualTo(s.strength * 15f * 8f).Within(Eps), "by strength x height x distance");

            Vector3 below = Point(s, 8f * side, 2f, s.referenceHeight - 20f);
            float pulled = Along(DepthLean.Apply(below, s), s) - Along(below, s);
            Assert.That(pulled * side, Is.LessThan(0f), "the city below pulls towards the centre");
        }
    }

    [Test]
    public void LeanIsSidewaysOnScreenOnly() {
        DepthLean.State s = Lean();
        Quaternion camera = View.CameraRotation;
        Vector3 up = camera * Vector3.up, forward = camera * Vector3.forward;
        Vector3 p = Point(s, -7f, 5f, 18f);
        Vector3 moved = DepthLean.Apply(p, s) - p;
        Assert.That(Vector3.Dot(moved, up), Is.EqualTo(0f).Within(Eps), "screen height is untouched");
        Assert.That(Vector3.Dot(moved, forward), Is.EqualTo(0f).Within(Eps), "depth is untouched");
        Assert.That(moved.z, Is.EqualTo(0f).Within(Eps), "world height is untouched");
    }

    [Test]
    public void RemoveFindsTheWorldPointUnderTheCursorAtAnyHeight() {
        DepthLean.State s = Lean(strength: 0.0042f);
        foreach (float height in new[] { -25f, 0f, 2f, 3.5f, 40f }) {
            foreach (float right in new[] { -11f, -0.5f, 6f }) {
                Vector3 p = Point(s, right, 3f, height);
                Vector3 back = DepthLean.Remove(DepthLean.Apply(p, s), s);
                Assert.That(Vector3.Distance(back, p), Is.LessThan(1e-3f), "height " + height + ", " + right + " m right");
            }
        }
    }
}
