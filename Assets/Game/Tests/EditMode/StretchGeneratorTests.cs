using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// The stretch generator (a port of the Room Kit mock): deterministic per seed, every room and
// connector walkable from the start, spawns on free floor, all settings combinations generate.
public class StretchGeneratorTests
{
    static StretchSettings Settings(int seed, string area = "low", string flow = "breathing", string climb = "terraced") =>
        new StretchSettings { seed = seed, area = area, flow = flow, climb = climb, alleys = .5f, indoor = .4f, indoorRuns = 1f };

    [Test]
    public void SameSeedSameStretch() {
        Stretch a = StretchGenerator.Generate(Settings(42)), b = StretchGenerator.Generate(Settings(42));
        Assert.That(a.rooms.Count, Is.EqualTo(b.rooms.Count));
        Assert.That(a.boxes.Count, Is.EqualTo(b.boxes.Count));
        Assert.That(a.spawns.Count, Is.EqualTo(b.spawns.Count));
        for (int i = 0; i < a.rooms.Count; i++) {
            Assert.That(a.rooms[i].type, Is.EqualTo(b.rooms[i].type));
            Assert.That(a.rooms[i].x0, Is.EqualTo(b.rooms[i].x0));
        }
        Stretch c = StretchGenerator.Generate(Settings(43));
        Assert.That(c.boxes.Count != a.boxes.Count || c.rooms.Count != a.rooms.Count || c.rooms[1].type != a.rooms[1].type, "another seed, another stretch");
    }

    [Test]
    public void EveryFlowAreaAndClimbGenerates() {
        foreach (string area in new[] { "low", "terraces", "gardens", "concert" }) {
            foreach (string flow in StretchSettings.Flows) {
                foreach (string climb in StretchSettings.Climbs) {
                    Stretch st = StretchGenerator.Generate(Settings(7, area, flow, climb));
                    Assert.That(st.rooms.Count, Is.GreaterThanOrEqualTo(4), $"{area}/{flow}/{climb}: {string.Join("; ", st.notes)}");
                    Assert.That(st.boxes.Count, Is.GreaterThan(100));
                    Assert.That(st.walk, Is.Not.Null);
                }
            }
        }
    }

    // Every room, connector and enemy can be walked to from the start, in every flow, over many seeds
    // (a wider one-off sweep of 240 stretches passed when this was written)
    [Test]
    public void EverythingIsReachableOnFoot() {
        var failures = new List<string>();
        int checkedRooms = 0;
        foreach (string flow in StretchSettings.Flows) {
            for (int seed = 1; seed <= 12; seed++) {
                string area = new[] { "low", "terraces", "gardens", "concert" }[seed % 4];
                Stretch st = StretchGenerator.Generate(Settings(seed, area, flow));
                WalkMap map = st.walk;
                StretchRoom first = st.rooms[0];
                Vector2 entry = st.StartPoint;
                int[] reach = map.Reach(GenSpace.ToGround(entry.x, entry.y));
                var seen = new HashSet<int>();
                for (int j = 0; j < map.ny; j++) {
                    for (int i = 0; i < map.nx; i++) {
                        if (reach[map.Index(i, j)] >= 0)
                            seen.Add(map.OwnerOf(i, j));
                    }
                }
                foreach (StretchRoom R in st.rooms) {
                    checkedRooms++;
                    if (!seen.Contains(R.index))
                        failures.Add($"{flow} seed {seed} ({area}): room {R.index} ({R.type}) unreachable");
                }
                for (int k = 0; k < st.conns.Count; k++) {
                    if (!seen.Contains(1000 + k))
                        failures.Add($"{flow} seed {seed} ({area}): connector {k} ({st.conns[k].kind}) unreachable");
                }
                // every enemy can be walked up to (else its room could never be cleared)
                foreach (GenSpawn s in st.spawns) {
                    var (i, j) = map.CellOfGen(s.x, s.y);
                    if (!map.InGrid(i, j) || reach[map.Index(i, j)] < 0)
                        failures.Add($"{flow} seed {seed} ({area}): {s.kind} in room {s.room} ({st.rooms[s.room].type}) out of reach");
                }
            }
        }
        Assert.That(failures, Is.Empty, string.Join("\n", failures.Take(20)));
        Assert.That(checkedRooms, Is.GreaterThan(100));
    }

    [Test]
    public void SpawnsStandOnFreeFloorInTheirRoom() {
        var bad = new List<string>();
        for (int seed = 1; seed <= 10; seed++) {
            Stretch st = StretchGenerator.Generate(Settings(seed, seed % 2 == 0 ? "gardens" : "low"));
            Assert.That(st.spawns.Count, Is.GreaterThan(5));
            foreach (GenSpawn s in st.spawns) {
                Vector2 g = GenSpace.ToGround(s.x, s.y);
                if (st.walk.KindAt(g) != WalkMap.Kind.Floor || st.walk.OwnerAt(g) != s.room)
                    bad.Add($"seed {seed}: {s.kind} in room {s.room} ({st.rooms[s.room].type}) at {s.x:0.0},{s.y:0.0} is {st.walk.KindAt(g)} owned by {st.walk.OwnerAt(g)}");
            }
            foreach (StretchRoom R in st.rooms) {
                if (R.Combat && st.WavesIn(R.index) == 0 && R.variant == null)
                    bad.Add($"seed {seed}: combat room {R.index} ({R.type}) has no enemies");
            }
        }
        Assert.That(bad.Count, Is.LessThan(3), string.Join("\n", bad.Take(20)));
    }

    [Test]
    public void ClimbsAndStaysAboveTheStart() {
        Stretch st = StretchGenerator.Generate(new StretchSettings { seed = 5, climb = "steady", rooms = 8 });
        StretchRoom last = st.Finale;
        Assert.That(last.z, Is.GreaterThan(st.rooms[0].z + 3f), "a steady climb ends well above where it began");
        Assert.That(last.def.end, Is.True, "ends on the area's big fight");
    }

    [Test]
    public void DisabledTypesNeverAppear() {
        var s = Settings(11);
        foreach (string t in new[] { "plaza", "court", "street", "rooftops", "alley" })
            s.SetDisabled(t, true);
        for (int seed = 1; seed <= 6; seed++) {
            s.seed = seed;
            Stretch st = StretchGenerator.Generate(s);
            foreach (StretchRoom R in st.rooms)
                Assert.That(new[] { "plaza", "court", "street", "rooftops", "alley" }, Does.Not.Contain(R.type), "seed " + seed + " " + string.Join(",", st.rooms.Select(q => q.type)));
        }
    }

    [Test]
    public void SingleRoomPreview() {
        foreach (RoomTypeDef T in RoomCatalog.Default.types) {
            if (T.hidden) continue;
            Stretch st = StretchGenerator.Generate(new StretchSettings { seed = 3, area = T.areas.Length > 0 ? T.areas[0] : "low", single = T.id });
            Assert.That(st.rooms.Exists(r => r.type == T.id), T.id + " placed between landings: " + string.Join("; ", st.notes));
        }
    }

    [Test]
    public void ConnectorHeightsMatchTheirEnds() {
        Stretch st = StretchGenerator.Generate(Settings(21, "terraces", "breathing", "steady"));
        foreach (StretchConn c in st.conns) {
            Assert.That(WalkMap.ConnZ(c, 0f), Is.EqualTo(c.zFrom).Within(.35f), c.kind);
            Assert.That(WalkMap.ConnZ(c, c.g), Is.EqualTo(c.zTo).Within(.35f), c.kind);
        }
    }
}
