using TMPro;
using UnityEngine;

// A prompt floating over something in the world (the tutorial): a small brass faceplate in the
// HUD's look (Faceplate's palette: brass plate, dark rim, a lit top edge, two screws) with the
// key in an LCD window ("E", "LMB", "SPACE") and a few engraved words under it; without a key it
// is a nameplate (a sign's text). Drawn on the overlay layer at full resolution like the damage
// numbers. It fades in over a point, bobs a little, and fades out when hidden.
public class KeyPrompt : MonoBehaviour
{
    TextMeshPro key, label;
    SpriteRenderer rim, plate, shine, lcd, lcdRim, screwA, screwB;
    float shown;
    bool want;
    Vector3 anchor;
    Transform follow;
    Vector3 followOffset;
    string keyShown = null, wordShown = null;

    public bool Visible => want;
    public string Key => keyShown ?? "";
    public string Words => wordShown ?? "";

    public static KeyPrompt Create(Transform parent) {
        var go = new GameObject("Key Prompt");
        go.transform.SetParent(parent, false);
        go.layer = PixelView.OverlayLayer;
        go.transform.rotation = View.UprightRotation;
        go.transform.localScale = View.UprightScale;
        var p = go.AddComponent<KeyPrompt>();
        p.rim = Layer(go.transform, "Rim", Faceplate.Br0, 94);
        p.plate = Layer(go.transform, "Plate", Faceplate.Br2, 95);
        p.shine = Layer(go.transform, "Shine", Faceplate.Br4, 96);
        p.lcdRim = Layer(go.transform, "Lcd Rim", Faceplate.Br0, 96);
        p.lcd = Layer(go.transform, "Lcd", Faceplate.Mo0, 97);
        p.screwA = Layer(go.transform, "Screw", Faceplate.Br0, 97);
        p.screwB = Layer(go.transform, "Screw", Faceplate.Br0, 97);
        p.key = Text(go.transform, 4f, Faceplate.Le3, 98);
        p.label = Text(go.transform, 2.9f, Faceplate.Br6, 98);
        p.Apply(0f);
        return p;
    }

    static SpriteRenderer Layer(Transform parent, string name, Color colour, int order) {
        SpriteRenderer r = RuntimeArt.CreateSprite(name, RuntimeArt.Square, colour, Vector2.one, order, parent);
        r.gameObject.layer = PixelView.OverlayLayer;
        return r;
    }

    static TextMeshPro Text(Transform parent, float size, Color colour, int order) {
        var go = new GameObject("Text");
        go.layer = PixelView.OverlayLayer;
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshPro>();
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.fontSize = size;
        text.fontStyle = FontStyles.Bold;
        text.color = colour;
        text.sortingOrder = order;
        return text;
    }

    // Shows `keyName` (with `words` under it) over a world point, or over something that moves
    public void Show(Vector3 world, string keyName, string words = "") {
        follow = null;
        anchor = world;
        Set(keyName, words);
    }

    public void Show(Transform target, Vector3 offset, string keyName, string words = "") {
        follow = target;
        followOffset = offset;
        Set(keyName, words);
    }

    // A nameplate: words only
    public void ShowText(Vector3 world, string words) => Show(world, "", words);

    void Set(string keyName, string words) {
        want = true;
        if (keyName == keyShown && words == wordShown)
            return;
        keyShown = keyName;
        wordShown = words;
        key.text = keyName;
        label.text = words;
        bool hasKey = keyName.Length > 0, hasWords = words.Length > 0;
        label.fontSize = hasKey ? 2.9f : 3.4f;
        float keyW = hasKey ? Mathf.Max(0.5f, key.GetPreferredValues(keyName).x + 0.3f) : 0f;
        float wordW = hasWords ? label.GetPreferredValues(words).x : 0f;
        const float keyH = 0.5f, wordH = 0.42f, pad = 0.14f;
        float w = Mathf.Max(keyW, wordW) + pad * 2f + (hasKey ? 0f : 0.36f);
        float h = pad * 2f + (hasKey ? keyH : 0f) + (hasWords ? wordH : 0f) + (hasKey && hasWords ? 0.06f : 0f);
        float top = h * 0.5f - pad;
        Place(rim, 0f, 0f, w + 0.1f, h + 0.1f);
        Place(plate, 0f, 0f, w, h);
        Place(shine, 0f, h * 0.5f - 0.035f, w, 0.07f);
        float keyY = top - keyH * 0.5f;
        Place(lcdRim, 0f, keyY, keyW + 0.08f, keyH + 0.08f);
        Place(lcd, 0f, keyY, keyW, keyH);
        key.transform.localPosition = new Vector3(0f, keyY, 0f);
        float wordY = hasKey ? keyY - keyH * 0.5f - 0.06f - wordH * 0.5f : 0f;
        label.transform.localPosition = new Vector3(0f, wordY, 0f);
        // screws: on a nameplate at the two ends, otherwise tucked in the top corners
        float sx = w * 0.5f - 0.13f, sy = hasKey ? h * 0.5f - 0.13f : 0f;
        Place(screwA, -sx, sy, 0.08f, 0.08f);
        Place(screwB, sx, sy, 0.08f, 0.08f);
        lcd.gameObject.SetActive(hasKey);
        lcdRim.gameObject.SetActive(hasKey);
        screwA.gameObject.SetActive(!hasKey || w > keyW + 0.7f);
        screwB.gameObject.SetActive(!hasKey || w > keyW + 0.7f);
    }

    static void Place(SpriteRenderer r, float x, float y, float w, float h) {
        r.transform.localPosition = new Vector3(x, y, 0f);
        r.transform.localScale = new Vector3(w, h, 1f);
    }

    public void Hide() => want = false;

    void LateUpdate() {
        shown = Mathf.MoveTowards(shown, want && !HudVisibility.Hidden ? 1f : 0f, Time.unscaledDeltaTime * 5f);
        if (follow != null)
            anchor = follow.position + View.Up * StandOnGround.HeightOf(follow) + followOffset;
        transform.position = anchor + View.ScreenUp(0.04f * Mathf.Sin(Time.unscaledTime * 2.6f) - 0.12f * (1f - shown));
        Apply(shown);
    }

    void Apply(float a) {
        bool on = a > 0.01f;
        foreach (SpriteRenderer r in new[] { rim, plate, shine, lcd, lcdRim, screwA, screwB }) {
            r.enabled = on;
            if (!on) continue;
            Color c = r.color;
            c.a = a;
            r.color = c;
        }
        key.enabled = label.enabled = on;
        if (!on) return;
        Color k = key.color; k.a = a; key.color = k;
        Color l = label.color; l.a = a; label.color = l;
    }
}
