#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public class PlayerAndEnemyTests
{
    const string PrefabFolder = "Assets/Game/Enemies/Prefabs/";
    static readonly string[] EnemyKinds = { "Flyer", "Stomper", "Grunt", "Shooter", "Mech" };

    readonly List<GameObject> spawned = new List<GameObject>();
    PlayerController player;
    Health playerHealth;

    [SetUp]
    public void SetUp() {
        SynthAudio.Muted = true;
        BalanceTuning.UseSaved = false;
        var go = Track(new GameObject("Test Player"));
        var body = go.AddComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.freezeRotation = true;
        go.AddComponent<CircleCollider2D>().radius = 0.42f;
        playerHealth = go.AddComponent<Health>();
        go.AddComponent<Damageable>();
        player = go.AddComponent<PlayerController>();
    }

    [TearDown]
    public void TearDown() {
        foreach (var go in spawned) {
            if (go != null)
                Object.Destroy(go);
        }
        spawned.Clear();
        foreach (var enemy in Enemy.Active.ToArray())
            Object.Destroy(enemy.gameObject);
        foreach (var debris in Object.FindObjectsOfType<ActorDebris>())
            Object.Destroy(debris.gameObject);
        foreach (var telegraph in Object.FindObjectsOfType<Telegraph>())
            Object.Destroy(telegraph.gameObject);
        EnemyProjectile.ClearAll();
        if (DamageNumbers.Instance != null)
            Object.Destroy(DamageNumbers.Instance.gameObject);
        SynthAudio.Muted = false;
    }

    GameObject Track(GameObject go) {
        spawned.Add(go);
        return go;
    }

    Enemy SpawnEnemy(string kind, Vector2 position) {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + kind + ".prefab");
        Assert.That(prefab, Is.Not.Null, "missing prefab " + kind + ": run SynthGame > Build Run Demo Scene");
        return Track(Object.Instantiate(prefab, position, Quaternion.identity)).GetComponent<Enemy>();
    }

    // ---------------------------------------------------------------- dash

    [Test]
    public void DashDirectionsSnapToEightWays() {
        Assert.That(Vector2.Angle(PlayerController.SnapToEightDirections(new Vector2(1f, 0.3f)), Vector2.right), Is.LessThan(0.01f));
        Assert.That(Vector2.Angle(PlayerController.SnapToEightDirections(new Vector2(1f, 0.8f)), new Vector2(1f, 1f)), Is.LessThan(0.01f));
        Assert.That(Vector2.Angle(PlayerController.SnapToEightDirections(new Vector2(-0.2f, -1f)), Vector2.down), Is.LessThan(0.01f));
    }

    [UnityTest]
    public IEnumerator DashCoversItsDistanceDiagonally() {
        yield return new WaitForFixedUpdate();
        Vector2 start = player.transform.position;
        Assert.That(player.TryDash(new Vector2(1f, 0.9f)), Is.True);
        yield return new WaitForSeconds(player.DashDuration + 0.25f);

        Vector2 moved = (Vector2)player.transform.position - start;
        Assert.That(Vector2.Angle(moved, new Vector2(1f, 1f)), Is.LessThan(3f));
        Assert.That(moved.magnitude, Is.InRange(player.DashDistance * 0.85f, player.DashDistance * 1.25f));
    }

    [UnityTest]
    public IEnumerator DashGivesIFramesAndSpendsACharge() {
        Assert.That(player.TryDash(Vector2.right), Is.True);
        Assert.That(player.TryDash(Vector2.right), Is.False, "can't dash again mid-dash");
        yield return null;
        Assert.That(player.Damageable.TakeHit(new DamageInfo { amount = 10f }), Is.False, "hit during the dash should be ignored");
        Assert.That(playerHealth.Current, Is.EqualTo(playerHealth.Max));

        yield return new WaitForSeconds(player.DashDuration + 0.12f);
        Assert.That(player.IsDashing, Is.False);
        Assert.That(player.Damageable.TakeHit(new DamageInfo { amount = 10f }), Is.True, "i-frames end with the dash");
        Assert.That(player.DashesReady, Is.EqualTo(player.DashCharges - 1));
    }

    [UnityTest]
    public IEnumerator ThreeDashesInARowThenTheyRefillOneByOne() {
        // Slow the refill so the chain itself gives nothing back
        SetPrivate(player, "dashRecharge", 1.5f);
        Assert.That(player.DashCharges, Is.EqualTo(3));
        Assert.That(player.DashesReady, Is.EqualTo(3));
        for (int i = 0; i < 3; i++) {
            Assert.That(player.TryDash(i % 2 == 0 ? Vector2.right : Vector2.left), Is.True, "dash " + (i + 1));
            yield return new WaitForSeconds(player.DashDuration + 0.12f);
        }
        Assert.That(player.DashesReady, Is.EqualTo(0));
        Assert.That(player.TryDash(Vector2.right), Is.False, "out of charges");

        // One charge comes back after about one recharge time, not all three
        float waited = 0f;
        while (player.DashesReady < 1 && waited < 3f) {
            waited += Time.deltaTime;
            yield return null;
        }
        Assert.That(waited, Is.InRange(0.6f, 1.5f), "the chain's gaps already refilled part of a charge");
        Assert.That(player.DashesReady, Is.EqualTo(1));
        Assert.That(player.TryDash(Vector2.right), Is.True);
        yield return new WaitForSeconds(player.DashDuration + 0.05f);
        Assert.That(player.TryDash(Vector2.right), Is.False, "that was the only one");
    }

    [UnityTest]
    public IEnumerator DashPassesThroughEnemies() {
        player.GodMode = true;
        SpawnEnemy("Stomper", new Vector2(2f, 0f));
        yield return new WaitForFixedUpdate();
        player.TryDash(Vector2.right);
        yield return new WaitForSeconds(player.DashDuration + 0.1f);
        Assert.That(player.transform.position.x, Is.GreaterThan(3f), "dash should carry the player past the stomper");
    }

    // ---------------------------------------------------------------- enemies

    [UnityTest]
    public IEnumerator EnemyDamagesAPlayerStandingStill([ValueSource(nameof(EnemyKinds))] string kind) {
        Enemy enemy = SpawnEnemy(kind, new Vector2(6f, 1f));
        float startDistance = Vector2.Distance(enemy.transform.position, player.transform.position);
        float closest = startDistance;

        for (float t = 0f; t < 12f && playerHealth.Current >= playerHealth.Max; t += Time.deltaTime) {
            closest = Mathf.Min(closest, Vector2.Distance(enemy.transform.position, player.transform.position));
            yield return null;
        }

        Assert.That(playerHealth.Current, Is.LessThan(playerHealth.Max), kind + " never hurt the player");
        // The bassoon and the mech attack from where they stand
        if (kind != "Shooter" && kind != "Mech")
            Assert.That(closest, Is.LessThan(startDistance - 2f), kind + " should close in");
    }

    [UnityTest]
    public IEnumerator EnemyDiesWhenItsHealthRunsOut([ValueSource(nameof(EnemyKinds))] string kind) {
        Enemy enemy = SpawnEnemy(kind, new Vector2(6f, 0f));
        bool died = false;
        enemy.Died += _ => died = true;
        yield return null;

        var damageable = enemy.GetComponent<Damageable>();
        damageable.TakeHit(new DamageInfo { amount = enemy.Health.Max * 0.5f });
        Assert.That(died, Is.False);
        damageable.TakeHit(new DamageInfo { amount = enemy.Health.Max * 0.5f + 1f });
        Assert.That(died, Is.True);
        yield return null;
        Assert.That(enemy == null, Is.True, "dead enemies are destroyed");
        Assert.That(Enemy.Active, Has.No.Member(enemy));
    }

    static void SetPrivate(object target, string field, object value) {
        System.Type type = target.GetType();
        System.Reflection.FieldInfo info = null;
        for (; type != null && info == null; type = type.BaseType)
            info = type.GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
        Assert.That(info, Is.Not.Null, "no field " + field);
        info.SetValue(target, value);
    }

    [UnityTest]
    public IEnumerator EnemiesAreModelsThatFaceThePlayer([ValueSource(nameof(EnemyKinds))] string kind) {
        player.GodMode = true;
        Enemy enemy = SpawnEnemy(kind, new Vector2(5f, 3f));
        var rig = enemy.GetComponent<ActorRig>();
        Assert.That(rig, Is.Not.Null);
        Assert.That(enemy.GetComponentsInChildren<SpriteRenderer>().Length, Is.EqualTo(0), "no sprites until it is hurt (the health bar)");
        Assert.That(enemy.GetComponentsInChildren<MeshRenderer>().Length, Is.GreaterThan(3));
        yield return new WaitForSeconds(1f);
        Vector2 toPlayer = ((Vector2)player.transform.position - (Vector2)enemy.transform.position).normalized;
        // The flyer weaves and lunges sideways, the rest head for the player
        Assert.That(Vector2.Angle(rig.Facing, toPlayer), Is.LessThan(kind == "Flyer" ? 100f : 50f), kind + " should face the player");
        // The model root points its forward (local z) along the facing, on the ground plane
        Vector3 forward = rig.ModelRoot.forward;
        Assert.That(Mathf.Abs(forward.z), Is.LessThan(0.01f));
        Assert.That(Vector2.Angle(forward, rig.Facing), Is.LessThan(45f));
    }

    [UnityTest]
    public IEnumerator HitsFlashAndSquashTheModel() {
        player.GodMode = true;
        Enemy enemy = SpawnEnemy("Shooter", new Vector2(7f, 0f));
        yield return new WaitForSeconds(0.6f);   // past the spawn-in
        var rig = enemy.GetComponent<ActorRig>();
        Material material = enemy.GetComponentInChildren<MeshRenderer>().sharedMaterial;
        Assert.That(material.GetFloat("_Flash"), Is.EqualTo(0f));
        Vector3 scale = rig.ModelRoot.localScale;

        enemy.GetComponent<Damageable>().TakeHit(new DamageInfo { amount = 5f });
        yield return null;
        Assert.That(material.GetFloat("_Flash"), Is.EqualTo(1f), "the whole model flashes");
        Assert.That(rig.ModelRoot.localScale.x, Is.GreaterThan(scale.x), "wider");
        Assert.That(rig.ModelRoot.localScale.y, Is.LessThan(scale.y), "and shorter (the model root is y-up)");
        yield return new WaitForSeconds(0.3f);
        Assert.That(material.GetFloat("_Flash"), Is.EqualTo(0f));
        Assert.That(rig.ModelRoot.localScale.y, Is.EqualTo(scale.y).Within(0.01f));
    }

    [UnityTest]
    public IEnumerator StomperWalksInThenStomps() {
        player.GodMode = true;
        Enemy stomper = SpawnEnemy("Stomper", new Vector2(7f, 0f));
        var body = stomper.GetComponent<Rigidbody2D>();
        bool walked = false, hopped = false, warned = false;
        for (float t = 0f; t < 9f && !hopped; t += Time.deltaTime) {
            float speed = body.velocity.magnitude;
            walked |= speed > 0.5f && speed < 2f;
            hopped |= speed > 3.5f;
            warned |= Object.FindObjectOfType<Telegraph>() != null;
            yield return null;
        }
        Assert.That(walked, Is.True, "plods toward the player");
        Assert.That(hopped, Is.True, "then hops into a stomp");
        Assert.That(warned, Is.True, "the landing zone is telegraphed");
        Assert.That(stomper.transform.position.x, Is.LessThan(4.5f));
    }

    [UnityTest]
    public IEnumerator StomperAirBlastsAPlayerWhoStandsStill() {
        Enemy stomper = SpawnEnemy("Stomper", new Vector2(6.5f, 0f));
        yield return null;
        // Ready at once, rather than after its opening walk
        SetPrivate(stomper, "blastTimer", 0f);
        float hurtAt = -1f, distanceWhenHurt = 0f;
        for (float t = 0f; t < 8f && hurtAt < 0f; t += Time.deltaTime) {
            if (playerHealth.Current < playerHealth.Max) {
                hurtAt = t;
                distanceWhenHurt = Vector2.Distance(stomper.transform.position, player.transform.position);
            }
            yield return null;
        }
        Assert.That(hurtAt, Is.GreaterThan(3f), "standing still for a moment, then a long charge");
        Assert.That(distanceWhenHurt, Is.GreaterThan(3.2f), "hit from well outside stomp range");
        Assert.That(playerHealth.Max - playerHealth.Current, Is.EqualTo(24f).Within(0.01f), "the blast's damage");
    }

    [UnityTest]
    public IEnumerator AirBlastMissesAPlayerWhoStepsAside() {
        Enemy stomper = SpawnEnemy("Stomper", new Vector2(6.5f, 0f));
        yield return null;
        SetPrivate(stomper, "blastTimer", 0f);
        // Wait for the wedge, then get out of it while it charges
        float waited = 0f;
        while (Object.FindObjectOfType<Telegraph>() == null && waited < 6f) {
            waited += Time.deltaTime;
            yield return null;
        }
        Assert.That(waited, Is.LessThan(6f), "the blast should begin");
        yield return new WaitForSeconds(0.5f);
        player.Teleport(new Vector2(1.5f, 4f));
        yield return new WaitForSeconds(1.6f);
        Assert.That(playerHealth.Current, Is.EqualTo(playerHealth.Max), "out of the wedge when it fires");
    }

    [UnityTest]
    public IEnumerator DamageStagesShedPartsAsHealthDrops() {
        player.GodMode = true;
        Enemy stomper = SpawnEnemy("Stomper", new Vector2(8f, 0f));
        var rig = stomper.GetComponent<ActorRig>();
        var damageable = stomper.GetComponent<Damageable>();
        yield return null;
        Assert.That(stomper.DamageStage, Is.EqualTo(0));
        int parts = stomper.GetComponentsInChildren<MeshRenderer>().Length;

        damageable.TakeHit(new DamageInfo { amount = stomper.Health.Max * 0.4f });
        Assert.That(stomper.DamageStage, Is.EqualTo(1), "below two thirds");
        yield return new WaitForSeconds(0.2f);
        Assert.That(rig.Stage, Is.EqualTo(1));
        Assert.That(stomper.GetComponentsInChildren<MeshRenderer>().Length, Is.LessThan(parts), "parts came off");
        Assert.That(Object.FindObjectsOfType<ActorDebris>().Length, Is.GreaterThan(0), "and fell as loose pieces");

        damageable.TakeHit(new DamageInfo { amount = stomper.Health.Max * 0.3f });
        Assert.That(stomper.DamageStage, Is.EqualTo(2), "below one third");

        // Death scatters what is left
        stomper.Kill();
        yield return null;
        Assert.That(Object.FindObjectsOfType<ActorDebris>().Length, Is.GreaterThan(8));
        yield return new WaitForSeconds(3.5f);
        Assert.That(Object.FindObjectsOfType<ActorDebris>().Length, Is.EqualTo(0), "debris cleans itself up");
    }

    [UnityTest]
    public IEnumerator FlyerSwoopsAlongACurveItWarnsOf() {
        player.GodMode = true;
        Enemy flyer = SpawnEnemy("Flyer", new Vector2(3.5f, 0f));
        yield return null;
        SetPrivate(flyer, "cooldown", 0f);
        Telegraph dots = null;
        for (float t = 0f; t < 3f && dots == null; t += Time.deltaTime) {
            dots = Object.FindObjectOfType<Telegraph>();
            yield return null;
        }
        Assert.That(dots, Is.Not.Null, "the cue shows the curve on the ground");
        Assert.That(dots.GetComponentsInChildren<SpriteRenderer>().Length, Is.EqualTo(12));
        Vector2 start = flyer.transform.position;
        float closest = float.MaxValue, furthestAside = 0f;
        Vector2 line = ((Vector2)player.transform.position - start).normalized;
        for (float t = 0f; t < 2f; t += Time.deltaTime) {
            Vector2 offset = (Vector2)flyer.transform.position - start;
            closest = Mathf.Min(closest, Vector2.Distance(flyer.transform.position, player.transform.position));
            furthestAside = Mathf.Max(furthestAside, Mathf.Abs(offset.x * line.y - offset.y * line.x));
            yield return null;
        }
        Assert.That(closest, Is.LessThan(0.8f), "the dive passes through where the player stands");
        Assert.That(furthestAside, Is.GreaterThan(0.8f), "and it is not a straight line");
    }

    [UnityTest]
    public IEnumerator MechSpinsWhenThePlayerComesCloseFromTheStart() {
        // Too close for a chain punch: the spin answers that, at full health too
        var mech = (MechEnemy)SpawnEnemy("Mech", new Vector2(2f, 0f));
        float waited = 0f;
        while (playerHealth.Current >= playerHealth.Max && waited < 5f) {
            waited += Time.deltaTime;
            yield return null;
        }
        Assert.That(waited, Is.InRange(1f, 5f), "the spin is warned of before it hurts");
        Assert.That(playerHealth.Current, Is.LessThan(playerHealth.Max));
        Assert.That(mech.Enraged, Is.False);
    }

    [UnityTest]
    public IEnumerator MechEnragesAtHalfHealthAndThrowsABarrageWithBothArms() {
        var mech = (MechEnemy)SpawnEnemy("Mech", new Vector2(6f, 0f));
        var rig = mech.GetComponentInChildren<MechRig>();
        yield return new WaitForSeconds(0.6f);
        Assert.That(mech.Enraged, Is.False);
        Assert.That(rig.tempo, Is.EqualTo(1f));

        mech.GetComponent<Damageable>().TakeHit(new DamageInfo { amount = mech.Health.Max * 0.55f });
        // The barrage is owed as soon as it enrages
        float waited = 0f;
        while (!mech.InBarrage && waited < 5f) {
            waited += Time.deltaTime;
            yield return null;
        }
        Assert.That(mech.Enraged, Is.True);
        Assert.That(mech.InBarrage, Is.True, "the barrage follows the enrage");
        Assert.That(rig.tempo, Is.GreaterThan(1f), "idle and walk run faster");
        Assert.That(Object.FindObjectsOfType<FxFade>().Length, Is.GreaterThan(0), "steam");

        bool left = false, right = false;
        float started = Time.time, firstHit = -1f, healthBefore = playerHealth.Current;
        while (mech.InBarrage && Time.time - started < 10f) {
            left |= rig.barrageTime[0] >= 0f;
            right |= rig.barrageTime[1] >= 0f;
            if (firstHit < 0f && playerHealth.Current < healthBefore)
                firstHit = Time.time - started;
            yield return null;
        }
        Assert.That(mech.InBarrage, Is.False, "the barrage ends");
        Assert.That(left && right, Is.True, "both arms punch");
        Assert.That(firstHit, Is.GreaterThan(0.4f), "each punch is warned of");
        // Five quick punches take far less time than five single ones would
        Assert.That(Time.time - started, Is.LessThan(7f));

        // It is not thrown again straight away
        yield return new WaitForSeconds(0.5f);
        Assert.That(mech.InBarrage, Is.False);
    }

    [UnityTest]
    public IEnumerator MechPunchLandsWhereItAimed() {
        var mech = SpawnEnemy("Mech", new Vector2(6f, 0f));
        yield return null;
        SetPrivate(mech, "punchTimer", 0f);
        // Wait for the warning, then step well clear before the fist arrives
        float waited = 0f;
        while (Object.FindObjectsOfType<Telegraph>().Length < 2 && waited < 4f) {
            waited += Time.deltaTime;
            yield return null;
        }
        Assert.That(waited, Is.LessThan(4f), "line and disc warnings");
        player.Teleport(new Vector2(0f, 4f));
        yield return new WaitForSeconds(1.2f);
        Assert.That(playerHealth.Current, Is.EqualTo(playerHealth.Max), "the impact zone was chosen before the wind-up");
    }

    [UnityTest]
    public IEnumerator BulletsPassThroughIFramesButHitOtherwise() {
        // Invulnerable (as while dashing): the bullet keeps flying
        player.GodMode = true;
        var bullet = EnemyProjectile.Fire(new Vector2(3f, 0f), Vector2.left * 8f, 6f, 0.15f, Color.red, null);
        yield return new WaitForSeconds(0.7f);
        Assert.That(bullet != null && bullet.transform.position.x < -1f, Is.True, "bullet should fly on through");
        Assert.That(playerHealth.Current, Is.EqualTo(playerHealth.Max));

        player.GodMode = false;
        yield return null;
        bullet = EnemyProjectile.Fire(new Vector2(3f, 0f), Vector2.left * 8f, 6f, 0.15f, Color.red, null);
        yield return new WaitForSeconds(0.7f);
        Assert.That(bullet == null, Is.True, "bullet should pop on the player");
        Assert.That(playerHealth.Current, Is.EqualTo(playerHealth.Max - 6f));
    }
}
#endif
