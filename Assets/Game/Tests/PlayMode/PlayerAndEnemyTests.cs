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
    static readonly string[] EnemyKinds = { "Flyer", "Stomper", "Grunt", "Shooter" };

    readonly List<GameObject> spawned = new List<GameObject>();
    PlayerController player;
    Health playerHealth;

    [SetUp]
    public void SetUp() {
        SynthAudio.Muted = true;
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
    public IEnumerator DashGivesIFramesThenGoesOnCooldown() {
        Assert.That(player.TryDash(Vector2.right), Is.True);
        Assert.That(player.TryDash(Vector2.right), Is.False, "can't dash again mid-dash");
        yield return null;
        Assert.That(player.Damageable.TakeHit(new DamageInfo { amount = 10f }), Is.False, "hit during the dash should be ignored");
        Assert.That(playerHealth.Current, Is.EqualTo(playerHealth.Max));

        yield return new WaitForSeconds(player.DashDuration + 0.12f);
        Assert.That(player.IsDashing, Is.False);
        Assert.That(player.TryDash(Vector2.right), Is.False, "still on cooldown");
        Assert.That(player.Damageable.TakeHit(new DamageInfo { amount = 10f }), Is.True, "i-frames end with the dash");

        yield return new WaitForSeconds(0.4f);
        Assert.That(player.TryDash(Vector2.left), Is.True, "cooldown over");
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
        if (kind != "Shooter")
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

    [UnityTest]
    public IEnumerator StomperOnlyMovesInHops() {
        player.GodMode = true;
        Enemy stomper = SpawnEnemy("Stomper", new Vector2(7f, 0f));
        var body = stomper.GetComponent<Rigidbody2D>();
        int still = 0, moving = 0;
        for (float t = 0f; t < 4f; t += Time.deltaTime) {
            if (body.velocity.magnitude < 0.05f) still++;
            else if (body.velocity.magnitude > 1f) moving++;
            yield return null;
        }
        Assert.That(still, Is.GreaterThan(0));
        Assert.That(moving, Is.GreaterThan(0));
        Assert.That(stomper.transform.position.x, Is.LessThan(5.5f), "hops should bring it toward the player");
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
