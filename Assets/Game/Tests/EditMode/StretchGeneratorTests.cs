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

    // Overlapping tops closer than StretchMesher.TieGap z-fight on the GPU (flickering floors):
    // the generator leaves some (trim corners, mats), the mesher must move them apart, a little
    [Test]
    public void NoOverlappingTopsZFight() {
        int moved = 0, level = 0;
        foreach (string area in new[] { "low", "terraces", "gardens", "concert" }) {
            foreach (int seed in new[] { 1, 7, 12 }) {
                Stretch st = StretchGenerator.Generate(new StretchSettings { seed = seed, area = area, flow = "spine", indoor = .4f, alleys = .5f });
                Dictionary<GenBox, float> lifts = StretchMesher.TopLifts(st);
                moved += lifts.Count;
                level += st.conns.Count(c => c.kind == "level");
                var tops = st.boxes.Where(b => !string.IsNullOrEmpty(b.top) && !b.shadowOnly && b.x1 - b.x0 >= .001f && b.y1 - b.y0 >= .001f && b.z1 - b.z0 >= .001f)
                    .OrderBy(b => b.x0).ToList();
                float H(GenBox b) => b.z1 + (lifts.TryGetValue(b, out float l) ? l : 0f);
                foreach (float l in lifts.Values)
                    Assert.That(Mathf.Abs(l), Is.LessThanOrEqualTo(.02f), "tops move only millimetres");
                for (int i = 0; i < tops.Count; i++) {
                    GenBox a = tops[i];
                    for (int j = i + 1; j < tops.Count && tops[j].x0 < a.x1 - .02f; j++) {
                        GenBox b = tops[j];
                        if (a.vis >= 0 && a.vis == b.vis && a.visOpen != b.visOpen) continue;
                        if (Mathf.Min(a.x1, b.x1) - Mathf.Max(a.x0, b.x0) <= .02f || Mathf.Min(a.y1, b.y1) - Mathf.Max(a.y0, b.y0) <= .02f) continue;
                        if (Mathf.Abs(a.z1 - b.z1) > 1e-5f)
                            Assert.That(H(a) > H(b), Is.EqualTo(a.z1 > b.z1), $"{area} seed {seed}: {a.top} and {b.top} keep their order");
                        Assert.That(Mathf.Abs(H(a) - H(b)), Is.GreaterThanOrEqualTo(StretchMesher.TieGap - 1e-4f),
                            $"{area} seed {seed}: {a.top} and {b.top} overlap at ({Mathf.Max(a.x0, b.x0):F1}, {Mathf.Max(a.y0, b.y0):F1}) {H(a) * 1000f:F1} / {H(b) * 1000f:F1} mm");
                    }
                }
            }
        }
        Assert.That(moved, Is.GreaterThan(0), "the generator does leave near-equal tops for the mesher to part");
        Assert.That(level, Is.GreaterThan(0), "level walks were covered");
    }

    // The same for the side faces the camera sees (+x, +y): two boxes built flush, like a facade in
    // line with the wall beside it, put faces in one plane; the mesher moves the later one in
    [Test]
    public void NoCoplanarSideFacesZFight() {
        int moved = 0;
        foreach (string area in new[] { "low", "terraces", "gardens", "concert" }) {
            foreach (int seed in new[] { 1, 7, 12 }) {
                Stretch st = StretchGenerator.Generate(new StretchSettings { seed = seed, area = area, flow = "spine", indoor = .4f, alleys = .5f });
                Dictionary<GenBox, Vector2> insets = StretchMesher.SideInsets(st);
                moved += insets.Count;
                foreach (Vector2 v in insets.Values)
                    Assert.That(Mathf.Max(v.x, v.y), Is.LessThanOrEqualTo(.03f), "faces move only millimetres");
                for (int axis = 0; axis < 2; axis++) {
                    bool x = axis == 0;
                    float P(GenBox b) => (x ? b.x1 : b.y1) - (insets.TryGetValue(b, out Vector2 v) ? (x ? v.x : v.y) : 0f);
                    var faces = st.boxes.Where(b => !b.shadowOnly && !string.IsNullOrEmpty(x ? b.sx : b.sy) && b.x1 - b.x0 >= .001f && b.y1 - b.y0 >= .001f && b.z1 - b.z0 >= .001f)
                        .OrderBy(P).ToList();
                    for (int i = 0; i < faces.Count; i++) {
                        GenBox a = faces[i];
                        for (int j = i + 1; j < faces.Count && P(faces[j]) - P(a) < StretchMesher.TieGap - 1e-4f; j++) {
                            GenBox b = faces[j];
                            if (a.vis >= 0 && a.vis == b.vis && a.visOpen != b.visOpen) continue;
                            float along = x ? Mathf.Min(a.y1, b.y1) - Mathf.Max(a.y0, b.y0) : Mathf.Min(a.x1, b.x1) - Mathf.Max(a.x0, b.x0);
                            if (along <= .02f || Mathf.Min(a.z1, b.z1) - Mathf.Max(a.z0, b.z0) <= .02f) continue;
                            // a face can only be this close to another one if it is too thin to move further in
                            if (Mathf.Min(x ? a.x1 - a.x0 : a.y1 - a.y0, x ? b.x1 - b.x0 : b.y1 - b.y0) < .02f) continue;
                            Assert.Fail($"{area} seed {seed}: {(x ? a.sx : a.sy)} and {(x ? b.sx : b.sy)} faces in one plane at {(x ? "x" : "y")} = {P(a):F3}");
                        }
                    }
                }
            }
        }
        Assert.That(moved, Is.GreaterThan(0), "the generator does build flush boxes for the mesher to part");
    }

    [Test]
    public void LevelWalkBoardsSitAboveTheirForecourt() {
        foreach (int seed in new[] { 1, 7, 12, 21 }) {
            Stretch st = StretchGenerator.Generate(Settings(seed, "terraces", "spine", "steady"));
            foreach (StretchConn c in st.conns.Where(c => c.kind == "level")) {
                float court = Mathf.Min(c.zFrom, c.zTo);
                Assert.That(st.boxes.Any(b => b.top == "boards" && Mathf.Abs(b.z1 - Mathf.Max(c.zTo, court + StretchGenerator.WalkLift)) < 1e-4f),
                    "the walk's boards top");
                Assert.That(Mathf.Max(c.zTo, court + StretchGenerator.WalkLift) - court, Is.GreaterThanOrEqualTo(.009f), "clear of the forecourt's top and lit edge");
            }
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
