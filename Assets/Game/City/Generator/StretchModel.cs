using System;
using System.Collections.Generic;
using UnityEngine;

// The generator's output: one stretch of the climb as plain data (rooms, connectors, boxes,
// sprites, lights, wires, spawns). Pure C#, no scene objects, so it is EditMode-testable and the
// same data drives the game (StretchWorld), the editor preview and the tests.
//
// Generator space is the Room Kit mock's (tools/room_kit/gen.js): x, y on the floor in metres,
// z up. The camera looks from +x +y, so back edges (x0 / y0) are the top of the screen and front
// edges (x1 / y1) the bottom. The game's world is (x, -y) with height -Z: use ToWorld / ToGround.
public static class GenSpace
{
    public static Vector2 ToGround(float x, float y) => new Vector2(x, -y);
    public static Vector3 ToWorld(float x, float y, float z) => new Vector3(x, -y, -z);
    public static Vector2 FromGround(Vector2 ground) => new Vector2(ground.x, -ground.y);
}

public enum Edge { X0, X1, Y0, Y1 }

public static class Edges
{
    public static bool AlongY(Edge e) => e == Edge.X0 || e == Edge.X1;
    public static bool IsBack(Edge e) => e == Edge.X0 || e == Edge.Y0;
    public static Edge Back(char axis) => axis == 'x' ? Edge.X0 : Edge.Y0;
    public static Edge Front(char axis) => axis == 'x' ? Edge.X1 : Edge.Y1;
}

[Serializable]
public struct GRect
{
    public float x0, y0, x1, y1;
    public GRect(float x0, float y0, float x1, float y1) { this.x0 = x0; this.y0 = y0; this.x1 = x1; this.y1 = y1; }
    public float Width => x1 - x0;
    public float Depth => y1 - y0;
    public float Cx => (x0 + x1) * 0.5f;
    public float Cy => (y0 + y1) * 0.5f;
    public bool Contains(float x, float y, float margin = 0f) => x >= x0 - margin && x <= x1 + margin && y >= y0 - margin && y <= y1 + margin;
    public bool Overlaps(GRect b, float m) => x0 < b.x1 + m && x1 > b.x0 - m && y0 < b.y1 + m && y1 > b.y0 - m;
    public override string ToString() => $"[{x0:0.##},{y0:0.##} .. {x1:0.##},{y1:0.##}]";
}

// Something in a room that matters for walking: Reserve only keeps other features away,
// Low stops feet (shots pass over), Tall stops feet and shots
public enum BlockKind : byte { Reserve, Low, Tall }

public struct Blocker
{
    public GRect rect;
    public BlockKind kind;
    public Blocker(GRect rect, BlockKind kind) { this.rect = rect; this.kind = kind; }
}

public class Opening
{
    public Edge edge;
    public float a0, a1;
    public int conn = -1;
}

// A stretch of floor with a height: ledge and stair-hall segments along the room's axis.
// float.NaN = a flight that rises from the previous segment to the next.
public struct Seg
{
    public float a, b, z;
    public Seg(float a, float b, float z) { this.a = a; this.b = b; this.z = z; }
    public bool Flight => float.IsNaN(z);
}

public class HeightRect
{
    public GRect rect;
    public float z;
}

public class StretchRoom
{
    public int index;
    public string type;
    public RoomTypeDef def;
    public float z;
    public float zTop = float.NaN;
    public float L, W, scale = 1f, rise;
    public float x0, y0, x1, y1;
    public char axis = 'x';
    public readonly List<Opening> open = new List<Opening>();
    public readonly List<Blocker> obs = new List<Blocker>();
    public readonly List<GRect> low = new List<GRect>();       // channels (water)
    public readonly List<GRect> bridges = new List<GRect>();
    public List<HeightRect> roofs, planks;
    public List<Seg> segs;
    public Func<float, float, float?> floor;                    // custom floor height (carve, rooftops, ledge...)
    public Func<Edge, float> wallCap;
    public GRect? notch;
    public string notchKind;
    public string wallFace;
    public bool lampsLit;
    public float lit;
    public bool indoor, closable;
    public float roofH;
    public string feature = "";
    public Vector2? entryPt;
    public Edge entryEdge = Edge.X1;
    public bool flatExit, side, optional, rejoin, run, deadEnd, spine, voidBelow, warm;
    public string branch = "";
    public Edge? view;
    public int sideOf = -1, gateBy = -1;
    public char waterAxis;
    public Vector2? piano;
    public RoomLayout variant;
    public bool variantSwap;
    // Open country (the tutorial's meadow and camp): no city round it, and nothing but sky beyond its cliff edges
    public bool wild;
    public List<Edge> cliffs;
    // True where the room has no floor (past a cliff's edge)
    public Func<float, float, bool> noFloor;
    // Where the music box waits out a fight in this room (generator space)
    public Vector2? hide;

    public GRect Rect => new GRect(x0, y0, x1, y1);
    public float ZExit => float.IsNaN(zTop) ? z : zTop;
    public bool Combat => def != null && def.combat && type != "landing";
    public void SetRect(GRect r) { x0 = r.x0; y0 = r.y0; x1 = r.x1; y1 = r.y1; }
}

public class StretchConn
{
    public int k;
    public char axis;
    public int from, to;
    public float s, open, g, zFrom, zTo;
    public string kind;      // stairs, landing, ramp, level, down, door, alley
    public GRect stair;
    public float alleyLen;
}

