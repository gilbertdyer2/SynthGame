using UnityEngine;

// A few ticks of damage after a hit (the Decay module). Lives on the target; each application
// is its own component, so they stack.
public class DamageOverTime : MonoBehaviour
{
    const float Interval = 0.3f;

    Damageable target;
    GameObject source;
    float perTick;
    int ticksLeft;
    float clock;

    public static void Apply(Damageable target, float perTick, int ticks, GameObject source) {
        if (target == null || perTick <= 0f || ticks <= 0)
            return;
        var dot = target.gameObject.AddComponent<DamageOverTime>();
        dot.target = target;
        dot.source = source;
        dot.perTick = perTick;
        dot.ticksLeft = ticks;
    }

    void Update() {
        clock += Time.deltaTime;
        while (clock >= Interval && ticksLeft > 0) {
            clock -= Interval;
            ticksLeft--;
            if (target != null) {
                target.TakeHit(new DamageInfo {
                    amount = perTick, isEcho = true, point = target.transform.position, source = source,
                });
            }
        }
        if (ticksLeft <= 0 || target == null)
            Destroy(this);
    }
}
