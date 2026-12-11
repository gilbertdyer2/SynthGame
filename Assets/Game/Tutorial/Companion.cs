using UnityEngine;

// The music box as it travels with you through the tutorial: it drives over the stretch's walk
// map (a walking-distance field toward wherever it is going, so it takes the ramps and doors you
// would), faster than you walk. When it leads it keeps looking back: if you fall behind it stops
// and waits. It has no collider at all: it is too low for anything to hit, and never in the way.
// TutorialDirector tells it where to go and how it feels; the rig shows it.
public class Companion : MonoBehaviour
{
    [SerializeField] float speed = 7.4f;
    [Tooltip("Leading: it stops when the player is this far behind, and goes on once they are this close")]
    [SerializeField] float waitBeyond = 8.5f, resumeWithin = 5.5f;

    StretchWorld world;
    WalkMap walk;
    int[] field;
    Vector2 target;
    bool moving, leash, waiting;
    MusicBoxRig.Mode mood = MusicBoxRig.Mode.Idle;
    Vector2 facing = Vector2.down;
    float spin;

    public MusicBoxRig Rig { get; private set; }
    public CompanionVoice Voice { get; private set; }
    public bool Arrived => !moving;
    public bool Waiting => waiting;
    public Vector2 Ground => transform.position;
    public MusicBoxRig.Mode Mood => mood;

    public static Companion Create(StretchWorld world, Vector2 ground) {
        var go = new GameObject("Music Box");
        go.transform.position = new Vector3(ground.x, ground.y, 0f);
        var rig = RuntimeActor.Attach<MusicBoxRig>(go);
        var c = go.AddComponent<Companion>();
        c.Rig = rig;
        c.world = world;
        c.walk = world.Stretch.walk;
        StandOnGround.Ensure(go);
        c.Voice = go.AddComponent<CompanionVoice>();
        c.Voice.Note += c.OnNote;
        return c;
    }

    void OnNote(int index) {
        Rig.notes++;
        Rig.sinceNote = 0f;
    }

    public void Place(Vector2 ground) {
        transform.position = new Vector3(ground.x, ground.y, 0f);
        moving = false;
        waiting = false;
        if (TryGetComponent(out StandOnGround stand)) stand.Snap();
    }

    // Drives to a ground point. Leashed, it waits whenever the player falls behind.
    public void GoTo(Vector2 ground, bool leashed) {
        target = ground;
        leash = leashed;
        waiting = false;
        Vector2 local = ground - (Vector2)world.transform.position;
        field = walk.Reach(local, 1);
        moving = Vector2.Distance(Ground, ground) > 0.2f;
    }

    public void Stop() {
        moving = false;
        waiting = false;
    }

    public void SetMood(MusicBoxRig.Mode next) {
        mood = next;
        if (next == MusicBoxRig.Mode.Joy) spin = 0f;
    }

    public void Look(Vector2 point) {
        Vector2 d = point - Ground;
        if (d.sqrMagnitude > 0.01f) facing = d.normalized;
    }

    void Update() {
        float dt = Time.deltaTime;
        PlayerController player = PlayerController.Instance;
        bool driving = false;
        if (moving) {
            if (leash && player != null) {
                // it only waits for someone who is behind it: when you are already nearer to where
                // it is going, it hurries after you instead
                Vector2 you = player.transform.position;
                float gap = Vector2.Distance(you, Ground);
                bool ahead = Vector2.Distance(Ground, target) < Vector2.Distance(you, target);
                if (!ahead) waiting = false;
                else if (!waiting && gap > waitBeyond) waiting = true;
                else if (waiting && gap < resumeWithin) waiting = false;
            }
            if (waiting) {
                if (player != null) Look(player.transform.position);
            } else {
                driving = Drive(dt);
            }
        }

        MusicBoxRig.Mode show = mood;
        if (mood != MusicBoxRig.Mode.Off && mood != MusicBoxRig.Mode.Fear && driving)
            show = MusicBoxRig.Mode.Drive;
        if (show == MusicBoxRig.Mode.Joy) {
            // it turns on the spot as it bounces
            spin += dt * 9f;
            Rig.Facing = new Vector2(Mathf.Sin(spin), Mathf.Cos(spin));
        } else {
            Rig.Facing = facing;
        }
        Rig.mode = show;
    }

    // One step along the distance field; returns true while it is moving
    bool Drive(float dt) {
        Vector2 at = Ground;
        float left = Vector2.Distance(at, target);
        if (left < 0.12f) {
            moving = false;
            return false;
        }
        Vector2 aim = Aim(at);
        Vector2 to = aim - at;
        float step = Mathf.Min(speed * Mathf.Clamp(left / 1.2f, 0.35f, 1f) * dt, left);
        if (to.sqrMagnitude < 1e-6f) to = target - at;
        Vector2 dir = to.normalized;
        Vector2 next = at + dir * step;
        transform.position = new Vector3(next.x, next.y, 0f);
        Rig.roll += step / MusicBoxRig.WheelRadius;
        facing = Vector2.Lerp(facing, dir, 1f - Mathf.Exp(-dt * 16f)).normalized;
        return true;
    }

    // Where to steer: a few cells down the distance field from here
    Vector2 Aim(Vector2 at) {
        Vector2 origin = world.transform.position;
        return walk.Toward(field, at - origin, target - origin) + origin;
    }
}
