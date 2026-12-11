using System.Collections.Generic;
using UnityEngine;

// Everything interactive in the tutorial's stretch, made from the data the generator left
// (Stretch.props and Stretch.doors): stone doors, the bookcases and smaller things that break,
// bells, practice targets, the two module pickups, the checkpoint's pipes, and the named points
// the director steers by. Built in edit mode too (previews, stills): only the looks then.
public class TutorialSet
{
    public readonly Dictionary<int, StoneDoor> doors = new Dictionary<int, StoneDoor>();
    public readonly List<Breakable> bookcases = new List<Breakable>();
    public readonly List<Breakable> breakables = new List<Breakable>();
    public readonly List<Chime> arcadeBells = new List<Chime>();
    public readonly List<Chime> triad = new List<Chime>();
    public readonly List<PracticeTarget> targets = new List<PracticeTarget>();
    public readonly Dictionary<string, ModulePickup> pickups = new Dictionary<string, ModulePickup>();
    public SentryLane lane;
    // Signs (ground point, text) and the camp's door back into the city
    public readonly List<(Vector3 world, string text)> signs = new List<(Vector3, string)>();
    public Vector2? cityDoor;
    public Transform root;

    readonly Dictionary<string, Vector2> marks = new Dictionary<string, Vector2>();
    StretchWorld world;

    static readonly string[] BookcaseStages = { "rk/bookcase0", "rk/bookcase1", "rk/bookcase2", "rk/bookcase3" };
    public const int BookcaseHits = 10, SmallHits = 2;

    public static TutorialSet Build(StretchWorld world) {
        var set = new TutorialSet { world = world };
        Stretch st = world.Stretch;
        var rootGo = new GameObject("Tutorial");
        rootGo.transform.SetParent(world.transform, false);
        set.root = rootGo.transform;

        foreach (GenDoor d in st.doors)
            set.doors[d.room] = StoneDoor.Create(world, d, set.root);

        var wood = new Color(0.55f, 0.36f, 0.22f);
        var pipes = new List<GenProp>();
        GenProp laneProp = null;
        foreach (GenProp p in st.props) {
            Vector3 at = world.ToWorld(p.x, p.y, p.z);
            StretchRoom R = p.room >= 0 && p.room < st.rooms.Count ? st.rooms[p.room] : null;
            switch (p.kind) {
                case "mark":
                    set.marks[(R != null ? R.type : "") + "/" + p.tag] = world.ToGround(p.x, p.y);
                    break;
                case "bookcase": {
                    // 1.4 m wide across the way the room is walked, half a metre deep
                    Vector2 size = R != null && R.axis == 'x' ? new Vector2(0.5f, 1.4f) : new Vector2(1.4f, 0.5f);
                    set.bookcases.Add(Breakable.Create(world, set.root, at, BookcaseStages, "rk/bookHeap", BookcaseHits, size, p.tag, wood));
                    break;
                }
                case "breakable":
                    set.breakables.Add(Breakable.Create(world, set.root, at, new[] { "rk/" + p.tag }, "", SmallHits, new Vector2(0.5f, 0.5f), p.tag, p.tag == "pot" ? new Color(0.72f, 0.42f, 0.3f) : wood));
                    break;
                case "bell": {
                    Chime chime = Chime.Create(world, set.root, at, p.tag, p.n);
                    (p.tag == "triad" ? set.triad : set.arcadeBells).Add(chime);
                    break;
                }
                case "target":
                    set.targets.Add(PracticeTarget.Create(world, set.root, at));
                    break;
                case "pickup":
                    set.pickups[p.tag] = ModulePickup.Create(world, set.root, at, p.tag);
                    break;
                case "sign":
                    set.signs.Add((at, p.tag));
                    break;
                case "danger":
                    DangerSign.Create(set.root, at);
                    set.signs.Add((at, p.tag));
                    break;
                case "cityDoor":
                    set.cityDoor = world.ToGround(p.x, p.y);
                    break;
                case "pipe":
                    pipes.Add(p);
                    break;
                case "lane":
                    laneProp = p;
                    break;
            }
        }
        if (laneProp != null)
            set.lane = SentryLane.Create(world, set.root, laneProp, pipes);
        set.arcadeBells.Sort((a, b) => a.Number.CompareTo(b.Number));
        set.triad.Sort((a, b) => a.Number.CompareTo(b.Number));
        return set;
    }

    // A named point in a room of this type (world ground)
    public bool TryMark(string roomType, string tag, out Vector2 ground) => marks.TryGetValue(roomType + "/" + tag, out ground);

    public Vector2 Mark(string roomType, string tag) {
        if (marks.TryGetValue(roomType + "/" + tag, out Vector2 ground))
            return ground;
        StretchRoom R = RoomOfType(roomType);
        return R != null ? world.FloorPointIn(R) : (Vector2)world.transform.position;
    }

    public StretchRoom RoomOfType(string type) {
        Stretch st = world.Stretch;
        foreach (int i in st.chain) {
            if (st.rooms[i].type == type) return st.rooms[i];
        }
        return null;
    }

    // The stone door that closes the way out of a room of this type (null when the way is open)
    public StoneDoor DoorOutOf(string roomType) {
        StretchRoom R = RoomOfType(roomType);
        return R != null && doors.TryGetValue(R.index, out StoneDoor door) ? door : null;
    }

    public bool BookcasesBroken {
        get {
            foreach (Breakable b in bookcases) {
                if (!b.Broken) return false;
            }
            return bookcases.Count > 0;
        }
    }
}