[Serializable]
public class GenBox
{
    public float x0, y0, z0, x1, y1, z1;
    public string top, sx, sy;          // tile names, or facade family names (facade, facadeWarm, ...)
    public float wins = 0.35f;          // share of facade cells with a window
    public float lit;                   // share of windows that are lit
    public bool shops;                  // ground-floor shopfronts in the 2.25 m above street level
    public float shopZ = float.NaN;     // street level for the shopfronts (NaN = the box's bottom)
    public float vines;
    public bool grime = true;
    public int seed = -1;
    public bool noShadow, shadowOnly, pool, dark;
    // Openable geometry: -1 = always there; otherwise the id of an indoor room (its index) or
    // an alley (1000 + connector) and whether this box is that shape's open (cut-away) version
    public int vis = -1;
    public bool visOpen;
    public int room = -1;

    public GenBox Clone() => (GenBox)MemberwiseClone();
    public GenBox At(GRect r) { x0 = r.x0; y0 = r.y0; x1 = r.x1; y1 = r.y1; return this; }
}

[Serializable]
public class GenSprite
{
    public string k;
    public float x, y, z;
    public int w, h;            // trees and bushes: size in sprite pixels
    public string style;
    public int seed;
    public bool hang;
    public bool lit = true;
    public float dz = 0.3f;
    public int vis = -1;
    public bool visOpen;
}

[Serializable]
public class GenLight
{
    public float x, y, z;
    public Vector3 color;
    public float intensity, radius;
    public bool flicker;
    // a street lamp's light: it burns or not with the time of day (StretchWorld)
    public bool lamp;
}

[Serializable]
public class GenWire
{
    public Vector3 from, to;    // generator space
    public float sag;
    public string color = "tw1";
}

// Something the level places that isn't plain geometry: an interactive prop (bookcase, bell, practice
// target, sentry pipe), a module pickup, or a named point a script uses (the tutorial's marks)
[Serializable]
public class GenProp
{
    public string kind;
    public float x, y, z;
    // The way it faces, or for a rectangle its far corner (generator space)
    public float dx, dy;
    public int room = -1;
    public int n;
    public string tag = "";
    // An area it covers (the checkpoint's lane)
    public GRect rect;
}

// A stone door across one of a room's back openings (the tutorial's music box opens these)
[Serializable]
public class GenDoor
{
    public int room;
    public Edge edge;
    public float a0, a1, z;
    public int conn = -1;
}

[Serializable]
public class GenSpawn
{
    public EnemyKind kind;
    public float x, y, z;
    public int room, wave;
}

public class CityCell
{
    public float t;
    public bool onLevel;
    public List<GRect> parts = new List<GRect>();
    public GRect? building;
    public GRect? block;
}

// The finished stretch
public class Stretch
{
    public StretchSettings settings;
    public AreaDef area;
    public readonly List<StretchRoom> rooms = new List<StretchRoom>();
    public readonly List<StretchConn> conns = new List<StretchConn>();
    public readonly List<GenBox> boxes = new List<GenBox>();
    public readonly List<GenSprite> sprites = new List<GenSprite>();
    public readonly List<GenLight> lights = new List<GenLight>();
    public readonly List<GenWire> wires = new List<GenWire>();
    public readonly List<GenSpawn> spawns = new List<GenSpawn>();
    public readonly List<GenProp> props = new List<GenProp>();
    public readonly List<GenDoor> doors = new List<GenDoor>();
    // The tutorial's rooms in the order you walk them (empty for a generated climb)
    public readonly List<int> chain = new List<int>();
    // Where the run begins when there is no arrival landing (the tutorial starts inside its meadow)
    public Vector2? startOverride;
    public readonly List<CityCell> plan = new List<CityCell>();
    public readonly List<VoxelStamp> stamps = new List<VoxelStamp>();
    public readonly List<string> notes = new List<string>();
    public WalkMap walk;
    // Where the run begins: a small landing in front of the first room
    public StretchRoom arrival;
    public Vector2 StartPoint {
        get {
            if (startOverride.HasValue) return startOverride.Value;
            StretchRoom r = arrival ?? (rooms.Count > 0 ? rooms[0] : null);
            if (r == null) return Vector2.zero;
            return r == arrival ? new Vector2(r.Rect.Cx, r.Rect.Cy) : r.entryPt ?? new Vector2(r.Rect.Cx, r.Rect.Cy);
        }
    }

    public GRect Bounds {
        get {
            var b = new GRect(1e9f, 1e9f, -1e9f, -1e9f);
            foreach (StretchRoom r in rooms) {
                b.x0 = Mathf.Min(b.x0, r.x0); b.y0 = Mathf.Min(b.y0, r.y0);
                b.x1 = Mathf.Max(b.x1, r.x1); b.y1 = Mathf.Max(b.y1, r.y1);
            }
            return b;
        }
    }

    // The room the run ends in (the area's big fight), or the last room
    public StretchRoom Finale {
        get {
            for (int i = rooms.Count - 1; i >= 0; i--) {
                if (rooms[i].def != null && rooms[i].def.end)
                    return rooms[i];
            }
            return rooms.Count > 0 ? rooms[rooms.Count - 1] : null;
        }
    }

    public int WavesIn(int room) {
        int n = 0;
        foreach (GenSpawn s in spawns) {
            if (s.room == room)
                n = Mathf.Max(n, s.wave + 1);
        }
        return n;
    }
}
