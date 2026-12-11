using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Floating damage numbers. Rapid hits on the same target merge into one rising number
// (so a streaming Pad reads as a running total instead of a wall of tiny numbers). The part of
// a hit that a Distortion added (DamageInfo.bonus) is a number of its own, light red, beside it.
public class DamageNumbers : MonoBehaviour
{
    [SerializeField] float lifetime = 0.8f;
    [SerializeField] float riseSpeed = 1.3f;
    [Tooltip("Hits closer together than this add onto the previous number")]
    [SerializeField] float mergeWindow = 0.15f;
    [Tooltip("A number stops accepting merges after this long")]
    [SerializeField] float maxMergeAge = 0.5f;
    [SerializeField] float fontSize = 5f;
    [SerializeField] float critFontSize = 7f;
    [SerializeField] float heightAboveTarget = 0.9f;

    class Popup
    {
        public TextMeshPro text;
        public Transform target;
        public Vector3 anchor;
        public float amount;
        public bool crit;
        public bool echo;
        public bool small;
        public Color? tint;
        public float age;
        public float sinceMerge;
        public bool active;
    }

    static DamageNumbers instance;

    readonly List<Popup> popups = new List<Popup>();
    readonly Dictionary<Transform, Popup> latestByTarget = new Dictionary<Transform, Popup>();
    readonly Dictionary<Transform, Popup> latestBonusByTarget = new Dictionary<Transform, Popup>();

    // Distortion's share of a hit
    public static readonly Color BonusColor = new Color(1f, 0.5f, 0.46f);
    Material outlineMaterial;

    public static DamageNumbers Instance {
        get {
            if (instance == null) {
                instance = FindObjectOfType<DamageNumbers>();
                if (instance == null)
                    instance = new GameObject("DamageNumbers").AddComponent<DamageNumbers>();
            }
            return instance;
        }
    }

    public int ActiveCount {
        get {
            int count = 0;
            foreach (var popup in popups) {
                if (popup.active) count++;
            }
            return count;
        }
    }

    // tint overrides the normal/crit colour, e.g. red for damage taken by the player
    public static void Show(DamageInfo info, Transform target, Color? tint = null) {
        if (HudVisibility.Hidden)
            return;
        if (info.bonus > 0.5f && tint == null) {
            // the added damage is its own number, a little to the side
            float bonus = Mathf.Min(info.bonus, info.amount);
            DamageInfo extra = info;
            extra.amount = bonus;
            extra.isCrit = false;
            info.amount -= bonus;
            if (info.amount >= 0.5f)
                Instance.Spawn(info, target, tint, Instance.latestByTarget, 0f);
            Instance.Spawn(extra, target, BonusColor, Instance.latestBonusByTarget, 0.55f);
            return;
        }
        Instance.Spawn(info, target, tint, Instance.latestByTarget, 0f);
    }

    void Awake() {
        // Popups are children of this object, so they all stand up facing the camera
        transform.rotation = View.UprightRotation;
        transform.localScale = View.UprightScale;
        if (instance != null && instance != this) {
            Destroy(gameObject);
            return;
        }
        instance = this;
        outlineMaterial = Resources.Load<Material>("Fonts & Materials/LiberationSans SDF - Outline");
    }

    void Spawn(DamageInfo info, Transform target, Color? tint, Dictionary<Transform, Popup> latestOf, float aside) {
        if (target != null && latestOf.TryGetValue(target, out Popup latest)
            && latest.active && latest.crit == info.isCrit && latest.tint == tint
            && latest.sinceMerge < mergeWindow && latest.age < maxMergeAge) {
            latest.amount += info.amount;
            latest.sinceMerge = 0f;
            Refresh(latest);
            return;
        }

        Popup popup = Take();
        popup.target = target;
        Vector3 basePosition = target != null ? target.position : (Vector3)info.point;
        basePosition.z = Ground.ZAt(basePosition);
        popup.anchor = basePosition + new Vector3(Random.Range(-0.3f, 0.3f), 0f, 0f) + View.ScreenUp(heightAboveTarget - aside * 0.5f)
                       + (Vector3)(View.ScreenRight2D * aside);
        popup.small = aside > 0f;
        popup.amount = info.amount;
        popup.crit = info.isCrit;
        popup.echo = info.isEcho;
        popup.tint = tint;
        popup.age = 0f;
        popup.sinceMerge = 0f;
        popup.active = true;
        popup.text.gameObject.SetActive(true);
        Refresh(popup);

        if (target != null)
            latestOf[target] = popup;
    }

    void Refresh(Popup popup) {
        int shown = Mathf.Max(1, Mathf.RoundToInt(popup.amount));
        popup.text.text = popup.crit ? shown + "!" : popup.small ? "+" + shown : shown.ToString();
        popup.text.fontSize = (popup.crit ? critFontSize : fontSize) * (popup.echo ? 0.75f : 1f) * (popup.small ? 0.85f : 1f);
        // Faceplate colours: pale brass, crits in bright LCD green
        popup.text.color = popup.tint ?? (popup.crit ? Faceplate.Le4 : Faceplate.Br6);
        // Restart the pop so merged hits still read as new impacts
        popup.text.transform.localScale = Vector3.one * 1.4f;
    }

    Popup Take() {
        foreach (var popup in popups) {
            if (!popup.active)
                return popup;
        }

        var go = new GameObject("DamageNumber");
        // Drawn at full resolution over the pixel world (see PixelView)
        go.layer = PixelView.OverlayLayer;
        go.transform.SetParent(transform, false);
        var text = go.AddComponent<TextMeshPro>();
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.sortingOrder = 100;
        if (outlineMaterial != null)
            text.fontSharedMaterial = outlineMaterial;

        var created = new Popup { text = text };
        popups.Add(created);
        return created;
    }

    void Update() {
        float dt = Time.deltaTime;
        foreach (var popup in popups) {
            if (!popup.active)
                continue;

            popup.age += dt;
            popup.sinceMerge += dt;
            float t = popup.age / lifetime;
            if (t >= 1f) {
                popup.active = false;
                popup.text.gameObject.SetActive(false);
                continue;
            }

            Transform tr = popup.text.transform;
            tr.position = popup.anchor + View.ScreenUp(riseSpeed * popup.age);
            tr.localScale = Vector3.Lerp(tr.localScale, Vector3.one, dt * 18f);

            Color color = popup.text.color;
            color.a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, t));
            popup.text.color = color;
        }
    }
}
