#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Loads the generated city run (rooms built at load time from their layouts) and checks the
// rooms are playable: geometry and colliders exist, spawns are valid, water stops feet but
// not shots, and a god-mode playthrough clears every room
public class CityRunTests
{
    const string ScenePath = "Assets/Scenes/City_Demo.unity";

    RunManager run;
    PlayerController player;

    IEnumerator LoadRun() {
        if (!System.IO.File.Exists(ScenePath))
            Assert.Ignore("Build the scene first: SynthGame > City > Build City Demo Scene");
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

    [UnityTest]
    public IEnumerator RoomsAreBuiltFromTheirLayoutsWithValidSpawns() {
        yield return LoadRun();
        Assert.That(run.Rooms.Count, Is.GreaterThanOrEqualTo(8));
        Assert.That(run.CombatRoomCount, Is.EqualTo(run.Rooms.Count - 1), "every room but Stilt Row has waves");
        Assert.That(VoxelRoom.Active, Is.EqualTo(run.Rooms[0].GetComponent<VoxelRoom>()), "the room you are in is the one that is lit");

        foreach (Room room in run.Rooms) {
            var voxels = room.GetComponent<VoxelRoom>();
            Assert.That(voxels, Is.Not.Null);
            Assert.That(room.GetComponentsInChildren<MeshFilter>().Length, Is.GreaterThan(3), room.name + ": meshes");
            Assert.That(room.GetComponentsInChildren<BoxCollider2D>().Length, Is.GreaterThan(4), room.name + ": colliders");
            Assert.That(room.DisplayName, Is.EqualTo(voxels.Layout.displayName));
            Assert.That(room.ExitDoor, Is.Not.Null, room.name);
            Assert.That(Obstacles.OverlapCircle(room.EntryPosition, 0.45f), Is.False, room.name + ": entry is clear");

            room.BuildNav();
            room.Nav.SetTarget(room.EntryPosition, force: true);
            Vector2 door = room.ExitDoor.transform.position;
            bool doorReachable = false;
            foreach (Vector2 offset in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
                doorReachable |= room.Nav.IsReachable(door + offset * 1.5f);
            Assert.That(doorReachable, Is.True, room.name + ": the exit can be walked to");

            foreach (var wave in room.Waves) {
                Assert.That(wave.spawns.Count, Is.GreaterThan(0), room.name);
                foreach (var spawn in wave.spawns) {
                    Vector2 position = (Vector2)room.transform.position + spawn.position;
                    Assert.That(spawn.prefab, Is.Not.Null, room.name);
                    Assert.That(room.Bounds.Contains(position), Is.True, room.name + ": spawn outside the room at " + spawn.position);
                    Assert.That(Obstacles.OverlapCircle(position, 0.45f), Is.False, room.name + ": spawn inside scenery at " + spawn.position);
                    Assert.That(room.Nav.IsReachable(position), Is.True, room.name + ": spawn cut off at " + spawn.position);
                }
            }
        }
    }

    [UnityTest]
    public IEnumerator WaterBlocksWalkingButNotShots() {
        yield return LoadRun();
        // The Drowned Bandstand: a channel runs between the west and east islands
        Room plaza = run.Rooms[1];
        Vector2 origin = plaza.transform.position;
        Vector2 west = origin + new Vector2(12f, -3f), east = origin + new Vector2(20f, -3f);
        Assert.That(Obstacles.OverlapCircle(west, 0.3f), Is.False);
        Assert.That(Obstacles.OverlapCircle(east, 0.3f), Is.False);
        Assert.That(Obstacles.OverlapCircle(origin + new Vector2(16.25f, -3f), 0.2f), Is.True, "the channel is an obstacle for feet");
        Assert.That(Obstacles.Clear(west, east, 0.3f), Is.False, "can't walk straight across");
        Assert.That(Obstacles.Clear(west, east, 0.15f, shots: true), Is.True, "but a shot crosses the water");

        // A body pushed at the channel stops at its edge
        var walker = new GameObject("Walker");
        walker.transform.position = west;
        var body = walker.AddComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        walker.AddComponent<CircleCollider2D>().radius = 0.3f;
        for (int i = 0; i < 60; i++) {
            body.velocity = Vector2.right * 6f;
            yield return new WaitForFixedUpdate();
        }
        Assert.That(body.position.x - origin.x, Is.LessThan(15.1f), "stopped by the water's edge");
        UnityEngine.Object.Destroy(walker);
    }

    [UnityTest]
    public IEnumerator ClearingEveryRoomCompletesTheRun() {
        yield return LoadRun();
        player.GodMode = true;
        Time.timeScale = 3f;

        for (int index = 0; index < run.Rooms.Count; index++) {
            Room room = run.CurrentRoom;
            Assert.That(run.RoomIndex, Is.EqualTo(index));
            Assert.That(VoxelRoom.Active, Is.EqualTo(room.GetComponent<VoxelRoom>()), room.name + " should be the lit room");
            if (room.WaveCount > 0)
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

            int from = run.RoomIndex;
            player.Teleport(room.ExitDoor.transform.position);
            yield return WaitUntil(() => run.RoomIndex == from + 1 && run.State == RunManager.Phase.Playing
                                         || run.State == RunManager.Phase.Complete, 10f, "leaving " + room.name);
        }
        Assert.That(run.State, Is.EqualTo(RunManager.Phase.Complete));
    }
}
#endif
