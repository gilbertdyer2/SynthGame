using UnityEngine;
using UnityEngine.Rendering;

// A fading copy of an actor model as it stood at one moment (the player's dash afterimages):
// its visible parts in one flat colour that thins out through a dither (ActorGhost.shader),
// so it stays on the pixel grid like everything else. Looks only.
public class ActorGhost : MonoBehaviour
{
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static Shader shader;

    Material material;
    Color tint;
    float life;
    float age;

    public static ActorGhost Spawn(Transform[] parts, Color tint, float lifetime) {
        if (shader == null)
            shader = Resources.Load<Shader>("SynthGame/ActorGhost");
        if (shader == null)
            return null;

        var ghost = new GameObject("Actor Ghost").AddComponent<ActorGhost>();
        ghost.material = new Material(shader) { name = "Actor Ghost" };
        ghost.material.SetColor(ColorId, tint);
        ghost.tint = tint;
        ghost.life = lifetime;
        foreach (Transform part in parts) {
            var filter = part.GetComponent<MeshFilter>();
            if (!part.gameObject.activeInHierarchy || filter == null || filter.sharedMesh == null)
                continue;
            var copy = new GameObject(part.name);
            copy.transform.SetParent(ghost.transform, false);
            // Ghosts are taken outside rendering, where actors stand at height 0: put them on the floor
            copy.transform.SetPositionAndRotation(part.position + new Vector3(0f, 0f, Ground.ZAt(part.position)), part.rotation);
            copy.transform.localScale = part.lossyScale;
            copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var renderer = copy.AddComponent<MeshRenderer>();
            var materials = new Material[filter.sharedMesh.subMeshCount];
            for (int i = 0; i < materials.Length; i++)
                materials[i] = ghost.material;
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
        return ghost;
    }

    void Update() {
        age += Time.deltaTime;
        if (age >= life) {
            Destroy(gameObject);
            return;
        }
        Color colour = tint;
        colour.a *= 1f - age / life;
        material.SetColor(ColorId, colour);
    }

    void OnDestroy() {
        if (material != null)
            Destroy(material);
    }
}
