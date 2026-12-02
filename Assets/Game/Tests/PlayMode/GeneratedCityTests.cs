#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// The generated city run in the city demo scene: a stretch builds, the player stands on its first
// floor, walking into a room raises its veils and starts its waves, clearing it lowers them, the
// floor height follows the climb, and clearing the finale completes the run
public class GeneratedCityTests
{
    const string ScenePath = "Assets/Scenes/City_Demo.unity";

    RunManager run;
    PlayerController player;

    IEnumerator Load(int seed, string area = "low", string flow = "breathing") {
        if (!System.IO.File.Exists(ScenePath))
            Assert.Ignore("Build the scene first: SynthGame > City > Build City Demo Scene");
        SynthAudio.Muted = true;
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        run = RunManager.Instance;
        player = PlayerController.Instance;
        Assert.That(run, Is.Not.Null);
        Assert.That(player, Is.Not.Null);
        player.GetComponent<SynthPlayerInput>().enabled = false;
        run.StartGenerated(new StretchSettings { seed = seed, area = area, flow = flow, rooms = 5, indoor = .3f });
        yield return null;
        yield return null;
    }

    // Leave an empty scene behind: tests that run later build their own actors at the origin
    [UnityTearDown]
    public IEnumerator TearDown() {
        Time.timeScale = 1f;
        SynthAudio.Muted = false;
        Scene empty = SceneManager.CreateScene("Empty after GeneratedCityTests " + Time.frameCount);
        SceneManager.SetActiveScene(empty);
        for (int i = SceneManager.sceneCount - 1; i >= 0; i--) {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene != empty && scene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(scene);
        }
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
    public IEnumerator StretchBuildsAndThePlayerStandsOnItsFirstFloor() {
        yield return Load(7);
        StretchWorld world = run.Generated;
        Assert.That(world, Is.Not.Null);
        Assert.That(StretchWorld.Active, Is.EqualTo(world));
        Assert.That(world.Rooms.Count, Is.GreaterThan(2), "fights in the stretch");
        Assert.That(run.CombatRoomCount, Is.EqualTo(world.Rooms.Count));
        Vector2 at = player.transform.position;
        Assert.That(Vector2.Distance(at, world.StartPosition), Is.LessThan(0.5f));
        Assert.That(Ground.HeightAt(at), Is.EqualTo(world.Stretch.rooms[0].z).Within(0.3f));
        Assert.That(world.Stretch.walk.OwnerAt(at - (Vector2)world.transform.position), Is.EqualTo(world.Stretch.arrival.index), "the run starts on the arrival landing, outside the first fight");
        Assert.That(world.GetComponentsInChildren<MeshRenderer>().Length, Is.GreaterThan(50), "geometry and props were built");
        Assert.That(world.GetComponentsInChildren<BoxCollider2D>().Length, Is.GreaterThan(20), "walls, ledges and drops have colliders");
    }

    [UnityTest]
    public IEnumerator FloorHeightFollowsTheClimb() {
        yield return Load(5, "terraces");
        StretchWorld world = run.Generated;
        StretchRoom high = null;
        foreach (StretchRoom R in world.Stretch.rooms) {
            if (high == null || R.z > high.z) high = R;
        }
        Assert.That(high.z, Is.GreaterThan(1f), "the stretch climbs");
        Vector2 at = world.FloorPointIn(high);
        player.Teleport(at);
        yield return null;
        yield return new WaitForSeconds(0.3f);
        Assert.That(Ground.HeightAt(at), Is.EqualTo(WalkMap.WalkZ(high, GenSpace.FromGround(at - (Vector2)world.transform.position).x, GenSpace.FromGround(at - (Vector2)world.transform.position).y) ?? high.z).Within(0.4f));
        Assert.That(StandOnGround.HeightOf(player.transform), Is.EqualTo(Ground.HeightAt(at)).Within(0.3f), "the player is drawn on that floor");
    }

    [UnityTest]
    public IEnumerator WalkingInRaisesVeilsAndClearingTheFinaleCompletesTheRun() {
        yield return Load(3);
        player.GodMode = true;
        Time.timeScale = 3f;
        StretchWorld world = run.Generated;
        foreach (Room room in world.Rooms) {
            StretchRoom R = world.StretchRoomOf(room);
            Assert.That(room.State, Is.EqualTo(Room.Phase.Idle), room.name + " waits until you walk in");
            player.Teleport(world.FloorPointIn(R));
            yield return WaitUntil(() => room.State != Room.Phase.Idle, 5f, room.name + " to engage");
            Assert.That(run.CurrentRoom, Is.EqualTo(room), "the HUD follows the room you are in");
            if (world.VeilCount(room) > 0)
                Assert.That(world.VeilsUp(room), Is.True, room.name + " seals its openings");
            yield return WaitUntil(() => {
                if (room.State == Room.Phase.Fighting && room.AliveCount > 0)
                    room.KillAll();
                return room.State == Room.Phase.Cleared;
            }, 60f, room.name + " to clear");
            Assert.That(world.VeilsUp(room), Is.False, room.name + " lets you go once cleared");
        }
        yield return WaitUntil(() => run.State == RunManager.Phase.Complete, 5f, "the run to complete");
    }

    [UnityTest]
    public IEnumerator ARaisedVeilBlocksItsOpening() {
        yield return Load(11);
        StretchWorld world = run.Generated;
        Room room = null;
        foreach (Room r in world.Rooms) {
            if (world.VeilCount(r) > 0) { room = r; break; }
        }
        Assert.That(room, Is.Not.Null);
        StretchRoom R = world.StretchRoomOf(room);
        Opening o = R.open[0];
        Vector2 mid = o.edge == Edge.X0 ? new Vector2(R.x0 + .15f, (o.a0 + o.a1) / 2f) : o.edge == Edge.X1 ? new Vector2(R.x1 - .15f, (o.a0 + o.a1) / 2f)
            : o.edge == Edge.Y0 ? new Vector2((o.a0 + o.a1) / 2f, R.y0 + .15f) : new Vector2((o.a0 + o.a1) / 2f, R.y1 - .15f);
        Vector2 gate = world.ToGround(mid.x, mid.y);
        Assert.That(Obstacles.OverlapCircle(gate, 0.1f), Is.False, "the opening is open before the fight");
        player.Teleport(world.FloorPointIn(R));
        yield return WaitUntil(() => world.VeilsUp(room), 5f, "the veils to rise");
        yield return new WaitForFixedUpdate();
        Assert.That(Obstacles.OverlapCircle(gate, 0.1f), Is.True, "a raised veil is a wall");
        Assert.That(Obstacles.Clear(gate + Vector2.one, gate - Vector2.one, 0.1f, shots: true), Is.False, "and it stops shots");
    }
}
#endif
