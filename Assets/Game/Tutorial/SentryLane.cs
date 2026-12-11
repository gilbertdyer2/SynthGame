using System.Collections.Generic;
using UnityEngine;

// The checkpoint on the tutorial's bridge: a row of sentry pipes at the far end firing volleys
// side by side back down the deck. There is no way between the shots, so the way through is the
// dash. A shot that touches you costs nothing: the screen fades and you are back at the start of
// the deck. Once you are past the row the pipes fall asleep.
public class SentryLane : MonoBehaviour
{
    [SerializeField] float period = 1.55f, breath = 0.5f;
    [SerializeField] float shotSpeed = 7.5f, shotRadius = 0.36f;

    readonly List<SentryPipeRig> pipes = new List<SentryPipeRig>();
    readonly List<Vector2> muzzles = new List<Vector2>();
    Rect zone;
    Vector2 fireDirection, row;
    float length, clock, recoil;
    bool resetting;

    public Vector2 ResetPoint { get; private set; }
    // The player is beyond the pipes: the lesson is over
    public bool Passed { get; private set; }
    public int Resets { get; private set; }
    public int Volleys { get; private set; }
    public Vector2 Forward => -fireDirection;
    public float Length => length;
    public IReadOnlyList<SentryPipeRig> Pipes => pipes;

    // `lane`: the "lane" prop (its rect is the deck under fire, its point where a hit puts you back)
    public static SentryLane Create(StretchWorld world, Transform parent, GenProp lane, List<GenProp> pipeProps) {
        var go = new GameObject("Sentry Lane");
        go.transform.SetParent(parent, false);
        var l = go.AddComponent<SentryLane>();
        Vector2 a = world.ToGround(lane.rect.x0, lane.rect.y1), b = world.ToGround(lane.rect.x1, lane.rect.y0);
        l.zone = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        l.fireDirection = GenSpace.ToGround(lane.dx, lane.dy).normalized;
        l.ResetPoint = world.ToGround(lane.x, lane.y);
        l.length = Mathf.Abs(Vector2.Dot(l.zone.size, l.fireDirection));
        foreach (GenProp p in pipeProps) {
            Vector2 ground = world.ToGround(p.x, p.y);
            var pipe = new GameObject("Sentry Pipe " + p.n);
            pipe.transform.SetParent(go.transform, false);
            pipe.transform.position = new Vector3(ground.x, ground.y, world.transform.position.z - p.z);
            SentryPipeRig rig = RuntimeActor.Attach<SentryPipeRig>(pipe);
            rig.Facing = l.fireDirection;
            rig.PoseInEditor(l.fireDirection, 0);
            l.pipes.Add(rig);
            l.muzzles.Add(ground + l.fireDirection * SentryPipeRig.MuzzleForward);
            l.row += ground;
        }
        if (l.pipes.Count > 0) l.row /= l.pipes.Count;
        return l;
    }

    void Update() {
        PlayerController player = PlayerController.Instance;
        float dt = Time.deltaTime;
        recoil = Mathf.MoveTowards(recoil, 0f, dt * 4f);
        bool active = false;
        if (player != null && !Passed) {
            Vector2 at = player.transform.position;
            if (Vector2.Dot(at - row, Forward) > 0.7f && !player.IsDead)
                Passed = true;
            // it is already firing as you come up to the deck
            float along = Vector2.Dot(at - row, fireDirection);
            float across = Mathf.Abs(Vector2.Dot(at - row, new Vector2(-fireDirection.y, fireDirection.x)));
            active = !Passed && along > -0.7f && along < length + 9f && across < zone.size.magnitude;
        }
        float charge = 0f;
        if (active && !resetting) {
            clock += dt;
            charge = Mathf.Clamp01((clock - (period - breath)) / breath);
            if (clock >= period) {
                clock = 0f;
                Fire();
            }
        } else if (!active) {
            clock = Mathf.Min(clock, period - breath);
        }
        foreach (SentryPipeRig rig in pipes) {
            rig.charge = charge;
            rig.recoil = recoil;
            rig.asleep = Passed;
        }
    }

    void Fire() {
        Volleys++;
        recoil = 1f;
        var colour = new Color(1f, 0.25f, 0.2f);
        for (int i = 0; i < pipes.Count; i++) {
            EnemyProjectile shot = EnemyProjectile.Fire(muzzles[i], fireDirection * shotSpeed, 0f, shotRadius, colour, pipes[i].gameObject, SentryPipeRig.MuzzleHeight);
            shot.Lifetime = (length + 1.5f) / shotSpeed;
            shot.TouchedPlayer = Touched;
        }
    }

    // A hit: a short fade and back to the start of the deck, nothing lost
    void Touched(PlayerController player) {
        if (resetting || Passed)
            return;
        resetting = true;
        Resets++;
        System.Action back = () => {
            EnemyProjectile.ClearAll();
            player.Teleport(ResetPoint);
            clock = -0.6f;
            resetting = false;
        };
        RunManager run = RunManager.Instance;
        if (run != null && run.isActiveAndEnabled) run.FadeThrough(back);
        else back();
    }
}
