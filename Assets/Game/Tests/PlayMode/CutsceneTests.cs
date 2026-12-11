#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// The intro cutscene as it plays: it steps through its thirteen stills, blocks the player while
// it does, hands control back when it has faded out, and can be skipped.
public class CutscenePlayTests
{
    PlayerController player;

    [SetUp]
    public void SetUp() {
        var go = new GameObject("Player");
        go.AddComponent<Rigidbody2D>().gravityScale = 0f;
        go.AddComponent<CircleCollider2D>();
        go.AddComponent<Health>();
        go.AddComponent<Damageable>();
        player = go.AddComponent<PlayerController>();
    }

    [TearDown]
    public void TearDown() {
        IntroCutscene.Speed = 1f;
        if (IntroCutscene.Current != null) Object.Destroy(IntroCutscene.Current.gameObject);
        Object.Destroy(player.gameObject);
    }

    [UnityTest]
    public IEnumerator ItPlaysEveryStillThenHandsBackControl() {
        IntroCutscene.Speed = 60f;
        bool done = false;
        IntroCutscene cut = IntroCutscene.Play(player, () => done = true);
        yield return null;
        yield return null;
        Assert.That(player.InputBlocked, Is.True, "the player can't move while it plays");
        Assert.That(cut.StillCount, Is.EqualTo(13));
        int last = 0;
        float start = Time.realtimeSinceStartup;
        while (!done && Time.realtimeSinceStartup - start < 20f) {
            if (cut != null && IntroCutscene.Current == cut) {
                Assert.That(cut.StillIndex, Is.GreaterThanOrEqualTo(last), "stills come in order");
                last = cut.StillIndex;
            }
            yield return null;
        }
        Assert.That(done, Is.True, "it ends by itself");
        Assert.That(last, Is.EqualTo(12), "the last still was reached");
        Assert.That(player.InputBlocked, Is.False);
        Assert.That(IntroCutscene.Current, Is.Null);
    }

    [UnityTest]
    public IEnumerator SkippingFadesStraightOntoTheGame() {
        bool done = false;
        IntroCutscene cut = IntroCutscene.Play(player, () => done = true);
        yield return null;
        yield return null;
        IntroCutscene.Speed = 20f;
        cut.Skip();
        Assert.That(cut.Ending, Is.True);
        float start = Time.realtimeSinceStartup;
        while (!done && Time.realtimeSinceStartup - start < 5f) yield return null;
        Assert.That(done, Is.True);
        Assert.That(player.InputBlocked, Is.False);
    }
}
#endif
