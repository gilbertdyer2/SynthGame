using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Draws an actor standing on the floor under it (Ground) while its gameplay stays on the XY plane.
// The root can't move in Z: it carries an interpolated Rigidbody2D, and any write to its transform
// would teleport the body. So the actor's children (model, health bar) are lifted only while the
// frame renders and put back afterwards; game code never sees the offset. The drawn height eases
// toward the floor so steps and stairs read as a climb rather than a jump.
[DisallowMultipleComponent]
public class StandOnGround : MonoBehaviour
{
    [Tooltip("Metres per second the drawn height follows a change of floor")]
    [SerializeField] float climbSpeed = 10f;

    static readonly List<StandOnGround> all = new List<StandOnGround>();
    static bool hooked, lifted;

    float height;
    bool settled;

    // Replaces the floor height (noclip: Ground.SurfaceAt); gets the position and the current height
    public System.Func<Vector2, float, float> HeightSource { get; set; }
    readonly List<Transform> children = new List<Transform>();

    // Metres above the ground plane the actor is drawn at
    public float Height => settled ? height : Ground.HeightAt(transform.position);

    // The drawn height of an actor (its floor when it has no StandOnGround)
    public static float HeightOf(Transform actor) {
        if (actor == null)
            return 0f;
        return actor.TryGetComponent(out StandOnGround stand) ? stand.Height : Ground.HeightAt(actor.position);
    }

    public static StandOnGround Ensure(GameObject actor) =>
        actor.TryGetComponent(out StandOnGround stand) ? stand : actor.AddComponent<StandOnGround>();

    // Jump to the floor (teleports, spawns)
    public void Snap() => settled = false;

    void OnEnable() {
        all.Add(this);
        settled = false;
        if (!hooked) {
            hooked = true;
            RenderPipelineManager.beginContextRendering += BeforeRender;
            RenderPipelineManager.endContextRendering += AfterRender;
        }
    }

    void OnDisable() {
        all.Remove(this);
    }

    void LateUpdate() {
        float target = HeightSource != null ? HeightSource(transform.position, settled ? height : Ground.HeightAt(transform.position)) : Ground.HeightAt(transform.position);
        if (!settled || Mathf.Abs(target - height) > 2.5f)
            height = target;
        else
            height = Mathf.MoveTowards(height, target, climbSpeed * Time.deltaTime);
        settled = true;
    }

    static void BeforeRender(ScriptableRenderContext context, List<Camera> cameras) {
        if (lifted)
            return;
        lifted = true;
        foreach (StandOnGround stand in all)
            stand.Shift(1f);
    }

    static void AfterRender(ScriptableRenderContext context, List<Camera> cameras) {
        if (!lifted)
            return;
        lifted = false;
        foreach (StandOnGround stand in all)
            stand.Shift(-1f);
    }

    float shifted;

    void Shift(float sign) {
        if (this == null)
            return;
        if (sign > 0f) {
            shifted = Height;
            if (Mathf.Abs(shifted) < 1e-4f) {
                shifted = 0f;
                return;
            }
            children.Clear();
            for (int i = 0; i < transform.childCount; i++)
                children.Add(transform.GetChild(i));
        }
        if (shifted == 0f)
            return;
        // Height is -Z
        var offset = new Vector3(0f, 0f, -shifted * sign);
        foreach (Transform child in children) {
            if (child != null)
                child.position += offset;
        }
        if (sign < 0f)
            shifted = 0f;
    }
}
