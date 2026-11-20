using UnityEngine;

// Base of the actor rigs (the enemies' and the player's). An actor model is a set of rigid part meshes under one model
// root (see ActorDraw); the rig runs the model function twelve times a second ("on twos",
// as agreed for the enemy rework) and moves the parts to where it puts them, so poses step
// like pixel animation while the actor's position still moves smoothly. Subclasses hold the
// model and its pose curves; the enemy tells its rig what it is doing through plain fields.
// Also owns what belongs to the model as a whole: facing, the hit flash, the damage stage
// (parts hidden by a stage fall off as loose pieces) and coming apart on death.
public abstract class ActorRig : MonoBehaviour
{
    public const float FrameRate = 12f;

    [Tooltip("Parent of the parts; turned to face, and scaled by the enemy for squash")]
    [SerializeField] Transform model;
    [Tooltip("The parts, in the order the model function declares them")]
    [SerializeField] Transform[] parts = new Transform[0];
    [Tooltip("Per part: falls off as a loose piece when a damage stage hides it")]
    [SerializeField] bool[] drops = new bool[0];

    // Ground direction the model faces (applied on the next pose)
    [System.NonSerialized] public Vector2 Facing = Vector2.up;

    ActorDraw draw;
    Material shared;
    Material material;
    bool[] shown;
    int lastFrame = -1;
    float clock;
    bool dirty = true;
    bool warned;

    static Material sharedMaterial;

    // The actor material for models built at runtime (enemy shots); prefabs carry an asset
    public static Material SharedMaterial {
        get {
            if (sharedMaterial == null)
                sharedMaterial = new Material(Resources.Load<Shader>("SynthGame/CityActor")) { name = "City Actor (runtime)" };
            return sharedMaterial;
        }
    }

    public int Stage { get; private set; }
    public Transform ModelRoot => model;
    public int PartCount => parts.Length;

    // Time for looping motion, stepped at 12 fps
    protected float Now { get; private set; } = 0.3f;
    protected int FrameIndex => Mathf.FloorToInt(Now * FrameRate + 1e-3f);

    // A state time (seconds since an attack began, say) stepped the same way
    protected static float Step(float seconds) => Mathf.Floor(seconds * FrameRate + 1e-3f) / FrameRate;

    // The model: declare every part, at this pose. Runs both when building the prefab
    // (d.Building) and when posing.
    protected abstract void Model(ActorDraw d);

    // Runs the model function once to collect the part meshes at the rest pose (prefab builder)
    public void BuildModel(ActorDraw d) {
        d.Begin();
        Model(d);
    }

    // Called by the prefab builder
    public void Bind(Transform modelRoot, Transform[] partTransforms, bool[] partDrops) {
        model = modelRoot;
        parts = partTransforms;
        drops = partDrops;
    }

    protected virtual void Awake() {
        draw = new ActorDraw(false);
        shown = new bool[parts.Length];
        clock = Random.value * 10f;
        for (int i = 0; i < parts.Length; i++) {
            shown[i] = parts[i].gameObject.activeSelf;
            var renderer = parts[i].GetComponent<MeshRenderer>();
            if (renderer == null)
                continue;
            if (shared == null) {
                // One material per actor, so each can flash on its own
                shared = renderer.sharedMaterial;
                material = new Material(shared);
            }
            var materials = renderer.sharedMaterials;
            for (int k = 0; k < materials.Length; k++)
                materials[k] = material;
            renderer.sharedMaterials = materials;
        }
    }

    protected virtual void OnEnable() => CityLighting.ApplyFallback();

    protected virtual void OnDestroy() {
        if (material != null)
            Destroy(material);
    }

    void LateUpdate() {
        clock += Time.deltaTime;
        int frame = Mathf.FloorToInt(clock * FrameRate);
        if (frame == lastFrame && !dirty)
            return;
        lastFrame = frame;
        Now = frame / FrameRate;
        Apply();
    }

    // Pose now instead of on the next twelfth of a second (tests, or a pose that must not lag)
    public void Refresh() {
        Now = Mathf.Floor(clock * FrameRate) / FrameRate;
        Apply();
    }

    void Apply() {
        dirty = false;
        if (draw == null || model == null)
            return;
        draw.Begin();
        Model(draw);
        if (draw.Count != parts.Length) {
            if (!warned)
                Debug.LogError(name + ": the model declared " + draw.Count + " parts but the prefab has " + parts.Length + "; rebuild the enemy prefabs", this);
            warned = true;
            return;
        }
        if (Facing.sqrMagnitude > 1e-6f)
            model.localRotation = View.ModelRotation * Quaternion.Euler(0f, Mathf.Atan2(Facing.x, Facing.y) * Mathf.Rad2Deg, 0f);
        for (int i = 0; i < parts.Length; i++) {
            Transform part = parts[i];
            bool visible = draw.Shown(i);
            if (visible != shown[i]) {
                if (!visible && drops[i])
                    Drop(i, 2.6f);
                shown[i] = visible;
                part.gameObject.SetActive(visible);
            }
            if (!visible)
                continue;
            draw.Pose(i, out Vector3 position, out Quaternion rotation, out Vector3 scale);
            part.localPosition = position;
            part.localRotation = rotation;
            part.localScale = scale;
        }
    }

    // Poses a model that isn't running (edit-mode screenshots, tools): facing, damage stage
    public void PoseInEditor(Vector2 facing, int stage) {
        draw ??= new ActorDraw(false);
        if (shown == null) {
            shown = new bool[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                shown[i] = parts[i].gameObject.activeSelf;
        }
        Facing = facing;
        Stage = stage;
        Apply();
    }

    // Damage stage 0..2: parts the model hides at that stage come off
    public void SetStage(int stage) {
        if (stage == Stage)
            return;
        Stage = stage;
        dirty = true;
    }

    public void SetFlash(bool on) {
        if (material != null)
            material.SetFloat("_Flash", on ? 1f : 0f);
    }

    // A fading flat-colour copy of the model as it stands now (dash afterimages)
    public void Ghost(Color tint, float lifetime) {
        if (Application.isPlaying)
            ActorGhost.Spawn(parts, tint, lifetime);
    }

    // Death: every part that is still on flies off as a loose piece
    public void Scatter() {
        for (int i = 0; i < parts.Length; i++) {
            if (shown != null && shown[i])
                Drop(i, 1.3f);
        }
    }

    void Drop(int index, float life) {
        var filter = parts[index].GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null || shared == null || !Application.isPlaying)
            return;
        ActorDebris.Spawn(filter.sharedMesh, shared, parts[index], transform.position, life);
    }
}
