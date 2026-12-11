using UnityEngine;

// Something a note can break (the tutorial's bookcases, crates, pots): it counts attacks, not
// damage, shows a more damaged sprite as they add up and falls into a heap at the last one.
// The three bookcases stand a Chorus fan apart, so a split note wears all three down at once.
[RequireComponent(typeof(Damageable))]
public class Breakable : MonoBehaviour
{
    CityKit kit;
    MeshRenderer sprite;
    Collider2D body;
    string[] stages;
    string heap;
    int hitsToBreak;
    Vector3 restPosition;
    float shake;
    Color chips;

    public int HitsTaken { get; private set; }
    public int HitsToBreak => hitsToBreak;
    public bool Broken { get; private set; }
    public int Stage => Broken ? stages.Length : Mathf.Min(stages.Length - 1, HitsTaken * stages.Length / Mathf.Max(1, hitsToBreak));
    public string Tag { get; private set; }
    public Vector2 Ground => transform.position;
    public event System.Action<Breakable> Struck, Broke;

    // `stages`: kit sprites from whole to nearly gone; `heap`: what is left ("" = nothing).
    // `size`: its footprint on the ground (world axes), which stops notes and feet until it breaks.
    public static Breakable Create(StretchWorld world, Transform parent, Vector3 worldPoint, string[] stages, string heap, int hits, Vector2 size, string tag, Color chips) {
        var go = new GameObject("Breakable " + stages[0]);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(worldPoint.x, worldPoint.y, 0f);
        go.AddComponent<Health>();
        var b = go.AddComponent<Breakable>();
        b.kit = world.Kit;
        b.stages = stages;
        b.heap = heap;
        b.hitsToBreak = hits;
        b.Tag = tag;
        b.chips = chips;
        b.sprite = KitProp.Create(world.Kit, stages[0], go.transform, worldPoint);
        b.restPosition = b.sprite.transform.position;
        var box = go.AddComponent<BoxCollider2D>();
        box.size = size;
        b.body = box;
        return b;
    }

    void OnEnable() => GetComponent<Damageable>().Hit += OnHit;
    void OnDisable() => GetComponent<Damageable>().Hit -= OnHit;

    void OnHit(DamageInfo info) {
        if (Broken)
            return;
        HitsTaken++;
        shake = 0.16f;
        Vector2 at = (Vector2)transform.position;
        if (HitsTaken >= hitsToBreak) {
            Broken = true;
            body.enabled = false;
            if (string.IsNullOrEmpty(heap)) sprite.enabled = false;
            else KitProp.Show(sprite, kit, heap);
            sprite.transform.position = restPosition;
            Fx.Burst(at, chips, 14, 4.2f, 0.2f, 0.55f);
            Fx.Burst(at, new Color(0.93f, 0.9f, 0.8f), 8, 3f, 0.12f, 0.7f);
            Fx.Ring(at, 1.1f, new Color(chips.r, chips.g, chips.b, 0.7f), 0.3f, 0.08f);
            FollowCamera.Shake(0.07f, 0.18f);
            Broke?.Invoke(this);
            return;
        }
        KitProp.Show(sprite, kit, stages[Stage]);
        Fx.Burst(info.point.sqrMagnitude > 0f ? info.point : at, chips, 4, 2.6f, 0.12f, 0.35f);
        Struck?.Invoke(this);
    }

    // Debug / tests: one attack
    public void Strike() => GetComponent<Damageable>().TakeHit(new DamageInfo { amount = 1f, point = transform.position });

    void Update() {
        if (shake <= 0f)
            return;
        shake -= Time.deltaTime;
        float k = Mathf.Max(0f, shake) / 0.16f;
        Vector2 side = View.ScreenRight2D * (Mathf.Sin(Time.time * 85f) * 0.045f * k);
        sprite.transform.position = restPosition + (Vector3)side;
    }
}
