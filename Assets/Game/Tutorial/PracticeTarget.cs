using UnityEngine;

// A practice target on a post (the tutorial's rehearsal room): takes any hit, shows its numbers
// and never breaks. Three stand a Chorus fan apart, so what the order of two effects does to
// each copy of a note can be read straight off them.
[RequireComponent(typeof(Damageable))]
public class PracticeTarget : MonoBehaviour
{
    CityKit kit;
    MeshRenderer sprite;
    Vector3 restPosition;
    float lit, wobble;
    bool shownLit;

    public int Hits { get; private set; }
    public float LastAmount { get; private set; }
    public float LastBonus { get; private set; }
    public bool LastCrit { get; private set; }
    public Vector2 Ground => transform.position;
    public event System.Action<PracticeTarget, DamageInfo> Struck;

    public static PracticeTarget Create(StretchWorld world, Transform parent, Vector3 worldPoint) {
        var go = new GameObject("Practice Target");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(worldPoint.x, worldPoint.y, 0f);
        go.AddComponent<Health>();
        var t = go.AddComponent<PracticeTarget>();
        t.kit = world.Kit;
        t.sprite = KitProp.Create(world.Kit, "rk/target", go.transform, worldPoint);
        t.restPosition = t.sprite.transform.position;
        var body = go.AddComponent<CircleCollider2D>();
        body.radius = 0.3f;
        return t;
    }

    void OnEnable() => GetComponent<Damageable>().Hit += OnHit;
    void OnDisable() => GetComponent<Damageable>().Hit -= OnHit;

    void OnHit(DamageInfo info) {
        Hits++;
        LastAmount = info.amount;
        LastBonus = info.bonus;
        LastCrit = info.isCrit;
        lit = 0.14f;
        wobble = 0.2f;
        DamageNumbers.Show(info, transform);
        Struck?.Invoke(this, info);
    }

    void Update() {
        float dt = Time.deltaTime;
        lit -= dt;
        bool show = lit > 0f;
        if (show != shownLit) {
            shownLit = show;
            KitProp.Show(sprite, kit, show ? "rk/targetHit" : "rk/target");
        }
        if (wobble > 0f) {
            wobble -= dt;
            float k = Mathf.Max(0f, wobble) / 0.2f;
            sprite.transform.position = restPosition + (Vector3)(View.ScreenRight2D * (Mathf.Sin(Time.time * 60f) * 0.04f * k));
        }
    }
}
