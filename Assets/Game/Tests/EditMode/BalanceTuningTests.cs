using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// The balance menu's data: every field in the table exists, overrides apply to new instances,
// survive a reload from PlayerPrefs and reset to the default the instance came with
public class BalanceTuningTests
{
    const string TestKey = "SynthGame.Balance.Tests";

    readonly List<GameObject> spawned = new List<GameObject>();

    [SetUp]
    public void SetUp() {
        PlayerPrefs.DeleteKey(TestKey);
        BalanceTuning.PrefsKey = TestKey;
        BalanceTuning.UseSaved = true;
        BalanceTuning.Reload();
    }

    [TearDown]
    public void TearDown() {
        foreach (GameObject go in spawned)
            Object.DestroyImmediate(go);
        spawned.Clear();
        PlayerPrefs.DeleteKey(TestKey);
        BalanceTuning.PrefsKey = BalanceTuning.DefaultPrefsKey;
        BalanceTuning.Reload();
    }

    PlayerController Player() {
        var go = new GameObject("Balance Test Player");
        spawned.Add(go);
        go.AddComponent<Health>().ResetHealth();
        return go.AddComponent<PlayerController>();
    }

    static float Read(BalanceField f, Component target) {
        return System.Convert.ToSingle(BalanceTuning.Info(f, target.GetType()).GetValue(target));
    }

    [Test]
    public void EveryFieldInTheTableExists() {
        var ids = new HashSet<string>();
        foreach (var owner in BalanceTuning.Owners) {
            Assert.That(owner.fields, Is.Not.Empty, owner.key);
            foreach (var f in owner.fields) {
                Assert.That(ids.Add(f.Id), Is.True, "listed twice: " + f.Id);
                Assert.That(f.max, Is.GreaterThan(f.min), f.Id);
                Assert.That(f.group, Is.Not.Empty, f.Id);
                if (f.health || f.get != null)
                    continue;
                var info = BalanceTuning.Info(f, owner.type);
                Assert.That(info, Is.Not.Null, "no field " + f.Id);
                Assert.That(info.FieldType == typeof(float) || info.FieldType == typeof(int), Is.True, f.Id + " is not a number");
            }
        }
        // What the menu was asked to cover
        Assert.That(BalanceTuning.Field("Player", "dashRecharge"), Is.Not.Null);
        Assert.That(BalanceTuning.Field("Player", "dashCharges"), Is.Not.Null);
        Assert.That(BalanceTuning.Field("Player", "moveSpeed"), Is.Not.Null);
        foreach (string enemy in new[] { "Grunt", "Flyer", "Shooter", "Stomper", "Mech" })
            Assert.That(BalanceTuning.Field(enemy, "moveSpeed"), Is.Not.Null, enemy);
    }

    [Test]
    public void OverridesApplyToNewInstancesAndSurviveAReload() {
        BalanceField speed = BalanceTuning.Field("Player", "moveSpeed");
        BalanceField hp = BalanceTuning.Field("Player", "maxHp");
        PlayerController first = Player();
        BalanceTuning.Apply(first);
        float defaultSpeed = Read(speed, first);
        Assert.That(speed.hasDefault, Is.True);
        Assert.That(speed.defaultValue, Is.EqualTo(defaultSpeed));
        Assert.That(BalanceTuning.IsChanged(speed), Is.False);

        BalanceTuning.Set(speed, defaultSpeed + 3f);
        BalanceTuning.Set(hp, 250f);
        // As if the game had been restarted
        BalanceTuning.Reload();
        Assert.That(BalanceTuning.IsChanged(speed), Is.True);
        PlayerController second = Player();
        BalanceTuning.Apply(second);
        Assert.That(Read(speed, second), Is.EqualTo(defaultSpeed + 3f));
        Assert.That(second.GetComponent<Health>().Max, Is.EqualTo(250f));
        Assert.That(second.GetComponent<Health>().Current, Is.EqualTo(250f), "a full bar stays full");
        Assert.That(BalanceTuning.Export(), Does.Contain("Player.moveSpeed = " + BalanceTuning.Format(defaultSpeed + 3f)));

        BalanceTuning.ResetAll();
        BalanceTuning.Reload();
        Assert.That(BalanceTuning.IsChanged(speed), Is.False);
        PlayerController third = Player();
        BalanceTuning.Apply(third);
        Assert.That(Read(speed, third), Is.EqualTo(defaultSpeed));
    }

    [Test]
    public void SettingBackToTheDefaultClearsTheOverride() {
        BalanceField cooldown = BalanceTuning.Field("Player", "dashRecharge");
        PlayerController player = Player();
        BalanceTuning.Apply(player);
        BalanceTuning.Set(cooldown, cooldown.defaultValue + 1f);
        Assert.That(BalanceTuning.ChangedCount(BalanceTuning.Owner("Player")), Is.EqualTo(1));
        BalanceTuning.Set(cooldown, cooldown.defaultValue);
        Assert.That(BalanceTuning.ChangedCount(BalanceTuning.Owner("Player")), Is.EqualTo(0));
    }

    [Test]
    public void SavedOverridesAreIgnoredWhenSwitchedOff() {
        BalanceField speed = BalanceTuning.Field("Player", "moveSpeed");
        BalanceTuning.Set(speed, 11f);
        BalanceTuning.UseSaved = false;
        BalanceTuning.Reload();
        Assert.That(BalanceTuning.IsChanged(speed), Is.False, "tests run on the defaults");
        BalanceTuning.UseSaved = true;
    }

