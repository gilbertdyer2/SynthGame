using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// Drives the Room Editor's edit operations without a Scene view: the window lives in the
// editor assembly (which test assemblies can't reference), so it is reached by reflection.
// Covers the path from a pick, through a stroke, into the layout asset and the live preview.
public class RoomEditorTests
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    Type windowType;
    EditorWindow window;
    RoomLayout layout;

    [SetUp]
    public void SetUp() {
        windowType = Type.GetType("RoomEditorWindow, Assembly-CSharp-Editor");
        Assert.That(windowType, Is.Not.Null, "RoomEditorWindow");
        if (CityKit.Default == null)
            Assert.Ignore("Import the city kit first: SynthGame > City > Import Lookbook Mock");

        // 8 x 6 m of floor, one cell thick
        layout = ScriptableObject.CreateInstance<RoomLayout>();
        var grid = new VoxelGrid();
        grid.Fill(new Vector3Int(0, 0, -1), new Vector3Int(16, 12, 0), VoxelGrid.Make(1));
        layout.SaveGrid(grid);
        layout.playerStart = new Vector2(2f, 2f);

        window = (EditorWindow)ScriptableObject.CreateInstance(windowType);
        Call("SetLayout", layout);
    }

    [TearDown]
    public void TearDown() {
        if (window != null)
            UnityEngine.Object.DestroyImmediate(window);
        if (layout != null)
            UnityEngine.Object.DestroyImmediate(layout);
        Undo.ClearAll();
    }

    object Call(string method, params object[] args) => windowType.GetMethod(method, Any, null, Array.ConvertAll(args, a => a.GetType()), null).Invoke(window, args);
    T Get<T>(string field) => (T)windowType.GetField(field, Any).GetValue(window);
    void Set(string field, object value) => windowType.GetField(field, Any).SetValue(window, value);
    object Tool(string name) => Enum.Parse(windowType.GetNestedType("VoxelTool", Any), name);
    static T Field<T>(object boxed, string field) => (T)boxed.GetType().GetField(field, Any).GetValue(boxed);

    VoxelRoom Preview => Get<VoxelRoom>("preview");

    // What clicking straight down at a ground position would hit
    object PickDown(float x, float y) => Call("PickVoxel", new Vector3(x, y, 20f), Vector3.back);

    void StrokeAt(string tool, float x, float y, bool adds) {
        Set("tool", Tool(tool));
        object pick = PickDown(x, y);
        Assert.That(Field<bool>(pick, "valid"), Is.True);
        Call("BeginStroke", pick, adds);
        Call("Stroke", Tool(tool), Get<Vector3Int>("boxAnchor"));
        Call("EndStroke", false);
    }

    [Test]
    public void OpeningALayoutBuildsALivePreviewOutsideTheScene() {
        VoxelRoom preview = Preview;
        Assert.That(preview, Is.Not.Null);
        Assert.That(preview.Layout, Is.EqualTo(layout));
        Assert.That(preview.AllFaces, Is.True, "the editor shows every side");
        Assert.That(preview.gameObject.hideFlags & HideFlags.DontSave, Is.EqualTo(HideFlags.DontSave), "never saved with the open scene");
        Assert.That(preview.Grid.CountSolid(), Is.EqualTo(16 * 12));
        Assert.That(preview.GetComponentsInChildren<MeshFilter>(true).Length, Is.GreaterThan(0));

        UnityEngine.Object.DestroyImmediate(window);
        window = null;
        Assert.That(Resources.FindObjectsOfTypeAll<VoxelRoom>(), Has.None.Matches<VoxelRoom>(r => r != null && r.name == "Room Editor Preview"),
                    "closing the window removes the preview");
    }

    [Test]
    public void PickingReportsTheFaceUnderTheCursorOrTheWorkPlane() {
        object onFloor = PickDown(1.25f, 1.25f);
        Assert.That(Field<bool>(onFloor, "solid"), Is.True);
        Assert.That(Field<Vector3Int>(onFloor, "cell"), Is.EqualTo(new Vector3Int(2, 2, -1)));
        Assert.That(Field<Vector3Int>(onFloor, "normal"), Is.EqualTo(new Vector3Int(0, 0, 1)));
        Assert.That(Field<Vector3>(onFloor, "point").z, Is.EqualTo(0f).Within(1e-4f));

        // Off the slab: lands on the work plane; adding there makes a cell whose top is on it
        object offFloor = PickDown(-3.25f, 1.25f);
        Assert.That(Field<bool>(offFloor, "valid"), Is.True);
        Assert.That(Field<bool>(offFloor, "solid"), Is.False);
        Assert.That(Field<Vector3Int>(offFloor, "cell") + Field<Vector3Int>(offFloor, "normal"), Is.EqualTo(new Vector3Int(-7, 2, -1)));
        Assert.That(Field<Vector3>(offFloor, "point").z, Is.EqualTo(0f).Within(1e-4f));
    }

    [Test]
    public void AddEraseAndPaintStrokesEditTheLayoutAsset() {
        Set("block", 2);
        Set("brush", 2);
        StrokeAt("Add", 3.25f, 3.25f, true);
        VoxelGrid saved = layout.LoadGrid();
        Assert.That(saved.CountSolid(), Is.EqualTo(16 * 12 + 4), "a 2 x 2 brush on top of the floor");
        Assert.That(saved.Block(6, 6, 0), Is.EqualTo(2));
        Assert.That(saved.Block(7, 7, 0), Is.EqualTo(2));
        Assert.That(Preview.Map.At(6, 6), Is.EqualTo(RoomMap.Kind.Obstacle), "the preview's walkable map follows the edit");

        // Extending the floor outwards from empty space (work plane at ground level)
        Set("brush", 1);
        StrokeAt("Add", -0.25f, 1.25f, true);
        Assert.That(layout.LoadGrid().Block(-1, 2, -1), Is.EqualTo(2), "builds floor on the work plane");

        Set("block", 3);
        StrokeAt("Paint", 3.25f, 3.25f, false);
        Assert.That(layout.LoadGrid().Block(6, 6, 0), Is.EqualTo(3));

        Set("vines", 3);
        StrokeAt("Vines", 3.25f, 3.25f, false);
        Assert.That(VoxelGrid.VinesOf(layout.LoadGrid().Get(6, 6, 0)), Is.EqualTo(3));
        Assert.That(layout.LoadGrid().Block(6, 6, 0), Is.EqualTo(3), "vines keep the block type");

        StrokeAt("Erase", 3.25f, 3.25f, false);
        saved = layout.LoadGrid();
        Assert.That(saved.Solid(6, 6, 0), Is.False);
        Assert.That(saved.Solid(6, 6, -1), Is.True, "only the clicked layer is removed");
    }

    [Test]
    public void BoxToolFillsTheDraggedRectangleToItsHeight() {
        Set("tool", Tool("Box"));
        Set("block", 4);
        Set("boxHeight", 3);
        Call("BeginStroke", PickDown(1.25f, 1.25f), true);
        Set("boxCurrent", new Vector3Int(5, 3, 0));
        Call("EndStroke", false);
        VoxelGrid saved = layout.LoadGrid();
        Assert.That(saved.CountSolid(), Is.EqualTo(16 * 12 + 4 * 2 * 3));
        Assert.That(saved.Block(5, 3, 2), Is.EqualTo(4));
        Assert.That(saved.Solid(5, 3, 3), Is.False);

        // Shift carves the same footprint back out of the top layer
        Set("boxHeight", 1);
        Call("BeginStroke", PickDown(1.25f, 1.25f), true);
        Set("boxCurrent", new Vector3Int(5, 3, 3));
        Call("EndStroke", true);
        saved = layout.LoadGrid();
        Assert.That(saved.Solid(3, 2, 2), Is.False);
        Assert.That(saved.Solid(3, 2, 1), Is.True);
    }

    [Test]
    public void PropsLightsAndSpawnsArePlacedOnWhatIsUnderTheCursor() {
        CityKit kit = CityKit.Default;
        Set("sprite", kit.sprites[0].name);
        Set("propSolid", true);
        Call("PlaceProp", PickDown(2.1f, 3.1f));
        Assert.That(layout.props.Count, Is.EqualTo(1));
        Assert.That(layout.props[0].position, Is.EqualTo(new Vector3(2f, 3f, 0f)), "snapped to a quarter metre, standing on the floor");
        Assert.That(layout.props[0].solid, Is.True);

        Set("lightHeight", 2f);
        Call("PlaceLight", PickDown(4f, 4f));
        Assert.That(layout.lights.Count, Is.EqualTo(1));
        Assert.That(layout.lights[0].position.z, Is.EqualTo(2f).Within(1e-4f), "hangs above the surface");

        Set("spawnKind", EnemyKind.Shooter);
        Set("spawnWave", 1);
        Call("PlaceSpawn", PickDown(6.2f, 4.8f));
        Assert.That(layout.spawns.Count, Is.EqualTo(1));
        Assert.That(layout.spawns[0].kind, Is.EqualTo(EnemyKind.Shooter));
        Assert.That(layout.spawns[0].wave, Is.EqualTo(1));
        Assert.That(layout.spawns[0].position, Is.EqualTo(new Vector2(6f, 5f)));
        Assert.That(layout.WaveCount, Is.EqualTo(2));

        // The preview shows the prop straight away
        Assert.That(Preview.transform.GetComponentsInChildren<MeshRenderer>(true), Has.Some.Matches<MeshRenderer>(r => r.name == kit.sprites[0].name));
    }

    [Test]
    public void ValidationFlagsUnreachableSpawnsAndExits() {
        layout.exitPosition = new Vector2(6f, 3f);
        var problems = (System.Collections.Generic.List<string>)Call("Validate");
        Assert.That(problems, Is.Empty);

        layout.spawns.Add(new RoomLayout.Spawn { kind = EnemyKind.Grunt, position = new Vector2(40f, 40f) });
        layout.exitPosition = new Vector2(-20f, 3f);
        problems = (System.Collections.Generic.List<string>)Call("Validate");
        Assert.That(problems.Count, Is.EqualTo(2));
    }
}
