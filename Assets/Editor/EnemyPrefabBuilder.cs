using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static SceneBuildKit;
using Object = UnityEngine.Object;

// Builds the five enemy prefabs (docs/enemy-rework) from code: each rig's model function is
// run once to get its rigid parts, the part meshes are saved as one asset per enemy in
// Enemies/Models, and the prefab is a 2D body (rigidbody, circle collider, health) with a
// "Model" child holding one mesh object per part (BuildModel, which the player's model also
// goes through). Enemy stats are the table in BuildAll.
// Run by the Run Demo scene builder, or on its own from the menu.
public static class EnemyPrefabBuilder
{
    public const string PrefabFolder = "Assets/Game/Enemies/Prefabs";
    public const string ModelFolder = "Assets/Game/Enemies/Models";
    public const string MaterialPath = ModelFolder + "/Actor.mat";

    [MenuItem("SynthGame/Build Enemy Prefabs")]
    public static void BuildFromMenu() {
        LoadAssets();
        BuildAll();
        AssetDatabase.SaveAssets();
    }

    // tools/unity.sh method EnemyPrefabBuilder.BuildFromCommandLine
    public static void BuildFromCommandLine() => BuildFromMenu();

    // Enemy HP is balanced against ~45 DPS per default weapon. The cornet comes in packs of
    // three (see RunSceneBuilder.SwarmSize), so a pack is worth about one old grunt.
    public static Dictionary<EnemyKind, GameObject> BuildAll() {
        Directory.CreateDirectory(PrefabFolder);
        Directory.CreateDirectory(ModelFolder);
        var prefabs = new Dictionary<EnemyKind, GameObject>();

        // E-3 cornet swarmer: 0.65 m tall
        prefabs[EnemyKind.Grunt] = Build<GruntEnemy, CornetRig>("Grunt", hp: 34f, mass: 1.5f, radius: 0.28f, height: 0.65f, barWidth: 0.6f, enemy => {
            SetField(enemy, "moveSpeed", 4.4f);
            SetField(enemy, "acceleration", 36f);
        });

        // E-2 nyatiti flyer: 1.7 m span, hovering at about 1.15 m
        prefabs[EnemyKind.Flyer] = Build<FlyerEnemy, NyatitiRig>("Flyer", hp: 40f, mass: 0.6f, radius: 0.36f, height: 2.1f, barWidth: 0.8f, enemy => {
            SetField(enemy, "moveSpeed", 5f);
            SetField(enemy, "acceleration", 40f);
        });

        // E-4 bassoon shooter: 2.2 m tall, thin
        prefabs[EnemyKind.Shooter] = Build<ShooterEnemy, BassoonRig>("Shooter", hp: 60f, mass: 1.5f, radius: 0.3f, height: 2.25f, barWidth: 0.8f, enemy => {
            SetField(enemy, "moveSpeed", 3.4f);
            SetField(enemy, "acceleration", 30f);
        });

        // E-1 sousaphone stomper: about 2.1 m tall, 1.7 m wide
        prefabs[EnemyKind.Stomper] = Build<StomperEnemy, SousaphoneRig>("Stomper", hp: 260f, mass: 30f, radius: 0.78f, height: 2.2f, barWidth: 1.4f, enemy => {
            SetField(enemy, "moveSpeed", 1f);
            SetField(enemy, "acceleration", 80f);
        });

        // MB-1 trombone mech: about 3.8 m to the valve caps
        prefabs[EnemyKind.Mech] = Build<MechEnemy, MechRig>("Mech", hp: 700f, mass: 200f, radius: 0.95f, height: 3.9f, barWidth: 2.2f, enemy => {
            SetField(enemy, "moveSpeed", 1f);
            SetField(enemy, "acceleration", 20f);
        });
        return prefabs;
    }

    // Actor models are lit through shader globals a city room sets when it is entered. In the
    // editor with no room about (a prefab opened on its own, the demo scenes) give them the
    // neutral fallback so they don't show up black.
    [InitializeOnLoadMethod]
    static void LightActorsInTheEditor() {
        EditorApplication.delayCall += CityLighting.ApplyFallback;
        UnityEditor.SceneManagement.EditorSceneManager.sceneOpened += (scene, mode) => EditorApplication.delayCall += CityLighting.ApplyFallback;
        UnityEditor.SceneManagement.PrefabStage.prefabStageOpened += stage => CityLighting.ApplyFallback();
    }

