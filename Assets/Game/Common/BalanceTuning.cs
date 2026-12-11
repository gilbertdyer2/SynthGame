using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEngine;

// One balance number the F3 menu can change: a serialized field of the player, of an enemy
// class (or its Health) or of the weapon's SynthTuning, with the slider's range. Its default
// is whatever the prefab, scene or asset had, read the first time an instance is seen.
public class BalanceField
{
    public string owner, field, label, group, tip;
    public float min, max;
    public bool whole;
    // Max health lives on the Health component, not on the class itself
    public bool health;
    // For values that aren't a plain field of the owner (an envelope shape inside the tuning)
    public Func<object, float> get;
    public Action<object, float> set;
    public bool hasDefault;
    public float defaultValue;

    public string Id => owner + "." + (health ? "hp" : field);
}

// One tab: the player, one kind of enemy, or part of the weapon tuning, and the type its fields are on
public class BalanceOwner
{
    public string key, title;
    public Type type;
    public BalanceField[] fields;
}

// Balance overrides for iterating on difficulty while playing (BalanceMenu, F3). The table
// below names the tunable fields; an override replaces a field's value on the player and the
// weapon's tuning at start and on every enemy as it spawns (and on what is alive when it changes). Overrides are saved
// in PlayerPrefs, so they carry over between play sessions and editor restarts; the prefabs
// and code defaults are never touched. When numbers are settled, Export() lists them so they
// can be made the real defaults (EnemyPrefabBuilder, the classes' serialized defaults).
public static class BalanceTuning
{
    public const string DefaultPrefsKey = "SynthGame.Balance";

    // Tests switch this off so saved overrides never change what they measure
    public static bool UseSaved = true;
    public static string PrefsKey = DefaultPrefsKey;

    [Serializable]
    class Entry
    {
        public string id;
        public float value;
    }

    [Serializable]
    class Saved
    {
        public List<Entry> entries = new List<Entry>();
    }

    static BalanceOwner[] owners;
    static Dictionary<string, float> overrides;
    static readonly Dictionary<string, FieldInfo> infos = new Dictionary<string, FieldInfo>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() {
        UseSaved = true;
        PrefsKey = DefaultPrefsKey;
        overrides = null;
        owners = null;
    }

    public static IReadOnlyList<BalanceOwner> Owners => owners ??= BuildTable();

    public static BalanceOwner Owner(string key) {
        foreach (var owner in Owners) {
            if (owner.key == key)
                return owner;
        }
        return null;
    }

    public static BalanceField Field(string ownerKey, string field) {
        BalanceOwner owner = Owner(ownerKey);
        if (owner == null)
            return null;
        foreach (var f in owner.fields) {
            if (f.field == field)
                return f;
        }
        return null;
    }

    // The tabs whose fields live on this object (the weapon tuning has two)
    static IEnumerable<BalanceOwner> OwnersOf(UnityEngine.Object target) {
        if (target == null)
            yield break;
        Type type = target.GetType();
        foreach (var owner in Owners) {
            if (owner.type == type)
                yield return owner;
        }
    }

    // ---------------------------------------------------------------- applying

    // Called from Awake by the player, every enemy and the weapon (with its tuning): notes the
    // defaults, then applies overrides
    public static void Apply(UnityEngine.Object target) {
        foreach (var owner in OwnersOf(target)) {
            Learn(owner, target);
            foreach (var f in owner.fields) {
                if (Overrides.TryGetValue(f.Id, out float value))
                    Write(f, target, value);
            }
        }
    }

    // Reads the defaults off an instance or a prefab without changing it
    public static void LearnDefaults(UnityEngine.Object target) {
        foreach (var owner in OwnersOf(target))
            Learn(owner, target);
    }

    static void Learn(BalanceOwner owner, UnityEngine.Object target) {
        foreach (var f in owner.fields) {
            if (!f.hasDefault && Read(f, target, out float value)) {
                f.defaultValue = value;
                f.hasDefault = true;
            }
        }
    }

