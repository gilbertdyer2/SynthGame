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
        BalanceTuning.UseSaved = false;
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

    // Noclip (dev panel): through walls, no fights, drawn on the surface below, back on the floor after
    [UnityTest]
    public IEnumerator NoclipPassesThroughWallsAndSettlesOnSurfaces() {
        yield return Load(4);
        StretchWorld world = run.Generated;
        WalkMap walk = world.Stretch.walk;
        Vector2 origin = world.transform.position;
        player.Noclip = true;
        Assert.That(player.IsInvulnerable, Is.True, "no damage in noclip");

        // inside a thick wall: a solid body would be pushed out, a noclipping one stays
        Vector2 wall = Vector2.zero;
        bool found = false;
        for (int j = 2; j < walk.ny - 2 && !found; j++) {
            for (int i = 2; i < walk.nx - 2 && !found; i++) {
                bool thick = true;
                for (int d = -1; d <= 1 && thick; d++)
                    for (int e = -1; e <= 1 && thick; e++)
                        thick = walk.KindOf(i + d, j + e) == WalkMap.Kind.Tall;
                if (thick) {
                    Vector2 c = walk.CenterGen(i, j);
                    wall = GenSpace.ToGround(c.x, c.y) + origin;
                    found = true;
                }
            }
        }
        Assert.That(found, "a wall to stand in");
        {
            player.Teleport(wall);
            for (int k = 0; k < 10; k++) yield return new WaitForFixedUpdate();
            Assert.That(Vector2.Distance(player.transform.position, wall), Is.LessThan(0.05f), "nothing pushes a noclipping player out of a wall");
        }

        // a fight room you walk into in noclip doesn't start
        Room room = world.Rooms[0];
        player.Teleport(world.FloorPointIn(world.StretchRoomOf(room)));
        for (int k = 0; k < 10; k++) yield return null;
        Assert.That(room.State, Is.EqualTo(Room.Phase.Idle), "no fights in noclip");

        // over the drop beside a room: drawn on a surface below, never above where it was
        StretchRoom R = null;
        Vector2 off = Vector2.zero;
        foreach (Room candidate in world.Rooms) {
            StretchRoom q = world.StretchRoomOf(candidate);
            foreach (Vector2 p in new[] { new Vector2(q.x1 + 2.5f, q.Rect.Cy), new Vector2(q.Rect.Cx, q.y1 + 2.5f), new Vector2(q.x1 + 2.5f, q.y0 + 1f), new Vector2(q.x0 + 1f, q.y1 + 2.5f) }) {
                Vector2 g = world.ToGround(p.x, p.y);
                if (walk.KindAt(g - origin) == WalkMap.Kind.None && walk.KindAt(g - origin + Vector2.one) == WalkMap.Kind.None) {
                    R = q;
                    off = g;
                    break;
                }
            }
            if (R != null) break;
        }
        Assert.That(R, Is.Not.Null, "somewhere off the walkable floor");
        {
            player.Teleport(world.FloorPointIn(R));
            yield return null;
            float before = StandOnGround.HeightOf(player.transform);
            player.Teleport(off);
            for (int k = 0; k < 30; k++) yield return null;
            float h = StandOnGround.HeightOf(player.transform);
            Assert.That(float.IsNaN(h) || float.IsInfinity(h), Is.False);
            Assert.That(h, Is.LessThanOrEqualTo(before + 0.8f), "settles like gravity: not up onto something tall");
        }

        // off again: back on walkable floor
        player.Teleport(off);
        player.Noclip = false;
        yield return new WaitForFixedUpdate();
        Assert.That(walk.KindAt((Vector2)player.transform.position - origin), Is.EqualTo(WalkMap.Kind.Floor), "noclip off puts you back on the floor");
        Assert.That(player.Hitbox.isTrigger, Is.False);
    }

    [UnityTest]
    public IEnumerator HideHudHidesNumbersAndTheRangeRing() {
        yield return Load(4);
        try {
            HudVisibility.Set(true);
            yield return null;
            int before = DamageNumbers.Instance.transform.childCount;
            DamageNumbers.Show(new DamageInfo { amount = 12f, point = player.transform.position }, player.transform);
            Assert.That(DamageNumbers.Instance.transform.childCount, Is.EqualTo(before), "no damage numbers while the HUD is hidden");
            RangeIndicator ring = player.GetComponentInChildren<RangeIndicator>();
            if (ring != null)
                Assert.That(ring.GetComponent<LineRenderer>().enabled, Is.False, "the range ring is part of the HUD");
        } finally {
            HudVisibility.Set(false);
        }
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
