using UnityEngine;

// A part that has come off an actor (damage stages, death): tumbles away, drops to the
// ground, lies there for a moment and shrinks out. Looks only; it has no collider.
public class ActorDebris : MonoBehaviour
{
    const float Gravity = 22f;

    Vector3 velocity;
    Vector3 spin;
    float life;
    float age;
    float rest;
    Vector3 startScale;

    public static ActorDebris Spawn(Mesh mesh, Material material, Transform source, Vector3 centre, float life) {
        var go = new GameObject("Debris " + mesh.name);
        go.transform.SetPositionAndRotation(source.position, source.rotation);
        go.transform.localScale = source.lossyScale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        var materials = new Material[mesh.subMeshCount];
        for (int i = 0; i < materials.Length; i++)
            materials[i] = material;
        renderer.sharedMaterials = materials;
        renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

        var debris = go.AddComponent<ActorDebris>();
        // Away from the middle of the actor, and up (height is -Z)
        Vector3 worldCentre = renderer.bounds.center;
        Vector2 away = (Vector2)(worldCentre - centre);
        away = away.sqrMagnitude > 1e-4f ? away.normalized : Random.insideUnitCircle.normalized;
        away = (away + Random.insideUnitCircle * 0.6f).normalized;
        debris.velocity = (Vector3)(away * Random.Range(1.6f, 3.6f)) + View.Up * Random.Range(2.5f, 5f);
        debris.spin = Random.insideUnitSphere * Random.Range(200f, 520f);
        debris.life = life * Random.Range(0.85f, 1.15f);
        debris.startScale = go.transform.localScale;
        // Rest with its middle about half its smallest side above the ground
        Vector3 size = renderer.bounds.size;
        debris.rest = Mathf.Max(0.03f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.5f);
        debris.Lift(worldCentre);
        return debris;
    }

    // The pivot of a part is rarely its middle: remember the offset so the middle lands
    Vector3 pivotOffset;
    void Lift(Vector3 worldCentre) => pivotOffset = transform.InverseTransformPoint(worldCentre);

    void Update() {
        float dt = Time.deltaTime;
        age += dt;
        if (age >= life) {
            Destroy(gameObject);
            return;
        }

        velocity.z += Gravity * dt;
        transform.position += velocity * dt;
        transform.Rotate(spin * dt, Space.World);
        Vector3 centre = transform.TransformPoint(pivotOffset);
        float floorZ = Ground.ZAt(centre);
        if (centre.z > floorZ - rest && velocity.z > 0f) {
            // On the ground: one soft bounce, then it settles
            transform.position += new Vector3(0f, 0f, floorZ - rest - centre.z);
            velocity = new Vector3(velocity.x * 0.45f, velocity.y * 0.45f, velocity.z > 2.5f ? -velocity.z * 0.3f : 0f);
            spin *= 0.4f;
        }

        float left = life - age;
        if (left < 0.3f)
            transform.localScale = startScale * (left / 0.3f);
    }
}
