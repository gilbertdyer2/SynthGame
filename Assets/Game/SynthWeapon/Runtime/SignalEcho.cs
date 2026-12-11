using System.Collections.Generic;
using UnityEngine;

// Signal Stages: what Delay spawns. Waits its delay (keeping up with the enemy it came from),
// then hits everything within its radius once and rings out. A Chorus after the Delay moves
// copies onto an arc ahead of the target, so split echoes reach the enemies behind it.
public class SignalEcho : MonoBehaviour, IStageSignal
{
    static readonly Collider2D[] overlapBuffer = new Collider2D[32];
    static readonly HashSet<Damageable> struck = new HashSet<Damageable>();

    SignalSpec spec;
    StageLook look;
    SignalStageRunner runner;
    Transform anchor;
    Vector2 anchorOffset;
    Vector2 heading = Vector2.right;
    Color color;
    float age;
    bool fired;
    bool ended;

    public SignalSpec Spec => spec;
    public StageLook Look => look;
    public float Age => age;
    public Vector2 Position => transform.position;
    public Vector2 Heading => heading;
    public bool Alive => this != null && !ended;
    public bool Ready => fired;

    public static SignalEcho Spawn(Vector2 position, SignalSpec spec, StageLook look, Color color, SignalStageRunner runner, Transform anchor) {
        var go = new GameObject("Signal Echo");
        go.transform.position = Ground.On(position);
        var echo = go.AddComponent<SignalEcho>();
        echo.spec = spec;
        echo.look = look;
        echo.color = color;
        echo.runner = runner;
        echo.anchor = anchor;
        if (anchor != null)
            echo.anchorOffset = position - (Vector2)anchor.position;
        Vector2 away = position - (Vector2)runner.Owner.transform.position;
        if (away.sqrMagnitude > 0.0001f)
            echo.heading = away.normalized;
        return echo;
    }

    void Update() {
        if (ended)
            return;
        age += Time.deltaTime;
        if (!fired) {
            if (anchor != null)
                transform.position = Ground.On((Vector2)anchor.position + anchorOffset);
            if (age >= spec.delay)
                Strike();
            return;
        }
        if (age >= spec.delay + spec.life)
            End();
    }

    void Strike() {
        fired = true;
        Vector2 center = transform.position;
        Fx.Ring(center, spec.radius, color, 0.25f, 0.06f);
        int count = Physics2D.OverlapCircleNonAlloc(center, spec.radius, overlapBuffer);
        struck.Clear();
        bool sounded = false;
        for (int i = 0; i < count && !ended; i++) {
            Collider2D other = overlapBuffer[i];
            if (other == null || runner.IsOwner(other))
                continue;
            var target = other.GetComponentInParent<Damageable>();
            if (target == null || !struck.Add(target))
                continue;
            target.TakeHit(new DamageInfo {
                amount = spec.damage, bonus = Mathf.Min(spec.damage, spec.bonus), isEcho = true, point = target.transform.position, source = runner.Owner,
            });
            if (!sounded && spec.depth <= 1) {
                sounded = true;
                SynthAudio.PlayImpact(target.gameObject, look.voice, spec.level, runner);
                HitEcho.Play(target.gameObject, target.transform.position, look.voice, spec.level, runner);
            }
            WaveRing.Spawn(target.transform.position, target, look.trace, color, color.a, Mathf.Lerp(0.4f, 0.65f, Mathf.Clamp01(spec.level)));
            runner.OnHit(this, target, target.transform.position, spec.damage);
        }
    }

    void End() {
        if (ended)
            return;
        ended = true;
        runner.OnEnd(this, transform.position);
        Destroy(gameObject);
    }

    public void Cut() {
        if (ended)
            return;
        ended = true;
        Destroy(gameObject);
    }
}
