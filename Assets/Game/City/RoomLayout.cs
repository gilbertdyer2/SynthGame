using System;
using System.Collections.Generic;
using UnityEngine;

// One room as data: voxels for the structure, free-form detail boxes for thin things and
// far scenery, props, lights, wires, enemy spawns per wave, where the player enters and where
// the exit is. Positions are in metres relative to the room's origin (x, y on the ground, z
// = height up). Edit with SynthGame > City > Room Editor; VoxelRoom builds the room from it.
[CreateAssetMenu(menuName = "SynthGame/Room Layout", fileName = "RoomLayout")]
public class RoomLayout : ScriptableObject
{
    [Serializable]
    public class DetailBox
    {
        public Vector3 min;
        public Vector3 max;
        public string top;
        public string sideX;
        public string sideY;
        [Range(0f, 1f)] public float vines;
        [Tooltip("Adds a collider (obstacle) under the box")]
        public bool solid;
    }

    [Serializable]
    public class Prop
    {
        public string sprite;
        public Vector3 position;
        [Tooltip("Hangs from its position instead of standing on it (lanterns, laundry)")]
        public bool hanging;
        [Tooltip("Blocks movement and shots (uses the sprite's solid radius)")]
        public bool solid;
    }

    [Serializable]
    public class PointLight
    {
        public Vector3 position;
        public Vector3 color = new Vector3(1f, 0.76f, 0.48f);
        public float intensity = 1.6f;
        public float radius = 2.6f;
        public bool flicker;
    }

    [Serializable]
    public class Wire
    {
        public Vector3 from;
        public Vector3 to;
        public float sag = 0.5f;
    }

    [Serializable]
    public class Spawn
    {
        public EnemyKind kind;
        [Tooltip("0 = first wave")]
        public int wave;
        public Vector2 position;
    }

    public string displayName = "Room";
    [Tooltip("Name of the tier preset the look was taken from (informational)")]
    public string tier = "";
    public TierLook look = new TierLook();

    [Header("Voxels")]
    [SerializeField] Vector3Int gridMin;
    [SerializeField] Vector3Int gridSize;
    [SerializeField, HideInInspector] byte[] voxels = new byte[0];

    [Header("Contents")]
    public List<DetailBox> boxes = new List<DetailBox>();
    public List<Prop> props = new List<Prop>();
    public List<PointLight> lights = new List<PointLight>();
    public List<Wire> wires = new List<Wire>();
    public List<Spawn> spawns = new List<Spawn>();

    [Header("Markers")]
    public Vector2 playerStart;
    public Vector2 exitPosition = new Vector2(4f, 0f);
    [Tooltip("Degrees; 0 = the door spans the y axis")]
    public float exitRotation;
    [Tooltip("No exit door (dead ends, test rooms)")]
    public bool noExit;

    public Vector3Int GridMin => gridMin;
    public Vector3Int GridSize => gridSize;

    public VoxelGrid LoadGrid() => VoxelGrid.Decode(gridMin, gridSize, voxels);

    public void SaveGrid(VoxelGrid grid) {
        gridMin = grid.Min;
        gridSize = grid.Dimensions;
        voxels = grid.Encode();
    }

    public int WaveCount {
        get {
            int count = 0;
            foreach (Spawn spawn in spawns)
                count = Mathf.Max(count, spawn.wave + 1);
            return count;
        }
    }

    // Layout space (z up) to a local position under the room (height is -Z in the world)
    public static Vector3 ToLocal(Vector3 p) => new Vector3(p.x, p.y, -p.z);
}
