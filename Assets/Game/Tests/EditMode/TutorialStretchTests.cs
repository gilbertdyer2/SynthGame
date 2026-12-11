using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// The tutorial's fixed stretch and its pieces that need no scene: the nine rooms in order and
// walkable end to end, the trios (bookcases, bells, targets) evenly spaced a Chorus fan apart,
// the lessons' enemies, the open sky past the cliffs, the music box's model, and what the order
// of Chorus and Distortion does to the bonus that is shown as its own damage number.
public class TutorialStretchTests
{
    static readonly string[] Chain = { "meadow", "arcade", "bridge", "court", "workshop", "market", "rehearsal", "plaza", "camp" };

    Stretch st;

    [OneTimeSetUp]
    public void Generate() => st = TutorialStretch.Generate();

    StretchRoom Room(string type) => st.rooms[st.chain.First(i => st.rooms[i].type == type)];
    List<GenProp> Props(string kind, string tag = null) => st.props.Where(p => p.kind == kind && (tag == null || p.tag == tag)).OrderBy(p => p.n).ToList();

    [Test]
    public void TheNineRoomsComeInOrder() {
        Assert.That(st.notes.Where(n => n.Contains("tutorial")), Is.Empty, "every step found space");
        Assert.That(st.chain.Select(i => st.rooms[i].type).Where(t => Chain.Contains(t)), Is.EqualTo(Chain));
        // between the lessons: rooms that are only a walk
        Assert.That(st.chain.Count, Is.EqualTo(Chain.Length + 5));
        foreach (string between in new[] { "landing", "street", "alley", "terrace", "overlook" }) {
            StretchRoom R = Room(between);
            Assert.That(st.spawns.Any(s => s.room == R.index), Is.False, "nothing fights in the " + between);
            Assert.That(st.props.Any(p => p.room == R.index), Is.False, "nothing to do in the " + between);
        }
        Assert.That(Props("sign").Single().tag, Is.EqualTo("OUTER CITY LIMITS"));
        Assert.That(Props("sign").Single().room, Is.EqualTo(Room("meadow").index));
        Assert.That(Props("cityDoor").Single().room, Is.EqualTo(Room("camp").index));
        Assert.That(Props("danger").Single().room, Is.EqualTo(Room("bridge").index), "a danger sign before the sentry pipes' deck");
        Assert.That(st.doors.Count, Is.EqualTo(6), "stone doors out of the meadow, bridge, court, workshop, rehearsal and plaza");
        foreach (string type in new[] { "meadow", "bridge", "court", "workshop", "rehearsal", "plaza" })
            Assert.That(st.doors.Any(d => d.room == Room(type).index), Is.True, "a stone door closes the way out of the " + type);
    }

    [Test]
    public void EveryRoomIsWalkableFromTheStart() {
        WalkMap walk = st.walk;
        Vector2 start = st.StartPoint;
        int[] reach = walk.Reach(GenSpace.ToGround(start.x, start.y), 1);
        var reached = new HashSet<int>();
        for (int j = 0; j < walk.ny; j++) {
            for (int i = 0; i < walk.nx; i++) {
                if (reach[walk.Index(i, j)] >= 0) reached.Add(walk.OwnerOf(i, j));
            }
        }
        foreach (int index in st.chain)
            Assert.That(reached.Contains(index), Is.True, "the " + st.rooms[index].type + " can be walked to");
        // and the named points the director steers by stand on floor that can be reached
        foreach (GenProp mark in Props("mark")) {
            var (i, j) = walk.CellOf(GenSpace.ToGround(mark.x, mark.y));
            bool near = false;
            for (int di = -3; di <= 3 && !near; di++) {
                for (int dj = -3; dj <= 3 && !near; dj++) near = walk.InGrid(i + di, j + dj) && reach[walk.Index(i + di, j + dj)] >= 0;
            }
            Assert.That(near, Is.True, "mark " + st.rooms[mark.room].type + "/" + mark.tag + " is on reachable floor");
        }
    }

    static void AssertEvenRow(List<GenProp> row, string what) {
        Assert.That(row.Count, Is.EqualTo(3), "three " + what);
        Vector2 a = new Vector2(row[0].x, row[0].y), b = new Vector2(row[1].x, row[1].y), c = new Vector2(row[2].x, row[2].y);
        Assert.That(Vector2.Distance(a, b), Is.EqualTo(StretchGenerator.TrioSpacing).Within(0.001f), what + " are a fan apart");
        Assert.That(Vector2.Distance(b, c), Is.EqualTo(StretchGenerator.TrioSpacing).Within(0.001f), what + " are equally spaced");
        Assert.That(Vector2.Distance(a, c), Is.EqualTo(StretchGenerator.TrioSpacing * 2f).Within(0.001f), what + " stand in a line");
    }

