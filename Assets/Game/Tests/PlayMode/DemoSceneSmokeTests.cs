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
        Assert.That(Object.FindObjectOfType<RackHUD>(), Is.Not.Null);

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

    [UnityTest]
    public IEnumerator ThePlayerModelPosesForDashingAndPlaying() {
        if (!System.IO.File.Exists(ScenePath))
            Assert.Ignore("Build the scene first: SynthGame > Build ADSR Demo Scene");
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        PlayerController player = PlayerController.Instance;
        var rig = player.GetComponent<PlayerRig>();
        Assert.That(rig, Is.Not.Null, "the player has no model: rebuild the scene");
        Assert.That(rig.PartCount, Is.GreaterThan(5));
        Assert.That(rig.ModelRoot.GetComponentsInChildren<MeshRenderer>().Length, Is.GreaterThan(5));
        Assert.That(rig.mode, Is.EqualTo(PlayerRig.Mode.Idle));

        // Dash (once the frame rate has settled after the load): the pose changes at once,
        // faces the dash and leaves afterimages
        yield return new WaitForSeconds(0.3f);
        Assert.That(player.TryDash(Vector2.right), Is.True);
        yield return null;
        Assert.That(rig.mode, Is.EqualTo(PlayerRig.Mode.Dash));
        Assert.That(Vector2.Angle(rig.Facing, Vector2.right), Is.LessThan(1f));
        Assert.That(Object.FindObjectOfType<ActorGhost>(), Is.Not.Null);
        yield return new WaitForSeconds(player.DashDuration + 0.4f);
        Assert.That(rig.mode, Is.EqualTo(PlayerRig.Mode.Idle));
        Assert.That(Object.FindObjectOfType<ActorGhost>(), Is.Null, "afterimages fade out");

        // Playing a note turns it to the aim and raises the keyboard
        var weapon = player.GetComponent<EnvelopeWeapon>();
        weapon.GetComponent<SynthPlayerInput>().enabled = false;
        weapon.AimDirection = Vector2.down;
        weapon.Gate = true;
        yield return null;
        yield return null;
        Assert.That(rig.playing, Is.True);
        Assert.That(Vector2.Angle(rig.Facing, Vector2.down), Is.LessThan(1f));
        weapon.Gate = false;
        yield return new WaitForSeconds(0.6f);
        Assert.That(rig.playing, Is.False);

        // Death: it falls and stays down; a restart stands it up again
        player.Damageable.TakeHit(new DamageInfo { amount = 1000f, point = player.transform.position });
        yield return null;
        yield return null;
        Assert.That(player.IsDead, Is.True);
        Assert.That(rig.mode, Is.EqualTo(PlayerRig.Mode.Down));
        player.Revive();
        yield return null;
        yield return null;
        Assert.That(rig.mode, Is.EqualTo(PlayerRig.Mode.Idle));
    }

    [UnityTest]
    public IEnumerator RackEffectsLandOnTheWwiseSlotBussesInOrder() {
        if (!System.IO.File.Exists(ScenePath))
            Assert.Ignore("Build the scene first: SynthGame > Build ADSR Demo Scene");
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        if (!SynthAudio.Ready)
            Assert.Ignore("Wwise isn't running in this environment");

        var weapon = Object.FindObjectOfType<EnvelopeWeapon>();
        var audio = weapon.GetComponent<RackAudio>();
        Assert.That(audio, Is.Not.Null);

        Rack rack = weapon.Patch.rack;
        rack.Insert(ModuleInstance.Create(weapon.Tuning.GetModule(ModuleKind.Filter)), rack.DeviceCount);
        rack.Insert(ModuleInstance.Create(weapon.Tuning.GetModule(ModuleKind.Delay)), rack.DeviceCount);
        weapon.RackChanged();
        yield return null;
        yield return null;

        Assert.That(audio.LastApplyFailed, Is.False, "SetBusEffect failed: are the rack busses/ShareSets in the banks?");
        Assert.That(audio.AppliedShareSet(0), Is.EqualTo("FX_Filter_S1"));
        Assert.That(audio.AppliedShareSet(1), Is.EqualTo("FX_DelayMid_S2"));
        Assert.That(audio.AppliedShareSet(2), Is.Null);

        // Reorder: the delay moves to slot 1
        rack.Move(2, 1);
        weapon.RackChanged();
        yield return null;
        yield return null;
        Assert.That(audio.LastApplyFailed, Is.False);
        Assert.That(audio.AppliedShareSet(0), Is.EqualTo("FX_DelayMid_S1"));
        Assert.That(audio.AppliedShareSet(1), Is.EqualTo("FX_Filter_S2"));
    }
}
#endif
