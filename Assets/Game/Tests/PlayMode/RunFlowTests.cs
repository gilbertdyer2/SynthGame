#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Loads the generated 7-room run and plays through it with the player in god mode
public class RunFlowTests
{
    const string ScenePath = "Assets/Scenes/Run_Demo.unity";

    RunManager run;
    PlayerController player;

    IEnumerator LoadRun() {
        if (!System.IO.File.Exists(ScenePath))
            Assert.Ignore("Build the scene first: SynthGame > Build Run Demo Scene");
        SynthAudio.Muted = true;
        BalanceTuning.UseSaved = false;
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        run = RunManager.Instance;
        player = PlayerController.Instance;
        Assert.That(run, Is.Not.Null);
        Assert.That(player, Is.Not.Null);
        player.GetComponent<SynthPlayerInput>().enabled = false;
    }

    [TearDown]
    public void TearDown() {
        Time.timeScale = 1f;
        SynthAudio.Muted = false;
    }

    static IEnumerator WaitUntil(Func<bool> condition, float timeout, string what) {
        float start = Time.realtimeSinceStartup;
        while (!condition()) {
            if (Time.realtimeSinceStartup - start > timeout)
                Assert.Fail("timed out waiting for " + what);
            yield return null;
        }
    }

    IEnumerator TakeExit() {
        int from = run.RoomIndex;
        player.Teleport(run.CurrentRoom.ExitDoor.transform.position);
        yield return WaitUntil(() => run.RoomIndex == from + 1 && run.State == RunManager.Phase.Playing
                                     || run.State == RunManager.Phase.Complete, 10f, "leaving room " + from);
    }

    [UnityTest]
    public IEnumerator EveryRoomHasValidReachableSpawns() {
        yield return LoadRun();
        Assert.That(run.Rooms.Count, Is.EqualTo(8), "lobby + 7 rooms");
        Assert.That(run.Rooms[0].WaveCount, Is.EqualTo(0));

        for (int i = 1; i < run.Rooms.Count; i++) {
            Room room = run.Rooms[i];
            Assert.That(room.WaveCount, Is.GreaterThanOrEqualTo(2), room.name);
            room.BuildNav();
            Vector2 doorStep = (Vector2)room.ExitDoor.transform.position + Vector2.left * 1.5f;
            room.Nav.SetTarget(doorStep, force: true);
            Assert.That(room.Nav.IsReachable(room.EntryPosition), Is.True, room.name + ": entry can't reach the exit");

            foreach (var wave in room.Waves) {
                foreach (var spawn in wave.spawns) {
                    Vector2 position = (Vector2)room.transform.position + spawn.position;
                    Assert.That(spawn.prefab, Is.Not.Null, room.name);
                    Assert.That(room.Bounds.Contains(position), Is.True, room.name + ": spawn outside the room at " + spawn.position);
                    Assert.That(Obstacles.OverlapCircle(position, 0.6f), Is.False, room.name + ": spawn inside scenery at " + spawn.position);
                    Assert.That(room.Nav.IsReachable(position), Is.True, room.name + ": spawn cut off at " + spawn.position);
                }
            }
        }
    }

    [UnityTest]
    public IEnumerator ClearingEveryRoomCompletesTheRun() {
        yield return LoadRun();
        player.GodMode = true;
        Time.timeScale = 3f;

        Assert.That(run.RoomIndex, Is.EqualTo(0));
        yield return WaitUntil(() => run.CurrentRoom.ExitDoor.IsOpen, 5f, "lobby door");
        yield return TakeExit();

        for (int index = 1; index < run.Rooms.Count; index++) {
            Room room = run.CurrentRoom;
            Assert.That(run.RoomIndex, Is.EqualTo(index));
            Assert.That(room.ExitDoor.IsOpen, Is.False, room.name + " should start locked");

            int wavesSeen = 0;
            yield return WaitUntil(() => {
                if (room.State == Room.Phase.Fighting && room.AliveCount > 0) {
                    wavesSeen = Mathf.Max(wavesSeen, room.WaveIndex + 1);
                    room.KillAll();
                }
                return room.State == Room.Phase.Cleared;
            }, 60f, room.name + " to clear");

            Assert.That(wavesSeen, Is.EqualTo(room.WaveCount), room.name + ": every wave should spawn");
            Assert.That(room.ExitDoor.IsOpen, Is.True);
            yield return TakeExit();
        }

        Assert.That(run.State, Is.EqualTo(RunManager.Phase.Complete));
    }

    [UnityTest]
    public IEnumerator DyingThenRestartingReturnsToTheLobby() {
        yield return LoadRun();
        yield return WaitUntil(() => run.CurrentRoom.ExitDoor.IsOpen, 5f, "lobby door");
        yield return TakeExit();
        Room room = run.CurrentRoom;
        yield return WaitUntil(() => room.AliveCount > 0, 10f, "enemies to spawn");

        player.Health.ChangeHealth(-1000f);
        yield return null;
        Assert.That(run.State, Is.EqualTo(RunManager.Phase.Dead));

        run.Restart();
        yield return WaitUntil(() => run.State == RunManager.Phase.Playing && run.Fade <= 0f, 5f, "restart");
        yield return null;
        Assert.That(run.RoomIndex, Is.EqualTo(0));
        Assert.That(player.IsDead, Is.False);
        Assert.That(player.Health.Current, Is.EqualTo(player.Health.Max));
        Assert.That(room.AliveCount, Is.EqualTo(0));
        Assert.That(room.ExitDoor.IsOpen, Is.False);
        Assert.That(Enemy.Active.Count, Is.EqualTo(0));
    }
}
#endif
