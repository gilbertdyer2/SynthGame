using UnityEngine;

// A rack module waiting on a plinth (the tutorial hands out its two effects this way): its card
// hovers and turns in a soft glow until the player takes it (TutorialDirector asks for the key),
// then it flies to the player and is gone.
public class ModulePickup : MonoBehaviour
{
    MeshRenderer card;
    Vector3 cardRest;
    float taken = -1f;
    Transform toward;

    public ModuleKind Kind { get; set; }
    public string Tag { get; private set; }
    public bool Taken => taken >= 0f;
    public Vector2 Ground => transform.position;
    // Where a prompt sits: over the card
    public Vector3 PromptPoint => cardRest + View.ScreenUp(0.55f);

    public static ModulePickup Create(StretchWorld world, Transform parent, Vector3 worldPoint, string tag) {
        var go = new GameObject("Module Pickup " + tag);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(worldPoint.x, worldPoint.y, 0f);
        var p = go.AddComponent<ModulePickup>();
        p.Tag = tag;
        KitProp.Create(world.Kit, "rk/plinth", go.transform, worldPoint);
        string sprite = world.Kit.SpriteIndex("rk/card" + char.ToUpperInvariant(tag[0]) + tag.Substring(1)) >= 0 ? "rk/card" + char.ToUpperInvariant(tag[0]) + tag.Substring(1) : "rk/cardChorus";
        p.cardRest = worldPoint + View.Up * 0.62f;
        p.card = KitProp.Create(world.Kit, sprite, go.transform, p.cardRest);
        p.card.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var body = go.AddComponent<CircleCollider2D>();
        body.radius = 0.28f;
        return p;
    }

    // The card leaves the plinth for whoever took it
    public void Take(Transform taker) {
        if (Taken) return;
        taken = 0f;
        toward = taker;
        Fx.Ring(Ground, 0.9f, new Color(0.56f, 0.93f, 0.78f, 0.8f), 0.35f, 0.06f);
    }

    void Update() {
        if (card == null)
            return;
        if (!Taken) {
            card.transform.position = cardRest + View.Up * (0.06f * Mathf.Sin(Time.time * 2.2f));
            return;
        }
        taken += Time.deltaTime;
        float u = Mathf.Clamp01(taken / 0.35f);
        Vector3 target = toward != null ? toward.position + View.Up * (StandOnGround.HeightOf(toward) + 0.7f) : cardRest;
        card.transform.position = Vector3.Lerp(cardRest, target, u * u) + View.Up * (Mathf.Sin(u * Mathf.PI) * 0.5f);
        if (u >= 1f) {
            Destroy(card.gameObject);
            card = null;
        }
    }
}