    [Test]
    public void TheTriosAreEquallySpaced() {
        AssertEvenRow(Props("bookcase"), "bookcases");
        AssertEvenRow(Props("bell", "triad"), "workshop bells");
        AssertEvenRow(Props("target"), "practice targets");
        Assert.That(Props("bookcase").All(p => p.room == Room("workshop").index));
        Assert.That(Props("target").All(p => p.room == Room("rehearsal").index));
        // a three-voice fan from the mark in front of the row covers it: the outer voices land on the outer two
        GenProp mark = Props("mark").First(p => p.tag == "trio" && p.room == Room("workshop").index);
        List<GenProp> row = Props("bookcase");
        float distance = Vector2.Distance(new Vector2(mark.x, mark.y), new Vector2(row[1].x, row[1].y));
        float reach = Mathf.Tan(TutorialStretch.ChorusSpread * Mathf.Deg2Rad) * distance;
        Assert.That(Mathf.Abs(reach - StretchGenerator.TrioSpacing), Is.LessThan(0.6f), "the fan's outer notes strike the outer bookcases");
    }

    [Test]
    public void TheLessonsHaveTheirPieces() {
        Assert.That(Props("pickup", "chorus").Single().room, Is.EqualTo(Room("workshop").index));
        Assert.That(Props("pickup", "distortion").Single().room, Is.EqualTo(Room("rehearsal").index));
        Assert.That(Props("bell", "arcade").Count, Is.GreaterThanOrEqualTo(2), "bells to play at in the arcade");
        Assert.That(Props("pipe").Count, Is.EqualTo(5), "the checkpoint's pipes");
        Assert.That(Props("lane").Count, Is.EqualTo(1));
        // their shots leave no gap a player (0.42 m) fits through between two shots (0.36 m)
        List<GenProp> pipes = Props("pipe");
        for (int i = 1; i < pipes.Count; i++)
            Assert.That(Vector2.Distance(new Vector2(pipes[i].x, pipes[i].y), new Vector2(pipes[i - 1].x, pipes[i - 1].y)), Is.LessThan(2f * (0.42f + 0.36f)));
        foreach (string tag in new[] { "start", "box", "door" })
            Assert.That(Props("mark").Any(p => p.tag == tag && p.room == Room("meadow").index), Is.True, "meadow mark " + tag);
        foreach (string tag in new[] { "fire", "lookout" })
            Assert.That(Props("mark").Any(p => p.tag == tag && p.room == Room("camp").index), Is.True, "camp mark " + tag);
        foreach (string type in new[] { "court", "market", "plaza" })
            Assert.That(Room(type).hide.HasValue, Is.True, "somewhere for the box to hide in the " + type);
    }

    [Test]
    public void TheEnemiesAreTheLessons() {
        List<GenSpawn> In(string type) => st.spawns.Where(s => s.room == Room(type).index).ToList();
        Assert.That(In("court").Select(s => s.kind), Is.EqualTo(new[] { EnemyKind.Shooter }), "first, one bassoon");
        Assert.That(In("market").Count, Is.EqualTo(6));
        Assert.That(In("market").All(s => s.kind == EnemyKind.Grunt), Is.True, "then cornet packs");
        Assert.That(In("market").Count(s => s.wave == 1), Is.EqualTo(3), "the second pack is a second wave (it walks in)");
        Assert.That(In("plaza").Select(s => s.kind), Is.EqualTo(new[] { EnemyKind.Stomper }), "last, the sousaphone");
        Assert.That(st.spawns.Count, Is.EqualTo(8), "nothing else fights");
    }

    [Test]
    public void TheSkyIsOpenPastTheCliffs() {
        StretchRoom camp = Room("camp"), meadow = Room("meadow");
        Assert.That(camp.wild && meadow.wild, Is.True);
        foreach (GenBox b in st.boxes) {
            if (b.shadowOnly || b.x1 - b.x0 < 1f) continue;
            // nothing stands past the camp's two cliffs, corner included: it would wall off the view
            Assert.That(b.x1 <= camp.x0 + 0.01f && b.y1 <= camp.y0 + 0.01f && b.x1 > camp.x0 - 30f && b.y1 > camp.y0 - 30f, Is.False,
                $"a box [{b.x0:0.0},{b.y0:0.0}..{b.x1:0.0},{b.y1:0.0}] stands past the camp's cliff corner");
            Assert.That(b.y1 <= meadow.y0 + 0.01f && b.x0 > meadow.x0 && b.x1 < meadow.x1 && b.y1 > meadow.y0 - 20f, Is.False,
                $"a box [{b.x0:0.0},{b.y0:0.0}..{b.x1:0.0},{b.y1:0.0}] stands past the meadow's cliff");
        }
    }

