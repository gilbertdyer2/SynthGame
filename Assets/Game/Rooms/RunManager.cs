using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// A linear run: lobby, then each room in order. Taking an open exit door fades to the
// next room; dying or finishing shows a summary and R restarts from the lobby.
// An optional training room sits outside the run (StartTraining; the city demo's launch menu).
public class RunManager : MonoBehaviour
{
    public enum Phase { Playing, Transition, Dead, Complete }

    [SerializeField] PlayerController player;
    [SerializeField] FollowCamera followCamera;
    [Tooltip("In order; the first is the lobby (no waves)")]
    [SerializeField] List<Room> rooms = new List<Room>();
    [SerializeField] float healOnRoomClear = 20f;
    [SerializeField] float fadeTime = 0.25f;
    [SerializeField] KeyCode restartKey = KeyCode.R;
    [Tooltip("Debug: defeat every enemy in the current room")]
    [SerializeField] KeyCode debugKillKey = KeyCode.K;
    [SerializeField] bool debugKeys = true;
    [Tooltip("Optional room outside the run: open floor with training dummies")]
    [SerializeField] Room trainingRoom;

    public static RunManager Instance { get; private set; }

    public Phase State { get; private set; }
    public int RoomIndex { get; private set; }
    public Room CurrentRoom => RoomIndex >= 0 && RoomIndex < rooms.Count ? rooms[RoomIndex] : null;
    public IReadOnlyList<Room> Rooms => rooms;
    // Rooms with waves (lobbies and safe zones don't count)
    public int CombatRoomCount => CombatRoomsThrough(rooms.Count - 1);
    // Which combat room the current one is, counting from 1
    public int CombatIndex => CombatRoomsThrough(RoomIndex);
    public bool IsLastRoom => RoomIndex >= rooms.Count - 1;
    public bool InTraining { get; private set; }
    public bool HasTraining => trainingRoom != null;

    int CombatRoomsThrough(int last) {
        int count = 0;
        for (int i = 0; i <= last && i < rooms.Count; i++) {
            if (rooms[i] != null && rooms[i].WaveCount > 0)
                count++;
        }
        return count;
    }
    public float RunTime { get; private set; }
    public float Fade { get; private set; }
    public float LastHeal { get; private set; }
    public float LastHealTime { get; private set; } = -10f;
    public bool DebugKeys => debugKeys;
    public KeyCode RestartKey => restartKey;
    public KeyCode DebugKillKey => debugKillKey;

    void Awake() {
        Instance = this;
        if (player == null)
            player = FindObjectOfType<PlayerController>();
    }

    void OnEnable() {
        foreach (var room in rooms) {
            if (room == null)
                continue;
            room.Cleared += OnRoomCleared;
            if (room.ExitDoor != null)
                room.ExitDoor.Entered += OnDoorEntered;
        }
        if (player != null)
            player.Died += OnPlayerDied;
    }

    void OnDisable() {
        foreach (var room in rooms) {
            if (room == null)
                continue;
            room.Cleared -= OnRoomCleared;
            if (room.ExitDoor != null)
                room.ExitDoor.Entered -= OnDoorEntered;
        }
        if (player != null)
            player.Died -= OnPlayerDied;
    }

    void Start() {
        StartRun();
    }

    void Update() {
        if (State == Phase.Playing)
            RunTime += Time.deltaTime;

        if ((State == Phase.Dead || State == Phase.Complete) && Input.GetKeyDown(restartKey))
            Restart();
        if (debugKeys && State == Phase.Playing && Input.GetKeyDown(debugKillKey) && CurrentRoom != null)
            CurrentRoom.KillAll();
    }

    void StartRun() {
        InTraining = false;
        RunTime = 0f;
        foreach (var room in rooms)
            room.ResetRoom();
        EnemyProjectile.ClearAll();
        player.Revive();
        GoTo(0);
        State = Phase.Playing;
    }

    public void StartTraining() {
        if (trainingRoom == null)
            return;
        StopAllCoroutines();
        Fade = 0f;
        foreach (var room in rooms)
            room.ResetRoom();
        trainingRoom.ResetRoom();
        EnemyProjectile.ClearAll();
        player.Revive();
        player.InputBlocked = false;
        InTraining = true;
        RoomIndex = -1;
        player.Teleport(trainingRoom.EntryPosition);
        if (followCamera != null)
            followCamera.SnapToTarget();
        trainingRoom.Enter();
        State = Phase.Playing;
    }

    // Back to the first room of the run straight away (the launch menu)
    public void StartCity() {
        StopAllCoroutines();
        Fade = 0f;
        player.InputBlocked = false;
        StartRun();
    }

    public void Restart() {
        StopAllCoroutines();
        StartCoroutine(FadeThen(StartRun));
    }

    void GoTo(int index) {
        RoomIndex = index;
        Room room = rooms[index];
        player.Teleport(room.EntryPosition);
        if (followCamera != null)
            followCamera.SnapToTarget();
        room.Enter();
    }

    void OnDoorEntered() {
        Room room = CurrentRoom;
        if (State != Phase.Playing || room == null || room.ExitDoor == null || !room.ExitDoor.IsOpen)
            return;
        if (RoomIndex + 1 >= rooms.Count) {
            State = Phase.Complete;
            return;
        }
        StartCoroutine(TransitionTo(RoomIndex + 1));
    }

    IEnumerator TransitionTo(int index) {
        State = Phase.Transition;
        player.InputBlocked = true;
        yield return FadeTo(1f);
        EnemyProjectile.ClearAll();
        GoTo(index);
        yield return FadeTo(0f);
        player.InputBlocked = false;
        State = Phase.Playing;
    }

    IEnumerator FadeThen(System.Action action) {
        State = Phase.Transition;
        yield return FadeTo(1f);
        action();
        yield return FadeTo(0f);
    }

    IEnumerator FadeTo(float target) {
        while (!Mathf.Approximately(Fade, target)) {
            Fade = Mathf.MoveTowards(Fade, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime));
            yield return null;
        }
    }

    void OnRoomCleared(Room room) {
        if (room != CurrentRoom || room.WaveCount == 0 || player.IsDead)
            return;
        if (healOnRoomClear > 0f && player.Health != null) {
            player.Health.Heal(healOnRoomClear);
            LastHeal = healOnRoomClear;
            LastHealTime = Time.time;
        }
    }

    void OnPlayerDied() {
        State = Phase.Dead;
    }
}
