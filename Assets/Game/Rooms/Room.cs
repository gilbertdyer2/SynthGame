using System;
using System.Collections.Generic;
using UnityEngine;

// One combat room: spawns its waves in order (each after the previous is defeated) and
// opens its exit door once the last wave is cleared. Spawn positions are local to the
// room; select the room in the Scene view to see them (one colour per wave).
public class Room : MonoBehaviour
{
    public enum Phase { Idle, Starting, Fighting, Cleared }

    [Serializable]
    public class SpawnEntry
    {
        public GameObject prefab;
        public Vector2 position;
    }

    [Serializable]
    public class Wave
    {
        public List<SpawnEntry> spawns = new List<SpawnEntry>();
    }

    [SerializeField] string displayName = "Room";
    [Tooltip("Interior size, centred on this transform")]
    [SerializeField] Vector2 size = new Vector2(24f, 16f);
    [Tooltip("Centre of the interior relative to this transform (voxel rooms aren't centred on it)")]
    [SerializeField] Vector2 boundsOffset;
    [SerializeField] Transform entryPoint;
    [SerializeField] RoomDoor exitDoor;
    [SerializeField] List<Wave> waves = new List<Wave>();

    [Header("Pacing")]
    [SerializeField] float startDelay = 0.8f;
    [SerializeField] float waveDelay = 0.9f;
    [SerializeField] float spawnTelegraphTime = 0.8f;
    [Tooltip("Spawn points this close to the player are mirrored across the room")]
    [SerializeField] float spawnKeepAway = 3f;

    [Header("Navigation")]
    [SerializeField] float navCellSize = 0.5f;
    [SerializeField] float navClearance = 0.35f;

    readonly List<Enemy> alive = new List<Enemy>();
    readonly List<Telegraph> pendingMarkers = new List<Telegraph>();
    float timer;
    int pendingSpawns;
    float navRefresh;

    public string DisplayName => displayName;
    public Vector2 Size => size;
    public Vector2 EntryPosition => entryPoint != null ? (Vector2)entryPoint.position : (Vector2)transform.position;
    public RoomDoor ExitDoor => exitDoor;
    public IReadOnlyList<Wave> Waves => waves;
    public Phase State { get; private set; }
    public int WaveIndex { get; private set; } = -1;
    public int WaveCount => waves.Count;
    public int AliveCount => alive.Count;
    public RoomNavGrid Nav { get; private set; }
    public Rect Bounds => new Rect((Vector2)transform.position + boundsOffset - size * 0.5f, size);

    public event Action<Room> Cleared;
    public event Action<Room> Entered;

    // Rooms built at runtime (VoxelRoom) describe themselves here instead of in the scene
    public void Configure(string name, Rect localBounds, Transform entry, RoomDoor door, List<Wave> roomWaves) {
        displayName = name;
        size = localBounds.size;
        boundsOffset = localBounds.center;
        entryPoint = entry;
        exitDoor = door;
        waves = roomWaves;
        Nav = null;
    }

    public void Enter() {
        BuildNav();
        State = Phase.Starting;
        timer = startDelay;
        WaveIndex = -1;
        Entered?.Invoke(this);
        if (waves.Count == 0)
            Clear();
    }

    public void BuildNav() {
        if (Nav == null)
            Nav = new RoomNavGrid(Bounds, navCellSize, navClearance);
    }

    // Back to untouched: enemies removed, door locked (lobbies with no waves stay open)
    public void ResetRoom() {
        StopAllCoroutines();
        foreach (var enemy in alive.ToArray()) {
            if (enemy != null)
                Destroy(enemy.gameObject);
        }
        alive.Clear();
        foreach (var marker in pendingMarkers) {
            if (marker != null)
                marker.Remove();
        }
        pendingMarkers.Clear();
        pendingSpawns = 0;
        WaveIndex = -1;
        State = Phase.Idle;
        if (exitDoor != null) {
            if (waves.Count == 0)
                exitDoor.Open();
            else
                exitDoor.Close();
        }
    }