    [Test]
    public void SynthAndEffectTabsWriteIntoTheTuning() {
        var tuning = ScriptableObject.CreateInstance<SynthTuning>();
        try {
            BalanceTuning.Apply(tuning);
            foreach (string tab in new[] { "Synth", "Effects" }) {
                foreach (var f in BalanceTuning.Owner(tab).fields)
                    Assert.That(f.hasDefault, Is.True, f.Id);
            }
            Assert.That(BalanceTuning.Field("Synth", "Pluck.timeScale").defaultValue, Is.EqualTo(1f));
            Assert.That(BalanceTuning.Field("Synth", "Pluck.burstDamage").defaultValue, Is.EqualTo(tuning.GetShape(EnvelopeShapeKind.Pluck).burstDamage));

            BalanceTuning.Set(BalanceTuning.Field("Synth", "Pad.streamRate"), 6f);
            BalanceTuning.Set(BalanceTuning.Field("Effects", "delayDamageScale"), 0.5f);
            BalanceTuning.Set(BalanceTuning.Field("Effects", "delayMaxRepeats"), 2f);
            var fresh = ScriptableObject.CreateInstance<SynthTuning>();
            BalanceTuning.Apply(fresh);
            Assert.That(fresh.GetShape(EnvelopeShapeKind.Pad).streamRate, Is.EqualTo(6f));
            Assert.That(fresh.delayDamageScale, Is.EqualTo(0.5f));
            Assert.That(fresh.delayMaxRepeats, Is.EqualTo(2));
            Assert.That(tuning.delayDamageScale, Is.EqualTo(1f), "only tunings in use are touched");
            Object.DestroyImmediate(fresh);
        }
        finally {
            Object.DestroyImmediate(tuning);
        }
    }

    [Test]
    public void NoteLengthSlowsTheWeaponWithoutChangingDamagePerNote() {
        var tuning = ScriptableObject.CreateInstance<SynthTuning>();
        try {
            foreach (EnvelopeShapeKind kind in System.Enum.GetValues(typeof(EnvelopeShapeKind))) {
                tuning.noteLengthScale = 1f;
                tuning.damageScale = 1f;
                tuning.GetShape(kind).timeScale = 1f;
                var patch = new SynthPatch { shape = kind };
                EnvelopeParams before = PatchStats.Compute(patch, tuning).Envelope;

                tuning.noteLengthScale = 2f;
                tuning.GetShape(kind).timeScale = 1.5f;
                EnvelopeParams slow = PatchStats.Compute(patch, tuning).Envelope;
                Assert.That(slow.attack, Is.EqualTo(before.attack * 3f).Within(1e-4f), kind.ToString());
                Assert.That(slow.decay, Is.EqualTo(before.decay * 3f).Within(1e-4f), kind.ToString());
                Assert.That(slow.release, Is.EqualTo(before.release * 3f).Within(1e-4f), kind.ToString());
                Assert.That(slow.burstDamage, Is.EqualTo(before.burstDamage).Within(1e-4f), kind.ToString());
                Assert.That(slow.releaseShotDamage, Is.EqualTo(before.releaseShotDamage).Within(1e-4f), kind.ToString());
                Assert.That(slow.streamRate, Is.EqualTo(before.streamRate / 3f).Within(1e-4f), kind.ToString());
                if (before.streamRate > 0f)
                    Assert.That(slow.streamDamagePerSecond / slow.streamRate, Is.EqualTo(before.streamDamagePerSecond / before.streamRate).Within(1e-3f), "same damage per stream note");

                tuning.damageScale = 0.5f;
                EnvelopeParams weak = PatchStats.Compute(patch, tuning).Envelope;
                Assert.That(weak.burstDamage, Is.EqualTo(before.burstDamage * 0.5f).Within(1e-4f), kind.ToString());
                Assert.That(weak.releaseShotDamage, Is.EqualTo(before.releaseShotDamage * 0.5f).Within(1e-4f), kind.ToString());
            }
        }
        finally {
            Object.DestroyImmediate(tuning);
        }
    }

    [Test]
    public void MaxHealthKeepsTheFractionLeft() {
        var health = new GameObject("Balance Test Health").AddComponent<Health>();
        spawned.Add(health.gameObject);
        health.ResetHealth();
        health.ChangeHealth(-health.Max * 0.25f);
        health.SetMax(400f);
        Assert.That(health.Max, Is.EqualTo(400f));
        Assert.That(health.Current, Is.EqualTo(300f).Within(0.01f));
    }

    // Attack timings are now seconds on the enemy; their defaults must be the drawn timelines
    [Test]
    public void RetimedAttacksDefaultToTheRigsTimelines() {
        var mech = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Enemies/Prefabs/Mech.prefab").GetComponent<MechEnemy>();
        Assert.That(Read(BalanceTuning.Field("Mech", "punchWindup"), mech), Is.EqualTo(MechRig.PunchHit));
        Assert.That(Read(BalanceTuning.Field("Mech", "spinWindup"), mech), Is.EqualTo(MechRig.SpinStart));
        Assert.That(Read(BalanceTuning.Field("Mech", "spinDuration"), mech), Is.EqualTo(MechRig.SpinStop - MechRig.SpinStart).Within(1e-4f));
        var stomper = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Enemies/Prefabs/Stomper.prefab").GetComponent<StomperEnemy>();
        Assert.That(Read(BalanceTuning.Field("Stomper", "blastWindup"), stomper), Is.EqualTo(SousaphoneRig.BlastFire));
    }
}