    [Test]
    public void TheFarCityIsDarkButForOneWindowAtTheTop() {
        var go = new GameObject("Far City (test)");
        try {
            FarCity far = FarCity.Create(go.transform, CityKit.Default);
            var glow = new Color32(255, 204, 117, 255);
            foreach (string time in new[] { "morning", "overcast", "dusk", "night" }) {
                far.Paint(time);
                Color32[] px = far.Texture.GetPixels32();
                int lit = 0;
                foreach (Color32 c in px) {
                    if (c.r == glow.r && c.g == glow.g && c.b == glow.b) lit++;
                }
                Assert.That(lit, Is.EqualTo(1), "one lit window, whatever the hour (" + time + ")");
                Vector2Int at = far.KeeperWindowPixel;
                Color32 window = px[at.y * FarCity.Width + at.x];
                Assert.That(window.r == glow.r && window.g == glow.g && window.b == glow.b, Is.True, "it is the keeper's window");
                Assert.That(at.y, Is.GreaterThan(FarCity.Height / 2 + 20), "near the top of the mound");
                Assert.That(px[(FarCity.Height - 2) * FarCity.Width + FarCity.Width / 2].a, Is.EqualTo(0), "open sky above the horizon");
                Assert.That(px[20 * FarCity.Width + 20].a, Is.EqualTo(255), "the valley floor fills everything below it");
            }
        } finally {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void TheMusicBoxIsLowAndAlwaysDeclaresTheSameParts() {
        var build = new ActorDraw(true);
        build.Begin();
        MusicBoxRig.Draw(build, new MusicBoxRig.Pose { awake = true, squash = 1f });
        int parts = build.Parts.Count;
        Assert.That(parts, Is.EqualTo(8), "frame, drum, face, two eyes (awake and off) each side, crank");
        float top = 0f, length = 0f;
        foreach (ActorDraw.PartMesh part in build.Parts) {
            foreach (Vector3 v in part.vertices) {
                Vector3 p = part.position + part.rotation * Vector3.Scale(part.scale, v);
                // models are y-up once built
                top = Mathf.Max(top, p.y);
                length = Mathf.Max(length, Mathf.Abs(p.z));
            }
        }
        Assert.That(top, Is.LessThan(View.ShotHeight), "shots pass over it");
        Assert.That(top, Is.GreaterThan(0.3f));
        var poses = new[] {
            new MusicBoxRig.Pose { awake = false, squash = 1f, pitch = 0.1f, crank = 2f },
            new MusicBoxRig.Pose { awake = true, squash = 0.5f, shake = 0.02f, eye = 0.8f },
            new MusicBoxRig.Pose { awake = true, squash = 1.1f, hop = 0.13f, roll = 3f, crank = 9f },
        };
        foreach (MusicBoxRig.Pose pose in poses) {
            var d = new ActorDraw(false);
            d.Begin();
            MusicBoxRig.Draw(d, pose);
            Assert.That(d.Count, Is.EqualTo(parts), "every pose declares every part");
            // the eyes: lit ones awake, slotted ones off, never both
            Assert.That(d.Shown(3) != d.Shown(4), Is.True);
            Assert.That(d.Shown(3), Is.EqualTo(pose.awake));
        }
    }

    [Test]
    public void TheOrderOfChorusAndDistortionDecidesTheBonus() {
        var tuning = ScriptableObject.CreateInstance<SynthTuning>();
        try {
            ModuleInstance Module(ModuleKind kind, int notch) {
                ModuleDef def = tuning.GetModule(kind);
                var module = ModuleInstance.Create(def, Rarity.Common, tuning);
                module.knobs[0] = Knob.Centered(def.knobs[0].id, notch, module.knobs[0].width, def.knobs[0].NotchCount(tuning.knobNotches));
                return module;
            }
            List<HitSpec> Play(params ModuleInstance[] modules) {
                var patch = new SynthPatch();
                patch.WithModules(modules);
                RackLayout layout = RackLayout.Build(patch, tuning);
                var hits = new List<HitSpec> { new HitSpec { damageAtFullLevel = 10f, level = 1f } };
                SignalChain.Process(hits, layout, tuning);
                return hits;
            }
            ModuleInstance Chorus() => Module(ModuleKind.Chorus, TutorialStretch.ChorusNotch);
            ModuleInstance Distortion() => Module(ModuleKind.Distortion, TutorialStretch.DistortionNotch);

            // the Chorus notch gives the fan the layout was built for
            List<HitSpec> fan = Play(Chorus());
            Assert.That(fan.Count, Is.EqualTo(TutorialStretch.ChorusVoices));
            List<float> angles = fan.Select(h => h.angle).OrderBy(a => a).ToList();
            Assert.That(angles[1] - angles[0], Is.EqualTo(TutorialStretch.ChorusSpread).Within(0.01f));

            List<HitSpec> weak = Play(Distortion(), Chorus()), strong = Play(Chorus(), Distortion());
            Assert.That(weak.Count, Is.EqualTo(3));
            Assert.That(strong.Count, Is.EqualTo(3));
            Assert.That(strong.Sum(h => h.Damage), Is.GreaterThan(weak.Sum(h => h.Damage) * 1.4f), "Distortion lifts each quieter voice");
            foreach (HitSpec h in strong)
                Assert.That(h.liftShare, Is.GreaterThan(0.3f), "after the split, every voice shows a big Distortion number");
            foreach (HitSpec h in weak)
                Assert.That(h.liftShare, Is.LessThan(0.05f), "a full-level hit has almost nothing to lift");
            Assert.That(fan[0].liftShare, Is.EqualTo(0f), "no Distortion, no bonus number");
        } finally {
            Object.DestroyImmediate(tuning);
        }
    }
}