    // Debug: defeat everything currently in the room
    public void KillAll() {
        foreach (var enemy in alive.ToArray()) {
            if (enemy != null)
                enemy.Kill();
        }
    }

    void Start() {
        if (exitDoor != null && waves.Count == 0)
            exitDoor.Open();
    }

    void Update() {
        if (State == Phase.Starting || State == Phase.Fighting) {
            if (Nav != null && PlayerController.Instance != null) {
                navRefresh -= Time.deltaTime;
                if (navRefresh <= 0f) {
                    navRefresh = 0.15f;
                    Nav.SetTarget(PlayerController.Instance.transform.position);
                }
            }
        }

        switch (State) {
            case Phase.Starting:
                timer -= Time.deltaTime;
                if (timer <= 0f) {
                    State = Phase.Fighting;
                    SpawnWave(0);
                }
                break;

            case Phase.Fighting:
                if (pendingSpawns > 0 || alive.Count > 0)
                    break;
                if (WaveIndex + 1 >= waves.Count) {
                    Clear();
                    break;
                }
                timer -= Time.deltaTime;
                if (timer <= 0f)
                    SpawnWave(WaveIndex + 1);
                break;
        }
    }

    void SpawnWave(int index) {
        WaveIndex = index;
        timer = waveDelay;
        foreach (var entry in waves[index].spawns) {
            if (entry.prefab != null)
                StartCoroutine(SpawnAfterTelegraph(entry.prefab, SpawnPosition(entry.position)));
        }
    }

    Vector2 SpawnPosition(Vector2 local) {
        Vector2 world = (Vector2)transform.position + local;
        var player = PlayerController.Instance;
        if (player != null && Vector2.Distance(world, player.transform.position) < spawnKeepAway) {
            Vector2 mirrored = (Vector2)transform.position + boundsOffset * 2f - local;
            if (!Obstacles.OverlapCircle(mirrored, 0.6f) && Vector2.Distance(mirrored, player.transform.position) >= spawnKeepAway)
                return mirrored;
        }
        return world;
    }

    System.Collections.IEnumerator SpawnAfterTelegraph(GameObject prefab, Vector2 position) {
        pendingSpawns++;
        var marker = Telegraph.Disc(position, 0.7f, new Color(1f, 0.85f, 0.4f, 0.8f));
        pendingMarkers.Add(marker);
        for (float t = 0f; t < spawnTelegraphTime; t += Time.deltaTime) {
            marker.SetProgress(t / spawnTelegraphTime);
            yield return null;
        }
        pendingMarkers.Remove(marker);
        marker.Remove();
        pendingSpawns--;

        var go = Instantiate(prefab, position, Quaternion.identity, transform);
        var enemy = go.GetComponent<Enemy>();
        if (enemy == null) {
            Debug.LogWarning(name + ": spawn prefab " + prefab.name + " has no Enemy component");
            yield break;
        }
        enemy.Room = this;
        enemy.Died += OnEnemyDied;
        alive.Add(enemy);
        Fx.Ring(position, 1f, new Color(1f, 0.9f, 0.6f, 0.8f), 0.3f, 0.08f);
    }

    void OnEnemyDied(Enemy enemy) {
        alive.Remove(enemy);
    }

    void Clear() {
        State = Phase.Cleared;
        if (exitDoor != null)
            exitDoor.Open();
        Cleared?.Invoke(this);
    }

    void OnDrawGizmos() {
        Gizmos.color = new Color(1f, 1f, 1f, 0.25f);
        Gizmos.DrawWireCube(Bounds.center, size);
        if (entryPoint != null) {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(entryPoint.position, 0.5f);
        }
    }

    static readonly Color[] WaveColors = { Color.yellow, new Color(1f, 0.5f, 0f), Color.red, Color.magenta };

    void OnDrawGizmosSelected() {
        for (int w = 0; w < waves.Count; w++) {
            Gizmos.color = WaveColors[w % WaveColors.Length];
            foreach (var entry in waves[w].spawns)
                Gizmos.DrawWireSphere((Vector2)transform.position + entry.position, 0.4f + 0.1f * w);
        }
    }
}
