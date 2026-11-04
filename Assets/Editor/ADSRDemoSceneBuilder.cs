using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static SceneBuildKit;

// Builds Assets/Scenes/ADSR_Demo.unity: a practice arena with training dummies at set
// distances, a patch bay, and the envelope-driven synth weapon on the player.
// Re-run it any time to regenerate the scene from code.
public static class ADSRDemoSceneBuilder
{
    const string ScenePath = "Assets/Scenes/ADSR_Demo.unity";

    static readonly Vector2 Spawn = new Vector2(-10f, 0f);

    [MenuItem("SynthGame/Build ADSR Demo Scene")]
    public static void BuildFromMenu() {
        if (File.Exists(ScenePath) &&
            !EditorUtility.DisplayDialog("Rebuild ADSR demo scene?",
                                         ScenePath + " already exists and will be regenerated. Any manual edits to it will be lost.",
                                         "Rebuild", "Cancel"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        Build();
    }

    // Unity -batchmode -executeMethod ADSRDemoSceneBuilder.BuildFromCommandLine -quit
    public static void BuildFromCommandLine() {
        Build();
    }

    static void Build() {
        LoadAssets();
        SynthTuning tuning = EnsureTuning();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        CreateWwiseGlobal();
        CreateArena();
        GameObject player = CreatePlayer(Spawn, tuning, out EnvelopeWeapon weapon);
        CreateCamera(player.transform);
        CreatePatchBay(new Vector2(-13f, -5.5f));

        CreateDummy("Dummy (4 m)", Spawn + Polar(4f, 0f), new Vector2(1f, 1.4f), "4 m");
        CreateDummy("Dummy (7 m)", Spawn + Polar(7f, 25f), new Vector2(1f, 1.4f), "7 m");
        CreateDummy("Dummy (9 m)", Spawn + Polar(9f, -25f), new Vector2(1f, 1.4f), "9 m");
        for (int i = 0; i < 3; i++)
            CreateDummy("Pierce Dummy " + (i + 1), new Vector2(4f + i * 1.6f, 5.5f), new Vector2(0.7f, 1f), i == 1 ? "pierce row" : "");

        CreateLabel("Spawn label", Spawn + new Vector2(0f, -1.2f), "start here", 2.5f, new Color(1f, 1f, 1f, 0.5f));
        CreateSprite("Spawn pad", Circle, Spawn, Vector2.one * 2.4f, new Color(1f, 1f, 1f, 0.06f), -9, null);
        CreateLabel("Pierce hint", new Vector2(5.6f, 4f), "fire along the row: pure notes pass through one target", 2.2f, new Color(1f, 1f, 1f, 0.45f));

        CreateHUD(weapon, "ADSR PRACTICE", new string[0]);

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("ADSR demo scene built at " + ScenePath);
    }

    static void CreateArena() {
        var arena = new GameObject("Arena").transform;
        CreateSprite("Floor", Square, new Vector2(0f, 0f), new Vector2(34f, 20f), new Color(0.08f, 0.08f, 0.11f), -10, arena);

        Color wallColor = new Color(0.22f, 0.22f, 0.3f);
        CreateWall("Wall N", new Vector2(0f, 10.5f), new Vector2(36f, 1f), wallColor, arena);
        CreateWall("Wall S", new Vector2(0f, -10.5f), new Vector2(36f, 1f), wallColor, arena);
        CreateWall("Wall W", new Vector2(-17.5f, 0f), new Vector2(1f, 22f), wallColor, arena);
        CreateWall("Wall E", new Vector2(17.5f, 0f), new Vector2(1f, 22f), wallColor, arena);

        // Distance rings around the start pad line up with the dummies
        foreach (float radius in new[] { 4f, 7f, 9f }) {
            var ring = new GameObject("Range ring " + radius + "m");
            ring.transform.SetParent(arena, false);
            ring.transform.position = Spawn;
            var line = ring.AddComponent<LineRenderer>();
            ConfigureLine(line, 0.03f, new Color(1f, 1f, 1f, 0.07f), -9);
            const int segments = 96;
            line.positionCount = segments;
            for (int i = 0; i < segments; i++) {
                float angle = i * Mathf.PI * 2f / segments;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
            }
        }
    }
}