    static bool Read(BalanceField f, UnityEngine.Object target, out float value) {
        value = 0f;
        if (f.get != null) {
            value = f.get(target);
            return true;
        }
        if (f.health) {
            var health = target is Component c ? c.GetComponent<Health>() : null;
            if (health == null)
                return false;
            value = health.Max;
            return true;
        }
        FieldInfo info = Info(f, target.GetType());
        if (info == null)
            return false;
        value = Convert.ToSingle(info.GetValue(target), CultureInfo.InvariantCulture);
        return true;
    }

    static void Write(BalanceField f, UnityEngine.Object target, float value) {
        if (f.set != null) {
            f.set(target, value);
            return;
        }
        if (f.health) {
            var health = target is Component c ? c.GetComponent<Health>() : null;
            if (health != null)
                health.SetMax(value);
            return;
        }
        FieldInfo info = Info(f, target.GetType());
        if (info == null)
            return;
        if (info.FieldType == typeof(int))
            info.SetValue(target, Mathf.RoundToInt(value));
        else
            info.SetValue(target, value);
    }

    // Serialized fields are private, some on a base class
    public static FieldInfo Info(BalanceField f, Type type) {
        if (infos.TryGetValue(f.Id, out FieldInfo info))
            return info;
        for (Type t = type; t != null && info == null; t = t.BaseType)
            info = t.GetField(f.field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
        infos[f.Id] = info;
        return info;
    }

    // The player, the weapons' tunings and the enemies of this kind that are alive now
    static void ForEachLive(BalanceOwner owner, Action<UnityEngine.Object> action) {
        if (owner.type == typeof(SynthTuning)) {
            // The weapon works from stats derived from its tuning: rebuild them
            foreach (var weapon in UnityEngine.Object.FindObjectsOfType<EnvelopeWeapon>()) {
                action(weapon.Tuning);
                weapon.RackChanged();
            }
            return;
        }
        if (owner.type == typeof(PlayerController)) {
            if (PlayerController.Instance != null)
                action(PlayerController.Instance);
            return;
        }
        foreach (var enemy in Enemy.Active) {
            if (enemy != null && enemy.GetType() == owner.type)
                action(enemy);
        }
    }

    // ---------------------------------------------------------------- values

    public static float Value(BalanceField f) => Overrides.TryGetValue(f.Id, out float value) ? value : f.defaultValue;

    public static bool IsChanged(BalanceField f) => Overrides.ContainsKey(f.Id);

    public static int ChangedCount(BalanceOwner owner) {
        int count = 0;
        foreach (var f in owner.fields) {
            if (IsChanged(f))
                count++;
        }
        return count;
    }

    public static void Set(BalanceField f, float value) {
        value = f.whole ? Mathf.Round(value) : value;
        if (f.hasDefault && Mathf.Approximately(value, f.defaultValue))
            Overrides.Remove(f.Id);
        else
            Overrides[f.Id] = value;
        ForEachLive(Owner(f.owner), target => Write(f, target, value));
        Store();
    }

    public static void Reset(BalanceField f) {
        if (!Overrides.Remove(f.Id))
            return;
        if (f.hasDefault)
            ForEachLive(Owner(f.owner), target => Write(f, target, f.defaultValue));
        Store();
    }

    public static void Reset(BalanceOwner owner) {
        foreach (var f in owner.fields)
            Reset(f);
    }

    public static void ResetAll() {
        foreach (var owner in Owners)
            Reset(owner);
    }

    // The changed values as text, for turning them into the real defaults
    public static string Export() {
        var text = new StringBuilder();
        foreach (var owner in Owners) {
            foreach (var f in owner.fields) {
                if (!IsChanged(f))
                    continue;
                text.Append(owner.key).Append('.').Append(f.health ? "maxHp" : f.field).Append(" = ").Append(Format(Value(f)));
                if (f.hasDefault)
                    text.Append("   (was ").Append(Format(f.defaultValue)).Append(')');
                text.Append('\n');
            }
        }
        return text.Length > 0 ? text.ToString() : "No balance values changed\n";
    }

    public static string Format(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    // ---------------------------------------------------------------- saving

    static Dictionary<string, float> Overrides {
        get {
            if (overrides != null)
                return overrides;
            overrides = new Dictionary<string, float>();
            string json = UseSaved ? PlayerPrefs.GetString(PrefsKey, "") : "";
            if (!string.IsNullOrEmpty(json)) {
                var saved = JsonUtility.FromJson<Saved>(json);
                if (saved != null && saved.entries != null) {
                    foreach (var entry in saved.entries)
                        overrides[entry.id] = entry.value;
                }
            }
            return overrides;
        }
    }

    // Forgets what is in memory, so the next read comes from PlayerPrefs again (tests)
    public static void Reload() => overrides = null;

    static void Store() {
        if (!UseSaved)
            return;
        var saved = new Saved();
        foreach (var pair in Overrides)
            saved.entries.Add(new Entry { id = pair.Key, value = pair.Value });
        PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(saved));
    }

    public static void Flush() {
        if (UseSaved)
            PlayerPrefs.Save();
    }

    // ---------------------------------------------------------------- the table

    static string group;

    static BalanceField F(string field, string label, float min, float max, string tip = "", bool whole = false) {
        return new BalanceField { field = field, label = label, min = min, max = max, tip = tip, whole = whole, group = group };
    }

    static BalanceField Hp(float min, float max) {
        return new BalanceField { field = "maxHp", health = true, label = "Max HP", min = min, max = max, whole = true, group = group, tip = "Enemies alive keep their health fraction" };
    }

    // A number of one envelope shape inside the tuning
    static BalanceField Shape(EnvelopeShapeKind kind, string member, string label, float min, float max, string tip = "") {
        FieldInfo info = typeof(EnvelopeShapeDef).GetField(member);
        BalanceField f = F(kind + "." + member, label, min, max, tip);
        f.get = tuning => {
            float value = Convert.ToSingle(info.GetValue(((SynthTuning)tuning).GetShape(kind)), CultureInfo.InvariantCulture);
            // A time scale saved before the field existed reads as 0
            return member == "timeScale" && value <= 0f ? 1f : value;
        };
        f.set = (tuning, value) => info.SetValue(((SynthTuning)tuning).GetShape(kind), value);
        return f;
    }

    const string SlowerTip = "Higher = slower attack speed: stretches attack, decay and release. Damage per note stays";

    static BalanceField G(string name, BalanceField f) {
        group = name;
        f.group = name;
        return f;
    }

    static BalanceOwner Make(string key, string title, Type type, params BalanceField[] fields) {
        foreach (var f in fields)
            f.owner = key;
        return new BalanceOwner { key = key, title = title, type = type, fields = fields };
    }

    // "React" fields are the warning the player gets; "frequency" fields the gaps between attacks
    static BalanceOwner[] BuildTable() {
        return new[] {
            Make("Player", "Player", typeof(PlayerController),
                G("Body", Hp(20f, 400f)),
                F("moveSpeed", "Move speed", 2f, 12f, "m/s"),
                F("acceleration", "Acceleration", 10f, 200f),
                F("deceleration", "Deceleration", 10f, 200f),
                F("hurtInvulnerability", "Hurt i-frames", 0f, 2f, "Seconds safe after taking a hit"),
                G("Dash", F("dashCharges", "Charges", 1f, 6f, "Dashes held in reserve", whole: true)),
                F("dashRecharge", "Recharge / charge", 0.1f, 5f, "Seconds to refill one charge; they refill one after another"),
                F("dashGap", "Gap between dashes", 0f, 1f, "Seconds after a dash ends before the next can start"),
                F("dashDistance", "Distance", 1f, 10f, "m"),
                F("dashDuration", "Duration", 0.05f, 0.6f, "Seconds; the whole dash is invulnerable"),
                F("dashGrace", "Grace i-frames", 0f, 0.5f, "Seconds still safe after the dash ends"),
                F("dashBuffer", "Input buffer", 0f, 0.4f, "A press this early still dashes")),

            Make("Synth", "Synth", typeof(SynthTuning),
                G("All shapes", F("noteLengthScale", "Note length x", 0.25f, 4f, SlowerTip + " (the Pad stream thins to match)")),
                F("damageScale", "Damage x", 0.1f, 3f, "Every note, and everything the rack makes from it"),
                G("Pluck", Shape(EnvelopeShapeKind.Pluck, "timeScale", "Note length x", 0.25f, 4f, SlowerTip)),
                Shape(EnvelopeShapeKind.Pluck, "burstDamage", "Burst damage", 1f, 60f, "At the default note length; longer notes hit harder"),
                G("Pad", Shape(EnvelopeShapeKind.Pad, "timeScale", "Note length x", 0.25f, 4f, SlowerTip + ", and the stream thins to match")),
                Shape(EnvelopeShapeKind.Pad, "streamDamagePerSecond", "Stream damage / s", 5f, 200f, "At full level"),
                Shape(EnvelopeShapeKind.Pad, "streamRate", "Stream shots / s", 2f, 30f, "Same damage per second, in more or fewer notes"),
                G("Swell", Shape(EnvelopeShapeKind.Swell, "timeScale", "Note length x", 0.25f, 4f, "Higher = longer charge and reload. Damage per shot stays")),
                Shape(EnvelopeShapeKind.Swell, "releaseShotDamage", "Full-charge damage", 5f, 200f),
                Shape(EnvelopeShapeKind.Swell, "releaseShotMinCharge", "Min charge to fire", 0f, 1f),
                G("Tone", F("harshDamageBonus", "Harsh damage bonus", 0f, 1.5f, "Extra damage at harshness 1")),
                F("harshRangePenalty", "Harsh range penalty", 0f, 0.9f, "Range lost at harshness 1"),
                F("pureCritChance", "Pure crit chance", 0f, 1f, "At harshness 0, fading to none at 1"),
                F("critMultiplier", "Crit multiplier", 1f, 5f),
                G("Notes", F("baseRange", "Range", 3f, 20f, "m")),
                F("projectileSpeed", "Speed", 4f, 40f, "m/s")),

            Make("Effects", "Effects", typeof(SynthTuning),
                G("Delay", F("delayDamageScale", "Echo damage x", 0f, 3f)),
                F("delayMaxRepeats", "Most echoes", 1f, 10f, whole: true),
                G("Reverb", F("reverbPoolEfficiency", "Pool damage x", 0f, 4f, "Of the damage moved into the pool, if enemies stay in it")),
                F("reverbPoolSecondsPerMetre", "Pool seconds / m", 0.2f, 3f, "How long a pool lasts for its size"),
                G("Distortion", F("distortionFlatDamage", "Flat damage / drive", 0f, 6f, "Signal Stages: added to every hit per point of drive")),
                F("distortionHarshness", "Harshness added", 0f, 1f, "Harsh notes hit harder and reach less"),
                G("Chorus", F("chorusVoiceShare", "Extra voice share", 0f, 1.5f, "Strength each extra voice adds, as a share of the dry note")),
                F("chorusHarshness", "Harshness added", 0f, 1f),
                G("Filter", F("filterResonanceCrit", "Resonance crit", 0f, 0.6f, "Crit chance added at full resonance")),
                F("filterMaxPierce", "Closed pierce", 0f, 6f, "Signal Stages: extra targets a fully closed filter pierces", whole: true),
                G("Arpeggiator", F("arpDamageScale", "Note damage x", 0f, 3f, "Signal Stages")),
                G("Decay", F("decayDamageScale", "Damage over time x", 0f, 3f, "Signal Stages")),
                G("Rack", F("clipDamage", "Clipping damage x", 1f, 3f, "Signal Stages: a rack driven past 0 dB hits this much harder")),
                F("subLevel", "Sub-oscillator level", 0f, 1.5f, "Strength of the sub shot under each note")),

            Make("Grunt", "Cornet", typeof(GruntEnemy),
                G("Body", Hp(5f, 200f)),
                F("moveSpeed", "Move speed", 0.5f, 10f),
                F("acceleration", "Acceleration", 5f, 100f),
                G("Frequency", F("attackCooldownMin", "Attack cooldown min", 0.1f, 6f, "Seconds between jabs")),
                F("attackCooldownMax", "Attack cooldown max", 0.1f, 6f),
                F("holdMin", "Hold-off min", 0f, 8f, "Circles at a distance this long before coming in"),
                F("holdMax", "Hold-off max", 0f, 8f),
                G("Jab", F("windupTime", "React: wind-up", 0.05f, 1.5f, "Rear-up before the kick")),
                F("damage", "Damage", 0f, 50f),
                F("closeSpeed", "Close-in speed", 1f, 12f),
                F("attackRange", "Attack range", 0.5f, 3f),
                F("swingRadius", "Swing radius", 0.3f, 3f),
                F("swingAngle", "Swing angle", 20f, 180f),
                F("lungeSpeed", "Lunge speed", 0f, 10f),
                F("recoverTime", "Recover time", 0f, 2f, "The opening after a jab"),
                F("backOffTime", "Back-off time", 0f, 2f),
                F("backOffSpeed", "Back-off speed", 0f, 8f),
                F("orbitSpeed", "Orbit speed", 0f, 6f)),

            Make("Flyer", "Nyatiti", typeof(FlyerEnemy),
                G("Body", Hp(5f, 200f)),
                F("moveSpeed", "Move speed", 0.5f, 12f),
                F("acceleration", "Acceleration", 5f, 100f),
                G("Frequency", F("attackCooldownMin", "Swoop cooldown min", 0.1f, 8f)),
                F("attackCooldownMax", "Swoop cooldown max", 0.1f, 8f),
                G("Swoop", F("cueTime", "React: cue", 0.1f, 3f, "Stops and rears before the dive")),
                F("diveTime", "Dive time", 0.2f, 2f, "Shorter is a faster dive"),
                F("damage", "Damage", 0f, 50f),
                F("attackRange", "Attack range", 2f, 9f),
                F("brakeTime", "Brake time", 0f, 2f, "The opening after a dive"),
                F("turnTime", "Turn time", 0f, 2f),
                F("swoopThrough", "Swoop through", 0.5f, 6f, "How far past the player the dive ends"),
                F("swoopBend", "Swoop bend", 0f, 5f)),

            Make("Shooter", "Bassoon", typeof(ShooterEnemy),
                G("Body", Hp(5f, 300f)),
                F("moveSpeed", "Move speed", 0.5f, 10f),
                F("acceleration", "Acceleration", 5f, 100f),
                G("Frequency", F("strafeTime", "Strafe between shots", 0f, 5f, "Seconds it moves before inhaling again")),
                F("repositionTimeout", "Reposition timeout", 0.2f, 5f, "Gives up finding a spot and shoots"),
                G("Shot", F("aimTime", "React: inhale", 0.2f, 3f, "The line warning before it fires")),
                F("bulletSpeed", "Bullet speed", 2f, 25f),
                F("bulletDamage", "Damage", 0f, 60f),
                F("bulletRadius", "Bullet radius", 0.05f, 0.8f),
                F("minDistance", "Min distance", 1f, 10f),
                F("maxDistance", "Max distance", 2f, 14f),
                F("strafeSpeed", "Strafe speed", 0f, 8f)),

            Make("Stomper", "Sousaphone", typeof(StomperEnemy),
                G("Body", Hp(20f, 1000f)),
                F("moveSpeed", "Move speed", 0.2f, 6f),
                F("acceleration", "Acceleration", 5f, 150f),
                G("Stomp", F("liftTime", "React: rear-up", 0.15f, 2.5f)),
                F("hopTime", "React: hop", 0.1f, 1f, "Time in the air after the rear-up"),
                F("restTime", "Frequency: rest", 0f, 3f, "The opening after it lands"),
                F("damage", "Damage", 0f, 80f),
                F("shockRadius", "Shock radius", 0.5f, 5f),
                F("stompRange", "Stomp range", 1f, 7f, "Starts a stomp when the player is this close"),
                F("stompDistance", "Hop distance", 0.5f, 5f),
                G("Air blast", F("blastWindup", "React: wind-up", 0.6f, 5f, "From the bow to the blast")),
                F("blastCooldown", "Frequency: cooldown", 1f, 30f),
                F("blastDamage", "Damage", 0f, 100f),
                F("blastRange", "Range", 3f, 16f),
                F("blastHalfAngle", "Half angle", 3f, 45f),
                F("blastMinDistance", "Min distance", 0f, 8f),
                F("playerStillTime", "Player-still trigger", 0.2f, 6f, "Standing still this long invites a blast"),
                F("stompDroughtTime", "No-stomp trigger", 1f, 20f, "So does going this long without a stomp")),

            Make("Mech", "MB-1", typeof(MechEnemy),
                G("Body", Hp(100f, 3000f)),
                F("moveSpeed", "Move speed", 0.2f, 5f),
                F("acceleration", "Acceleration", 5f, 100f),
                F("holdDistance", "Hold distance", 2f, 9f, "Stops walking and attacks from here"),
                G("Enrage", F("phaseTwoHealth", "At health fraction", 0f, 1f)),
                F("enrageSpeed", "Speed modifier", 1f, 2.5f, "Multiplies walking speed and the idle / walk animation"),
                G("Chain punch", F("punchWindup", "React: wind-up", 0.5f, 4f, "From the turret locking on to the fist landing")),
                F("punchCooldownMin", "Frequency: cooldown min", 0f, 8f),
                F("punchCooldownMax", "Frequency: cooldown max", 0f, 8f),
                F("punchRecover", "Reel-in", 0.5f, 5f, "The opening after the fist lands"),
                F("punchDamage", "Damage", 0f, 100f),
                F("punchRadius", "Impact radius", 0.3f, 3f),
                F("punchLane", "Lane half-width", 0f, 1.5f, "The fist's path also hurts"),
                F("punchMinDistance", "Min distance", 0.5f, 6f),
                G("Spin", F("spinWindup", "React: wind-up", 0.4f, 4f, "The disc fills before the arms sweep")),
                F("spinCooldown", "Frequency: cooldown", 0f, 30f),
                F("spinTrigger", "Trigger distance", 1f, 7f, "A player this close sets it off"),
                F("spinDuration", "Spin time", 0.8f, 6f),
                F("spinRadius", "Radius", 1.5f, 6f),
                F("spinDamage", "Damage per hit", 0f, 60f),
                F("spinHitInterval", "Hit interval", 0.1f, 2f),
                F("spinSpeed", "Walk speed", 0f, 3f),
                G("Barrage (enraged)", F("barrageWindup", "React: wind-up", 0.3f, 2.5f, "Warning before each fist lands")),
                F("barrageCooldown", "Frequency: cooldown", 1f, 30f),
                F("barrageCount", "Punches", 1f, 12f, whole: true),
                F("barrageInterval", "Time between punches", 0.25f, 2f),
                F("barrageScatter", "Scatter", 0f, 4f, "How far from the player a punch may aim"),
                F("barrageDamage", "Damage", 0f, 80f),
                F("barrageRadius", "Impact radius", 0.3f, 3f),
                F("barrageWalkSpeed", "Walk speed", 0f, 3f, "It keeps walking at the player while punching")),
        };
    }
}
