using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// An old stone door across one of a room's openings (the tutorial): a slab carved with a stave,
// solid until the music box's tune opens it; then it grinds down into its sill. Built from one
// generator box through StretchMesher, so it is lit and textured like the walls round it.
public class StoneDoor : MonoBehaviour
{
    public const float Height = 2.35f, Thickness = 0.4f;

    BoxCollider2D blocker;
    MeshRenderer slab;
    Mesh mesh;
    float length;

    public bool IsOpen { get; private set; }
    // Ground points: the middle of the door, and where to stand in front of it (inside the room it closes)
    public Vector2 Centre { get; private set; }
    public Vector2 Front { get; private set; }
    // Unit ground direction through the door, out of the room
    public Vector2 Through { get; private set; }
    public int Room { get; private set; }
    public event System.Action<StoneDoor> Opened;

    public static StoneDoor Create(StretchWorld world, GenDoor d, Transform parent) {
        StretchRoom R = world.Stretch.rooms[d.room];
        bool alongY = Edges.AlongY(d.edge);
        float line = d.edge == Edge.X0 ? R.x0 : d.edge == Edge.X1 ? R.x1 : d.edge == Edge.Y0 ? R.y0 : R.y1;
        float sign = Edges.IsBack(d.edge) ? -1f : 1f;
        var box = new GenBox {
            z0 = d.z - 0.05f, z1 = d.z + Height, top = "stoneTop", grime = false, wins = 0f, seed = 17 + d.room,
            sx = alongY ? "staveStone" : "retain", sy = alongY ? "retain" : "staveStone",
        };
        float lo = line - Thickness * 0.6f, hi = line + Thickness * 0.4f;
        if (alongY) box.At(new GRect(lo, d.a0, hi, d.a1));
        else box.At(new GRect(d.a0, lo, d.a1, hi));

        var go = new GameObject("Stone Door " + d.room);
        go.transform.SetParent(parent, false);
        var door = go.AddComponent<StoneDoor>();
        door.Room = d.room;
        door.length = d.a1 - d.a0;

        var mesher = new StretchMesher(world.Kit, new Stretch());
        mesher.Add(box, box.seed);
        var slab = new GameObject("Slab");
        slab.transform.SetParent(go.transform, false);
        slab.transform.localPosition = new Vector3(0f, 0f, StretchWorld.FloorDrop);
        foreach (var (key, m) in mesher.Meshes()) {
            m.hideFlags = HideFlags.HideAndDontSave;
            door.mesh = m;
            slab.AddComponent<MeshFilter>().sharedMesh = m;
            door.slab = slab.AddComponent<MeshRenderer>();
            door.slab.sharedMaterial = world.Kit.BlockMaterial;
            door.slab.shadowCastingMode = ShadowCastingMode.On;
            door.slab.lightProbeUsage = LightProbeUsage.Off;
            door.slab.reflectionProbeUsage = ReflectionProbeUsage.Off;
            break;
        }

        float mid = (d.a0 + d.a1) * 0.5f;
        Vector2 centre = alongY ? new Vector2(line, mid) : new Vector2(mid, line);
        Vector2 outward = alongY ? new Vector2(sign, 0f) : new Vector2(0f, sign);
        Vector2 front = centre - outward * 1.5f;
        Vector2 origin = world.transform.position;
        door.Centre = GenSpace.ToGround(centre.x, centre.y) + origin;
        door.Front = GenSpace.ToGround(front.x, front.y) + origin;
        door.Through = GenSpace.ToGround(outward.x, outward.y);

        // the obstacle, in the stretch's own space (the door object sits at its origin)
        door.blocker = go.AddComponent<BoxCollider2D>();
        Vector2 local = GenSpace.ToGround(centre.x, centre.y);
        door.blocker.offset = local;
        door.blocker.size = alongY ? new Vector2(Thickness + 0.2f, door.length + 0.2f) : new Vector2(door.length + 0.2f, Thickness + 0.2f);
        return door;
    }

    public void Open(bool instantly = false) {
        if (IsOpen)
            return;
        IsOpen = true;
        Opened?.Invoke(this);
        if (instantly || !Application.isPlaying || !isActiveAndEnabled) {
            blocker.enabled = false;
            if (slab != null) slab.enabled = false;
            return;
        }
        StartCoroutine(Sink());
    }

    // The slab grinds down into the floor, shedding dust along its foot
    IEnumerator Sink() {
        const float time = 1.25f;
        Vector2 side = new Vector2(-Through.y, Through.x);
        FollowCamera.Shake(0.08f, 0.5f);
        var dust = new Color(0.72f, 0.7f, 0.66f, 0.8f);
        float next = 0f;
        for (float t = 0f; t < time; t += Time.deltaTime) {
            float u = t / time, eased = u * u * (3f - 2f * u);
            // a shudder as it starts, then down
            float shudder = (1f - u) * 0.015f * Mathf.Sin(t * 70f);
            if (slab != null)
                slab.transform.localPosition = new Vector3(0f, 0f, StretchWorld.FloorDrop + eased * (Height + 0.1f)) + (Vector3)(side * shudder);
            if (u > 0.55f)
                blocker.enabled = false;
            if (t >= next) {
                next = t + 0.09f;
                Fx.Burst(Centre + side * Random.Range(-length * 0.5f, length * 0.5f), dust, 2, 1.4f, 0.16f, 0.4f);
            }
            yield return null;
        }
        blocker.enabled = false;
        if (slab != null) slab.enabled = false;
    }

    void OnDestroy() {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
    }
}
