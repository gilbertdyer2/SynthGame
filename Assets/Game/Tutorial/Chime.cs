using UnityEngine;

// A hanging bell that rings when a note passes it (the tutorial): it swings, flashes and sounds
// its pitch through ToneBox. In the arcade bells are just something to play at; in the workshop
// three hang a Chorus fan apart and are tuned to a triad, so a split note rings a chord.
[RequireComponent(typeof(Damageable))]
public class Chime : MonoBehaviour
{
    CityKit kit;
    Transform pivot;
    MeshRenderer sprite;
    float swing, swingSpeed, lit;
    bool shownLit;

    public float Hz { get; set; } = 660f;
    public string Tag { get; private set; }
    public int Number { get; private set; }
    public float LastRung { get; private set; } = -100f;
    public int Rings { get; private set; }
    public Vector2 Ground => transform.position;
    public event System.Action<Chime> Rang;

    // `hangPoint`: where its top hangs from
    public static Chime Create(StretchWorld world, Transform parent, Vector3 hangPoint, string tag, int number) {
        var go = new GameObject("Chime " + tag + " " + number);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(hangPoint.x, hangPoint.y, 0f);
        go.AddComponent<Health>();
        var c = go.AddComponent<Chime>();
        c.kit = world.Kit;
        c.Tag = tag;
        c.Number = number;
        // the bell hangs from a pivot so it can swing about its top
        c.pivot = new GameObject("Pivot").transform;
        c.pivot.SetParent(go.transform, false);
        c.pivot.position = hangPoint;
        c.pivot.rotation = View.UprightRotation;
        c.sprite = KitProp.Create(world.Kit, "rk/chime", c.pivot, hangPoint, true);
        var trigger = go.AddComponent<CircleCollider2D>();
        trigger.radius = 0.36f;
        trigger.isTrigger = true;
        return c;
    }

    void OnEnable() => GetComponent<Damageable>().Hit += OnHit;
    void OnDisable() => GetComponent<Damageable>().Hit -= OnHit;

    void OnHit(DamageInfo info) => Ring(info.direction);

    public void Ring(Vector2 direction = default) {
        LastRung = Time.time;
        Rings++;
        lit = 0.22f;
        // pushed the way the note was going (as seen on screen)
        float push = direction.sqrMagnitude > 0.001f ? Mathf.Sign(View.ScreenX(direction) + 0.001f) : 1f;
        swingSpeed += push * 9f;
        ToneBox.Play(Hz, ToneBox.Bell);
        Fx.Ring(Ground, 0.7f, new Color(1f, 0.88f, 0.55f, 0.8f), 0.3f, 0.05f);
        Rang?.Invoke(this);
    }

    void Update() {
        // a damped pendulum
        float dt = Time.deltaTime;
        swingSpeed += (-swing * 60f - swingSpeed * 3.2f) * dt;
        swing = Mathf.Clamp(swing + swingSpeed * dt, -0.7f, 0.7f);
        if (Mathf.Abs(swing) > 0.0005f || Mathf.Abs(swingSpeed) > 0.0005f)
            pivot.rotation = View.UprightRotation * Quaternion.Euler(0f, 0f, swing * Mathf.Rad2Deg);
        lit -= dt;
        bool show = lit > 0f;
        if (show != shownLit) {
            shownLit = show;
            Vector3 top = pivot.position;
            KitProp.Show(sprite, kit, show ? "rk/chimeRung" : "rk/chime");
            sprite.transform.localPosition = new Vector3(0f, -sprite.transform.localScale.y, 0f);
        }
    }
}
