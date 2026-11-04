#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Loads the generated practice scene (with Wwise running) and plays a few notes
public class DemoSceneSmokeTests
{
    const string ScenePath = "Assets/Scenes/ADSR_Demo.unity";

    [UnityTest]
    public IEnumerator DemoSceneLoadsAndTheWeaponHitsTheNearDummy() {
        if (!System.IO.File.Exists(ScenePath))
            Assert.Ignore("Build the scene first: SynthGame > Build ADSR Demo Scene");

        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        var weapon = Object.FindObjectOfType<EnvelopeWeapon>();
        Assert.That(weapon, Is.Not.Null);
        Assert.That(Object.FindObjectOfType<DemoHUD>(), Is.Not.Null);
        Assert.That(Object.FindObjectOfType<PatchBayStation>(), Is.Not.Null);

        // Drive the weapon directly instead of reading the mouse
        weapon.GetComponent<SynthPlayerInput>().enabled = false;
        var near = GameObject.Find("Dummy (4 m)").GetComponent<TrainingDummy>();
        weapon.AimDirection = near.transform.position - weapon.transform.position;

        weapon.Gate = true;
        yield return new WaitForSeconds(1f);
        weapon.Gate = false;
        yield return new WaitForSeconds(0.5f);

        Assert.That(near.ComboHits, Is.GreaterThanOrEqualTo(3));
    }
}
#endif
