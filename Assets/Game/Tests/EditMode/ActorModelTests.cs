using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

// The enemy models (docs/enemy-rework): the part meshes ActorDraw builds, the prefabs made
// from them, their agreed sizes, and what the damage stages take off; and the player's model
public class ActorModelTests
{
    const string PrefabFolder = "Assets/Game/Enemies/Prefabs/";
    static readonly string[] Kinds = { "Grunt", "Flyer", "Shooter", "Stomper", "Mech" };

    readonly List<GameObject> spawned = new List<GameObject>();

    [TearDown]
    public void TearDown() {
        foreach (GameObject go in spawned)
            Object.DestroyImmediate(go);
        spawned.Clear();
    }

    ActorRig Spawn(string kind, int stage = 0) {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + kind + ".prefab");
        Assert.That(prefab, Is.Not.Null, "missing prefab " + kind + ": run SynthGame > Build Enemy Prefabs");
        var go = Object.Instantiate(prefab);
        spawned.Add(go);
        var rig = go.GetComponent<ActorRig>();
        Assert.That(rig, Is.Not.Null, kind + " has no rig");
        rig.PoseInEditor(Vector2.up, stage);
        return rig;
    }

    // Size of the visible model in metres: x = across, y = front to back, z = height
    static Vector3 Size(ActorRig rig, out float lowest) {
        Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
        foreach (MeshFilter filter in rig.GetComponentsInChildren<MeshFilter>()) {
            foreach (Vector3 vertex in filter.sharedMesh.vertices) {
                Vector3 world = filter.transform.TransformPoint(vertex);
                min = Vector3.Min(min, world);
                max = Vector3.Max(max, world);
            }
        }
        // Height is -Z in the world
        lowest = -max.z;
        return max - min;
    }

    static bool Active(ActorRig rig, string part) {
        Transform t = rig.ModelRoot.Find(part);
        Assert.That(t, Is.Not.Null, "no part called " + part);
        return t.gameObject.activeSelf;
    }

    [Test]
    public void MaterialsUseTheLookbookPalette() {
        CityKit kit = CityKit.Default;
        Assert.That(kit, Is.Not.Null);
        var expected = new Dictionary<ActorMat, string> {
            { ActorMat.Brass, "br4" }, { ActorMat.BrassDark, "br3" }, { ActorMat.Steel, "co4" }, { ActorMat.WoodRed, "ru1" },
            { ActorMat.Ebony, "tw2" }, { ActorMat.Ivory, "pe3" }, { ActorMat.Eye, "ne0" }, { ActorMat.Shot, "pa3" }, { ActorMat.Void, "tw0" },
            { ActorMat.Cloth, "tw5" }, { ActorMat.ClothDark, "tw3" }, { ActorMat.Jade, "ne1" },
        };
        foreach (var pair in expected)
            Assert.That(kit.colorNames[ActorDraw.PaletteIndex(pair.Key)], Is.EqualTo(pair.Value), pair.Key.ToString());

        // The warning reds live past the palette, as flat (emissive) rows of the ramp LUT
        Assert.That(ActorDraw.PaletteIndex(ActorMat.ShotRing), Is.EqualTo(CityKit.WarningRed));
        Assert.That(CityKit.WarningRed, Is.GreaterThanOrEqualTo(kit.ColorCount));
        Color32 red = kit.Lut.GetPixel(CityKit.LutSteps / 2, CityKit.WarningRed);
        Assert.That(red.r, Is.GreaterThan(200));
        Assert.That(red.g, Is.LessThan(110));
        Assert.That(red.a, Is.EqualTo(255));
    }

    [Test]
    public void MeshesFaceOutwards() {
        // A tube, a ball, a box and a bell: every triangle's winding agrees with its normals
        var draw = new ActorDraw(true);
        draw.Begin();
        Assert.That(draw.Part("Test"), Is.True);
        draw.Tube(ActorDraw.V(0f, 0f, 0f), ActorDraw.V(0.3f, 0.1f, 1f), 0.1f, 0.2f, ActorMat.Brass, 3);
        draw.T(1f, 0f, 0f);
        draw.Ball(0.3f, ActorMat.Steel);
        draw.T(1f, 0f, 0f);
        draw.RX(0.7f);
        draw.Box(0.4f, 0.3f, 0.2f, ActorMat.Iron);
        draw.T(1f, 0f, 0f);
        draw.Bell(0.5f, 0.1f, 0.4f, ActorMat.Brass);
        Mesh mesh = draw.Parts[0].ToMesh();
        Vector3[] vertices = mesh.vertices, normals = mesh.normals;
        int[] triangles = mesh.triangles;
        int wrong = 0, counted = 0;
        for (int i = 0; i < triangles.Length; i += 3) {
            Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
            Vector3 face = Vector3.Cross(b - a, c - a);
            if (face.sqrMagnitude < 1e-12f)
                continue;   // collapsed at a pole
            counted++;
            if (Vector3.Dot(face, normals[triangles[i]] + normals[triangles[i + 1]] + normals[triangles[i + 2]]) <= 0f)
                wrong++;
        }
        Object.DestroyImmediate(mesh);
        Assert.That(counted, Is.GreaterThan(500));
        Assert.That(wrong, Is.EqualTo(0), "triangles facing inwards");
    }

    [Test]
    public void ThinTubesAreKeptAPixelWide() {
        var draw = new ActorDraw(true);
        draw.Begin();
        draw.Part("Test");
        draw.Tube(ActorDraw.V(0f, 0f, 0f), ActorDraw.V(0f, 0f, 1f), 0.005f, ActorMat.Steel);
        float widest = 0f;
        foreach (Vector3 v in draw.Parts[0].vertices)
            widest = Mathf.Max(widest, new Vector2(v.x, v.z).magnitude);
        Assert.That(widest, Is.EqualTo(ActorDraw.MinRadius).Within(1e-4f));
        Assert.That(ActorDraw.MinRadius * 2f * PixelView.PixelsPerMetre, Is.EqualTo(1f).Within(1e-3f), "one pixel of the wide view");
    }

    [Test]
    public void PartsAreInMockSpaceTurnedToUnity() {
        // Mock space is z up, y forward; Unity models are y up, z forward
        var draw = new ActorDraw(true);
        draw.Begin();
        draw.T(1f, 2f, 3f);
        draw.Part("Test");
        draw.Tube(ActorDraw.V(0f, 0f, 0f), ActorDraw.V(0f, 0f, 1f), 0.1f, ActorMat.Brass);
        ActorDraw.PartMesh part = draw.Parts[0];
        Assert.That(part.position, Is.EqualTo(new Vector3(1f, 3f, 2f)));
        float top = 0f;
        foreach (Vector3 v in part.vertices)
            top = Mathf.Max(top, v.y);
        Assert.That(top, Is.EqualTo(1f).Within(1e-4f), "the mock's +z is Unity's +y");
    }

    [Test]
    public void EveryEnemyPosesAllItsPartsAtEveryStage([ValueSource(nameof(Kinds))] string kind) {
        for (int stage = 0; stage <= 2; stage++) {
            ActorRig rig = Spawn(kind, stage);
            Assert.That(rig.PartCount, Is.GreaterThan(3));
            Assert.That(rig.ModelRoot.childCount, Is.EqualTo(rig.PartCount));
            foreach (MeshFilter filter in rig.GetComponentsInChildren<MeshFilter>(true))
                Assert.That(filter.sharedMesh, Is.Not.Null, kind + ": " + filter.name + " has no mesh");
        }
        // A mismatch between the model function and the prefab would have logged an error
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void ModelsAreTheAgreedSizes() {
        // E-3 cornet: 0.65 m tall
        Vector3 size = Size(Spawn("Grunt"), out float lowest);
        Assert.That(size.z, Is.InRange(0.6f, 0.75f), "cornet height");
        Assert.That(lowest, Is.InRange(-0.05f, 0.05f), "it stands on the ground");
        // E-4 bassoon: 2.2 m tall, thin
        size = Size(Spawn("Shooter"), out lowest);
        Assert.That(size.z, Is.InRange(2.1f, 2.35f), "bassoon height");
        Assert.That(size.x, Is.LessThan(0.8f), "bassoon is thin (its knees are the widest point)");
        // E-2 nyatiti: 1.7 m span, hovering
        size = Size(Spawn("Flyer"), out lowest);
        Assert.That(size.x, Is.InRange(1.5f, 1.95f), "nyatiti span");
        Assert.That(lowest, Is.GreaterThan(0.3f), "it hovers");
        // E-1 sousaphone: about 2.1 m tall, 1.7 m wide
        size = Size(Spawn("Stomper"), out lowest);
        Assert.That(size.z, Is.InRange(1.9f, 2.6f), "sousaphone height (about 2.1 m to the middle of the head bell, 2.5 to the top of its rim)");
        Assert.That(size.x, Is.InRange(1.5f, 2.3f), "sousaphone width (1.7 m of body and coil, 2.2 across the hand bells)");
        // MB-1: about 3.8 m to the valve caps, and the largest
        size = Size(Spawn("Mech"), out lowest);
        Assert.That(size.z, Is.InRange(3.6f, 4.05f), "mech height");
    }

    // Runs the player's model function at a pose: (lowest, highest) point in metres of the
    // visible parts (or of the part called `only`), and the part count
    static Vector2 PlayerExtent(in PlayerRig.Pose pose, out int parts, string only = null) {
        var draw = new ActorDraw(true);
        draw.Begin();
        PlayerRig.Draw(draw, pose);
        parts = draw.Count;
        float low = float.MaxValue, high = float.MinValue;
        foreach (ActorDraw.PartMesh part in draw.Parts) {
            if (!part.shown || only != null && part.name != only)
                continue;
            foreach (Vector3 vertex in part.vertices) {
                // Part meshes are y-up
                float height = (part.position + part.rotation * Vector3.Scale(part.scale, vertex)).y;
                low = Mathf.Min(low, height);
                high = Mathf.Max(high, height);
            }
        }
        return new Vector2(low, high);
    }

    [Test]
    public void ThePlayerIsASmallFacelessCloak() {
        // A little shorter than the 1.23 m stand-in on the enemy concept sheet, and squat
        Vector2 extent = PlayerExtent(PlayerRig.Idle(0f), out int count);
        Assert.That(extent.y, Is.InRange(0.95f, 1.12f), "height");
        Assert.That(extent.x, Is.InRange(-0.03f, 0.05f), "it stands on the ground");
        Assert.That(count, Is.GreaterThan(5));
        // The cloak comes down to the ankles: only the boots show under it
        Assert.That(PlayerExtent(PlayerRig.Idle(0f), out _, "Cloak").x, Is.InRange(0.03f, 0.13f), "hem");
        // No face: nothing on it is skin
        var draw = new ActorDraw(true);
        draw.Begin();
        PlayerRig.Draw(draw, PlayerRig.Idle(0f));
        foreach (ActorDraw.PartMesh part in draw.Parts)
            foreach (Color32 data in part.data)
                Assert.That((int)data.r, Is.Not.EqualTo(ActorDraw.PaletteIndex(ActorMat.Skin)), part.name);

        // Every pose declares the same parts, when building and when posing
        var poses = new[] { PlayerRig.Idle(1.3f), PlayerRig.Run(0f), PlayerRig.Run(1f / 12f), PlayerRig.Run(0.25f), PlayerRig.Dash(), PlayerRig.Down(0.1f), PlayerRig.Down(1f) };
        var posing = new ActorDraw(false);
        foreach (PlayerRig.Pose pose in poses) {
            PlayerExtent(pose, out int built);
            Assert.That(built, Is.EqualTo(count));
            posing.Begin();
            PlayerRig.Draw(posing, pose);
            Assert.That(posing.Count, Is.EqualTo(count));
        }

        // Feet stay on the ground through the run and the hem clears it; the dash is a low
        // leap; the fall ends lying down
        Assert.That(PlayerExtent(PlayerRig.Run(1f / 12f), out _).x, Is.InRange(-0.02f, 0.05f));
        Assert.That(PlayerExtent(PlayerRig.Dash(), out _).x, Is.InRange(-0.04f, 0.1f));
        Assert.That(PlayerExtent(PlayerRig.Down(1f), out _).y, Is.LessThan(0.6f));
        // The run is a four-frame cycle: legs pass, left forward, pass, right forward
        Assert.That(PlayerRig.Run(0f).legL, Is.EqualTo(0f).Within(0.01f));
        Assert.That(PlayerRig.Run(1f / 12f).legL, Is.GreaterThan(0.7f));
        Assert.That(PlayerRig.Run(3f / 12f).legR, Is.GreaterThan(0.7f));
    }

    [Test]
    public void DamageStagesTakeOffDecorativeParts() {
        ActorRig stomper = Spawn("Stomper");
        Assert.That(Active(stomper, "HandL") && Active(stomper, "Valve3") && Active(stomper, "Coil"), Is.True);
        Assert.That(Active(stomper, "CoilOpen"), Is.False);
        stomper.PoseInEditor(Vector2.up, 1);
        Assert.That(Active(stomper, "HandL") || Active(stomper, "Valve3"), Is.False, "stage 1: a hand bell and a chest valve");
        Assert.That(Active(stomper, "Coil"), Is.True);
        stomper.PoseInEditor(Vector2.up, 2);
        Assert.That(Active(stomper, "Coil"), Is.False, "stage 2: the big coil snaps open");
        Assert.That(Active(stomper, "CoilOpen"), Is.True);
        // The parts that telegraph attacks never come off
        Assert.That(Active(stomper, "Horn") && Active(stomper, "FootL") && Active(stomper, "FootR"), Is.True);

        ActorRig mech = Spawn("Mech", 2);
        Assert.That(Active(mech, "TubesA") || Active(mech, "TubesB") || Active(mech, "ShoulderBellL") || Active(mech, "ShoulderBellR") || Active(mech, "Band"), Is.False);
        Assert.That(Active(mech, "HeadStump"), Is.True, "one head valve sheared to a stump");
        Assert.That(Active(mech, "ArmL") && Active(mech, "ArmR") && Active(mech, "FistL") && Active(mech, "FistR"), Is.True, "both arms stay on");

        ActorRig shooter = Spawn("Shooter", 1);
        Assert.That(Active(shooter, "BellJoint"), Is.False);
        Assert.That(Active(shooter, "Mouth"), Is.True);

        ActorRig flyer = Spawn("Flyer", 2);
        Assert.That(Active(flyer, "YokeR") || Active(flyer, "ClawUpperL"), Is.False);
        Assert.That(Active(flyer, "YokeRBroken") && Active(flyer, "WingL") && Active(flyer, "ClawLowerR"), Is.True);
    }

    [Test]
    public void PosesStepOnTwos() {
        Assert.That(ActorRig.FrameRate, Is.EqualTo(12f));
        Assert.That(Anim.Frame(0.26f), Is.EqualTo(3));
        Assert.That(Anim.Stepped(0.34f, 3), Is.EqualTo(2f / 3f).Within(1e-4f));
        // The cornet's jab: reared back at 0.25 s, kicking leg thrown forward just after 0.3 s
        Assert.That(CornetRig.Kick(0.25f).legR, Is.LessThan(-0.5f));
        Assert.That(CornetRig.Kick(0.36f).legR, Is.GreaterThan(1f));
        // The bassoon's tone holes fill one by one through the inhale
        Assert.That(BassoonRig.Shoot(0.1f).lit, Is.EqualTo(0));
        Assert.That(BassoonRig.Shoot(0.6f).lit, Is.InRange(2, 3));
        Assert.That(BassoonRig.Shoot(1.05f).lit, Is.EqualTo(4));
        // The sousaphone's horn only glows while it charges
        Assert.That(SousaphoneRig.Blast(0.3f, 0f).hornGlow, Is.False);
        Assert.That(SousaphoneRig.Blast(1.6f, 0f).hornGlow, Is.True);
        // The mech's spin is about two and a half turns
        float turns = MechRig.Spin(MechRig.SpinStop, 0f).turret / (Mathf.PI * 2f);
        Assert.That(turns, Is.InRange(2.2f, 2.6f));
        Assert.That(MechRig.MaxPunchRange, Is.GreaterThan(8f));
    }
}
