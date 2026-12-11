using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Builds an actor model (ActorRig + ActorDraw) at runtime instead of through a prefab: the rig's
// model function is run once in build mode, its part meshes are cached per rig type, and the rig
// is bound to a "Model" child holding them. For the tutorial's own actors (the music box, the
// checkpoint's pipes), which exist in no scene or prefab.
public static class RuntimeActor
{
    class Built
    {
        public Mesh[] meshes;
        public ActorDraw.PartMesh[] parts;
    }

    static readonly Dictionary<System.Type, Built> cache = new Dictionary<System.Type, Built>();

    // Adds a TRig and its model to `root`
    public static TRig Attach<TRig>(GameObject root) where TRig : ActorRig {
        bool active = root.activeSelf;
        // inactive while it is put together, so the rig's Awake sees its parts
        root.SetActive(false);
        var model = new GameObject("Model").transform;
        model.SetParent(root.transform, false);
        model.localRotation = View.ModelRotation;
        var rig = root.AddComponent<TRig>();

        if (!cache.TryGetValue(typeof(TRig), out Built built) || built.meshes.Length == 0 || built.meshes[0] == null) {
            var draw = new ActorDraw(true);
            rig.BuildModel(draw);
            built = new Built { parts = draw.Parts.ToArray(), meshes = new Mesh[draw.Parts.Count] };
            for (int i = 0; i < built.meshes.Length; i++) {
                built.meshes[i] = draw.Parts[i].ToMesh();
                built.meshes[i].name = typeof(TRig).Name + " " + draw.Parts[i].name;
                built.meshes[i].hideFlags = HideFlags.HideAndDontSave;
            }
            cache[typeof(TRig)] = built;
        }

        var parts = new Transform[built.meshes.Length];
        var drops = new bool[parts.Length];
        for (int i = 0; i < parts.Length; i++) {
            ActorDraw.PartMesh part = built.parts[i];
            var go = new GameObject(part.name);
            go.transform.SetParent(model, false);
            go.transform.localPosition = part.position;
            go.transform.localRotation = part.rotation;
            go.transform.localScale = part.scale;
            go.AddComponent<MeshFilter>().sharedMesh = built.meshes[i];
            var renderer = go.AddComponent<MeshRenderer>();
            var materials = new Material[built.meshes[i].subMeshCount];
            for (int k = 0; k < materials.Length; k++) materials[k] = ActorRig.SharedMaterial;
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            go.SetActive(part.shown);
            parts[i] = go.transform;
            drops[i] = part.drops;
        }
        rig.Bind(model, parts, drops);
        root.SetActive(active);
        return rig;
    }
}
