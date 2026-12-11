using TMPro;
using UnityEngine;

// Practice target: never dies, flashes on hit, shows damage numbers and tracks DPS for
// the current combo (a run of hits with no gap longer than comboResetTime).
[RequireComponent(typeof(Damageable))]
public class TrainingDummy : MonoBehaviour
{
    [SerializeField] SpriteRenderer body;
    [SerializeField] TextMeshPro readout;
    [SerializeField] float comboResetTime = 2.5f;
    [SerializeField] Color flashColor = Color.white;
    [SerializeField] float flashTime = 0.08f;

    Damageable damageable;
    Health health;
    Color baseColor;
    Vector3 baseScale;
    float flashTimer;
    float squash;

    float comboStart;
    float lastHitTime = float.NegativeInfinity;
    float firstHitDamage;

    public bool InCombo { get; private set; }
    public float ComboDamage { get; private set; }
    public int ComboHits { get; private set; }
    public float LastComboDps { get; private set; }

    // Damage after the first hit divided by the time between first and last hit, so slow
    // and fast weapons are measured fairly
    public float ComboDps {
        get {
            float elapsed = lastHitTime - comboStart;
            if (ComboHits < 2 || elapsed < 0.2f)
                return 0f;
            return (ComboDamage - firstHitDamage) / elapsed;
        }
    }

    void Awake() {
        damageable = GetComponent<Damageable>();
        health = GetComponent<Health>();
        if (body == null)
            body = GetComponentInChildren<SpriteRenderer>();
        if (body != null)
            baseColor = body.color;
        baseScale = SquashTarget.localScale;

        // A training dummy never dies
        health.onHealthZero.AddListener(health.ResetHealth);
    }

    // Squash the body sprite only, so the readout text stays readable
    Transform SquashTarget => body != null ? body.transform : transform;

    void OnEnable() {
        damageable.Hit += OnHit;
    }

    void OnDisable() {
        damageable.Hit -= OnHit;
    }

    // For dummies built at runtime (workbenches)
    public void SetReadout(TextMeshPro label) {
        readout = label;
    }

    public void ResetStats() {
        InCombo = false;
        ComboDamage = 0f;
        ComboHits = 0;
        LastComboDps = 0f;
        health.ResetHealth();
    }

    void OnHit(DamageInfo info) {
        DamageNumbers.Show(info, transform);

        if (!InCombo) {
            InCombo = true;
            comboStart = Time.time;
            ComboDamage = 0f;
            ComboHits = 0;
            firstHitDamage = info.amount;
        }
        ComboDamage += info.amount;
        ComboHits++;
        lastHitTime = Time.time;

        flashTimer = flashTime;
        squash = Mathf.Min(squash + (info.isCrit ? 0.25f : 0.12f), 0.35f);
    }

    void Update() {
        if (InCombo && Time.time - lastHitTime > comboResetTime) {
            LastComboDps = ComboDps;
            InCombo = false;
            health.ResetHealth();
        }

        if (body != null) {
            flashTimer -= Time.deltaTime;
            body.color = flashTimer > 0f ? flashColor : baseColor;
        }
        squash = Mathf.MoveTowards(squash, 0f, Time.deltaTime * 2.5f);
        SquashTarget.localScale = new Vector3(baseScale.x * (1f + squash), baseScale.y * (1f - squash * 0.6f), baseScale.z);

        if (readout != null)
            readout.text = ReadoutText();
    }

    string ReadoutText() {
        if (InCombo) {
            float dps = ComboDps;
            return (dps > 0f ? dps.ToString("0") : "--") + " DPS\n" + ComboDamage.ToString("0") + " dmg | " + ComboHits + " hits";
        }
        if (LastComboDps > 0f)
            return "last: " + LastComboDps.ToString("0") + " DPS";
        return "";
    }
}