    static Material ActorMaterial() {
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        Shader shader = Shader.Find("SynthGame/CityActor");
        if (material == null) {
            material = new Material(shader) { name = "Actor" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        else if (material.shader != shader) {
            material.shader = shader;
            EditorUtility.SetDirty(material);
        }
        return material;
    }

    // `height` is the model's standing height in metres (the health bar sits just above it)
    static GameObject Build<TEnemy, TRig>(string name, float hp, float mass, float radius, float height, float barWidth, Action<TEnemy> setup)
        where TEnemy : Enemy where TRig : ActorRig {
        var root = new GameObject(name);
        var body = root.AddComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.freezeRotation = true;
        body.mass = mass;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        var collider = root.AddComponent<CircleCollider2D>();
        collider.radius = radius;
        collider.sharedMaterial = NoFriction;
        var health = root.AddComponent<Health>();
        SetField(health, "maxHp", hp);
        root.AddComponent<Damageable>();

        TRig rig = BuildModel<TRig>(root, ModelFolder + "/" + name + ".asset");

        var enemy = root.AddComponent<TEnemy>();
        SetField(enemy, "rig", rig);
        SetField(enemy, "visual", rig.ModelRoot);
        SetField(enemy, "radius", radius);
        SetField(enemy, "healthBarWidth", barWidth);
        SetField(enemy, "healthBarHeight", height + 0.25f);
        setup(enemy);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + "/" + name + ".prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    // Adds the rig and its model to `root`: runs the rig's model function once, saves the part
    // meshes at `meshPath` and creates a "Model" child with one mesh object per part. Also used
    // for the player (SceneBuildKit.CreatePlayer).
    public static TRig BuildModel<TRig>(GameObject root, string meshPath) where TRig : ActorRig {
        string folder = Path.GetDirectoryName(meshPath).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(folder)) {
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
        }

        // Models are authored y-up; this stands them on the ground plane (see View)
        var model = new GameObject("Model").transform;
        model.SetParent(root.transform, false);
        model.localRotation = View.ModelRotation;

        var rig = root.AddComponent<TRig>();
        var draw = new ActorDraw(true);
        rig.BuildModel(draw);
        Mesh[] meshes = SaveMeshes(meshPath, draw.Parts);
        Material material = ActorMaterial();

        var parts = new Transform[draw.Parts.Count];
        var drops = new bool[parts.Length];
        for (int i = 0; i < parts.Length; i++) {
            ActorDraw.PartMesh part = draw.Parts[i];
            var go = new GameObject(part.name);
            go.transform.SetParent(model, false);
            go.transform.localPosition = part.position;
            go.transform.localRotation = part.rotation;
            go.transform.localScale = part.scale;
            go.AddComponent<MeshFilter>().sharedMesh = meshes[i];
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = Enumerable.Repeat(material, meshes[i].subMeshCount).ToArray();
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            go.SetActive(part.shown);
            parts[i] = go.transform;
            drops[i] = part.drops;
        }
        rig.Bind(model, parts, drops);
        EditorUtility.SetDirty(rig);
        Debug.Log("Actor model " + Path.GetFileNameWithoutExtension(meshPath) + ": " + parts.Length + " parts, " + draw.Parts.Sum(p => p.vertices.Count) + " vertices");
        return rig;
    }

    // One asset holding every part mesh of a model. Parts with the same geometry (valves,
    // chain links) share a mesh. Meshes are rewritten in place when the part list is
    // unchanged, so references from prefabs and scenes survive a rebuild. Unity names an
    // asset's main object after the file, so the first mesh goes by the file's name.
    static Mesh[] SaveMeshes(string path, List<ActorDraw.PartMesh> parts) {
        var unique = new Dictionary<string, int>();
        var owner = new int[parts.Count];
        var names = new string[parts.Count];
        for (int i = 0; i < parts.Count; i++) {
            string key = parts[i].GeometryKey();
            if (!unique.TryGetValue(key, out owner[i])) {
                owner[i] = i;
                names[i] = unique.Count == 0 ? Path.GetFileNameWithoutExtension(path) : parts[i].name;
                unique[key] = i;
            }
        }
        var wanted = new HashSet<string>(names.Where(n => n != null));
        if (wanted.Count != unique.Count)
            Debug.LogError("Actor model: duplicate part names in " + path);

        Dictionary<string, Mesh> existing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToDictionary(m => m.name);
        if (existing.Count > 0 && !wanted.SetEquals(existing.Keys)) {
            AssetDatabase.DeleteAsset(path);
            existing.Clear();
        }

        var meshes = new Mesh[parts.Count];
        bool created = existing.Count > 0;
        for (int i = 0; i < parts.Count; i++) {
            if (owner[i] != i) {
                meshes[i] = meshes[owner[i]];
                continue;
            }
            existing.TryGetValue(names[i], out Mesh mesh);
            bool isNew = mesh == null;
            mesh = parts[i].ToMesh(mesh);
            mesh.name = names[i];
            if (isNew) {
                if (!created) {
                    AssetDatabase.CreateAsset(mesh, path);
                    created = true;
                }
                else
                    AssetDatabase.AddObjectToAsset(mesh, path);
            }
            else
                EditorUtility.SetDirty(mesh);
            meshes[i] = mesh;
        }
        return meshes;
    }
}
