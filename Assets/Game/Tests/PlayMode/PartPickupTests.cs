#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Parts dropped on the ground (PartPickup + DropVisual) in the practice scene: the body hops out,
// then bobs in whole pixels with its ring and beam; the name shows only when the player is near.
public class PartPickupTests
{
    const string ScenePath = "Assets/Scenes/ADSR_Demo.unity";

    [TearDown]
    public void TearDown() {
        PartPickup.ClearAll();
        SynthAudio.Muted = false;
    }

    IEnumerator Load() {
        if (!System.IO.File.Exists(ScenePath))
            Assert.Ignore("Build the scene first: SynthGame > Build ADSR Demo Scene");
        SynthAudio.Muted = true;
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        Object.FindObjectOfType<SynthPlayerInput>().enabled = false;
    }

    [UnityTest]
    public IEnumerator ADroppedModuleBobsWithItsRingAndBeam() {
        yield return Load();
        var player = PlayerController.Instance;
        var weapon = Object.FindObjectOfType<EnvelopeWeapon>();
        Vector2 at = (Vector2)player.transform.position + new Vector2(6f, 0f);
        var module = ModuleInstance.Roll(weapon.Tuning.GetModule(ModuleKind.Delay), Rarity.Epic, new System.Random(3), weapon.Tuning);
        PartPickup pickup = PartPickup.Drop(module, at, weapon.Tuning);
        DropVisual visual = pickup.Visual;
        Assert.That(visual, Is.Not.Null);
        Assert.That(visual.Look.shape, Is.EqualTo(DropShape.Effect));
        Assert.That(pickup.transform.Find("Ring"), Is.Not.Null);
        Assert.That(pickup.transform.Find("Beam"), Is.Not.Null, "epic parts have a beam");
        Assert.That(pickup.transform.Find("Glint"), Is.Not.Null);
        Assert.That(pickup.transform.Find("Motes"), Is.Null, "motes are legendary only");

        // The hop takes it well above its resting bob, then it settles
        float top = 0f;
        float start = Time.time;
        while (Time.time - start < 0.6f) {
            top = Mathf.Max(top, Rise(pickup, visual));
            yield return null;
        }
        Assert.That(top, Is.GreaterThan(6f), "hops out");

        var heights = new HashSet<int>();
        start = Time.time;
        while (Time.time - start < 1.6f) {
            float rise = Rise(pickup, visual);
            Assert.That(rise, Is.EqualTo(Mathf.Round(rise)).Within(0.02f), "poses in whole pixels");
            heights.Add(Mathf.RoundToInt(rise));
            yield return null;
        }
        Assert.That(heights.Count, Is.GreaterThanOrEqualTo(3), "bobs");
        Assert.That(heights, Has.All.InRange(1, 4));
        Assert.That(pickup.LabelShown, Is.False, "far from the player: no name");
    }

    [UnityTest]
    public IEnumerator TheNameShowsOnlyWhenThePlayerIsNear() {
        yield return Load();
        var player = PlayerController.Instance;
        var weapon = Object.FindObjectOfType<EnvelopeWeapon>();
        PartPickup pickup = PartPickup.Drop(SynthUnit.Roll(new System.Random(5), weapon.Tuning, EnvelopeShapeKind.Pluck, 0f),
            (Vector2)player.transform.position + new Vector2(2.5f, 0f), false);
        yield return new WaitForSeconds(0.4f);
        Assert.That(pickup.LabelShown, Is.True, "near");
        Assert.That(pickup.Visual.Look.shape, Is.EqualTo(DropShape.Synth));
        Assert.That(pickup.transform.Find("Beam"), Is.Not.Null, "a synth has a jade beam");

        Vector2 onIt = pickup.transform.position;
        var body = player.GetComponent<Rigidbody2D>();
        if (body != null)
            body.position = onIt;
        player.transform.position = new Vector3(onIt.x, onIt.y, player.transform.position.z);
        yield return new WaitForSeconds(0.4f);
        Assert.That(PartPickup.Nearby, Is.SameAs(pickup));
        Assert.That(pickup.LabelShown, Is.False, "standing on it: the prompt names it instead");
    }

    // The body's height above the drop's resting point, in screen pixels
    static float Rise(PartPickup pickup, DropVisual visual) {
        Vector3 offset = visual.Body.position - pickup.transform.position;
        return Vector3.Dot(offset, View.Up) / View.UprightStretch * PixelView.PixelsPerMetre;
    }
}
#endif
