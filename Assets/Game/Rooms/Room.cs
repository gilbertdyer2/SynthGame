using System;
using System.Collections.Generic;
using UnityEngine;

// One combat room: spawns its waves in order (each after the previous is defeated) and
// opens its exit door once the last wave is cleared. Spawn positions are local to the
// room; select the room in the Scene view to see them (one colour per wave).
// With GameSettings.DormantEnemies (the default) the first wave is already standing in the room,
// dormant, before the fight starts (Prepare; starting the room wakes it), and later waves walk in
// through the room's entrances from out of sight instead of appearing on a telegraph.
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
    [Tooltip("Seconds between enemies of a wave that walks in through the same entrance")]
    [SerializeField] float walkInGap = 0.45f;

    [Header("Navigation")]
    [SerializeField] float navCellSize = 0.5f;
    [SerializeField] float navClearance = 0.35f;

    // A way into the room that a later wave can walk in by
    public struct Entrance
    {
        // Ground points: where enemies gather out of sight, and just inside the room
        public Vector2 outside, inside;
        // What seals it during the fight (walked through on the way in)
        public Collider2D[] gates;
    }

    readonly List<Entrance> entrances = new List<Entrance>();
    bool prepared;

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

    public bool Prepared => prepared;
    public IReadOnlyList<Entrance> Entrances => entrances;
    public IReadOnlyList<Enemy> Alive => alive;

    public event Action<Room> Cleared;
    public event Action<Room> Entered;
    // The fight begins: the first wave wakes (or spawns)
    public event Action<Room> Started;

    public void SetEntrances(IEnumerable<Entrance> list) {
        entrances.Clear();
        if (list != null) entrances.AddRange(list);
    }

    // Stands the first wave in the room, dormant, before anyone has walked in
    public void Prepare() {
        if (prepared || State != Phase.Idle || waves.Count == 0 || !GameSettings.DormantEnemies)
            return;
        prepared = true;
        foreach (var entry in waves[0].spawns) {
            if (entry.prefab == null) continue;
            Enemy enemy = Spawn(entry.prefab, SpawnPosition(entry.position));
            if (enemy != null) {
                enemy.SetDormant(true);
                enemy.LookToward(EntryPosition);
            }
        }
    }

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
        Prepare();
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
        prepared = false;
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
                    if (prepared) {
                        // the wave that was waiting wakes
                        WaveIndex = 0;
                        timer = waveDelay;
                        foreach (Enemy enemy in alive) {
                            if (enemy != null) enemy.SetDormant(false);
                        }
                    } else {
                        SpawnWave(0);
                    }
                    Started?.Invoke(this);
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
        bool walkIn = GameSettings.DormantEnemies && entrances.Count > 0;
        var queued = new int[Mathf.Max(1, entrances.Count)];
        foreach (var entry in waves[index].spawns) {
            if (entry.prefab == null)
                continue;
            if (walkIn) {
                int e = NearestEntrance((Vector2)transform.position + entry.position);
                StartCoroutine(SpawnWalkingIn(entry.prefab, entrances[e], queued[e]++));
            } else {
                StartCoroutine(SpawnAfterTelegraph(entry.prefab, SpawnPosition(entry.position)));
            }
        }
    }

    int NearestEntrance(Vector2 point) {
        int best = 0;
        float bd = float.MaxValue;
        for (int i = 0; i < entrances.Count; i++) {
            float d = (entrances[i].inside - point).sqrMagnitude;
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    // A later wave comes from out of sight beyond an entrance, one after another
    System.Collections.IEnumerator SpawnWalkingIn(GameObject prefab, Entrance entrance, int place) {
        pendingSpawns++;
        yield return new WaitForSeconds(place * walkInGap);
        pendingSpawns--;
        Vector2 inward = (entrance.inside - entrance.outside).normalized, side = new Vector2(-inward.y, inward.x);
        Vector2 target = entrance.inside + inward * (0.6f + 0.5f * (place % 3)) + side * (((place + 1) % 3) - 1) * 0.7f;
        Enemy enemy = Spawn(prefab, entrance.outside);
        if (enemy != null)
            enemy.WalkIn(target, entrance.gates);
    }

    Enemy Spawn(GameObject prefab, Vector2 position) {
        var go = Instantiate(prefab, position, Quaternion.identity, transform);
        var enemy = go.GetComponent<Enemy>();
        if (enemy == null) {
            Debug.LogWarning(name + ": spawn prefab " + prefab.name + " has no Enemy component");
            return null;
        }
        enemy.Room = this;
        enemy.Died += OnEnemyDied;
        alive.Add(enemy);
        return enemy;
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

        if (Spawn(prefab, position) == null)
            yield break;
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
