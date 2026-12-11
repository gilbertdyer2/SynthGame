using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// A linear run: lobby, then each room in order. Taking an open exit door fades to the
// next room; dying or finishing shows a summary and R restarts from the lobby.
// An optional training room sits outside the run (StartTraining; the city demo's launch menu).
// The generated city (StartGenerated) is one seamless stretch instead: its rooms come from a
// StretchWorld, you walk from one to the next, and the run ends when the finale is cleared.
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
    [Tooltip("Workbenches in rooms without waves and a part left behind when a room is cleared")]
    [SerializeField] bool workshop = true;
    [Tooltip("Optional room outside the run: open floor with training dummies")]
    [SerializeField] Room trainingRoom;
    [Tooltip("Where the generated city's stretch is built (well away from the scene's own rooms)")]
    [SerializeField] Vector3 generatedOrigin = new Vector3(0f, 1600f, 0f);

    StretchWorld generated;
    List<Room> sceneRooms;
    TutorialDirector tutorial;

    public static RunManager Instance { get; private set; }
    // Raised as a run (scene run or generated stretch) starts, before its rooms reset
    public event System.Action RunStarted;

    public Phase State { get; private set; }
    public int RoomIndex { get; private set; }
    public Room CurrentRoom => generated != null ? generated.CurrentRoom : RoomIndex >= 0 && RoomIndex < rooms.Count ? rooms[RoomIndex] : null;
    public IReadOnlyList<Room> Rooms => rooms;
    // Rooms with waves (lobbies and safe zones don't count)
    public int CombatRoomCount => CombatRoomsThrough(rooms.Count - 1);
    // Which combat room the current one is, counting from 1
    public int CombatIndex => CombatRoomsThrough(RoomIndex);
    public bool IsLastRoom => generated != null ? CurrentRoom != null && CurrentRoom == generated.Finale : RoomIndex >= rooms.Count - 1;
    public bool InTraining { get; private set; }
    public bool HasTraining => trainingRoom != null;
    public bool HasSceneRun => sceneRooms != null && sceneRooms.Count > 0;
    // The generated city, while one is being played
    public StretchWorld Generated => generated;
    // The tutorial, while it is being played (a fixed generated stretch with a director)
    public TutorialDirector Tutorial => tutorial;
    public StretchSettings LastSettings { get; private set; }
    public int LastSeed { get; private set; }
    public event System.Action<StretchWorld> GeneratedBuilt;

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
        sceneRooms = new List<Room>(rooms);
        // Workbenches in safe rooms and part rewards on clear (see RunWorkshop)
        if (workshop && GetComponent<RunWorkshop>() == null)
            gameObject.AddComponent<RunWorkshop>();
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
        if (generated != null && State == Phase.Playing) {
            RoomIndex = generated.CurrentRoom != null ? rooms.IndexOf(generated.CurrentRoom) : -1;
            if (generated.FinaleCleared && tutorial == null)
                State = Phase.Complete;
        }

        if ((State == Phase.Dead || State == Phase.Complete) && Input.GetKeyDown(restartKey))
            Restart();
        if (debugKeys && State == Phase.Playing && Input.GetKeyDown(debugKillKey) && CurrentRoom != null)
            CurrentRoom.KillAll();
    }

    void StartRun() {
        RunStarted?.Invoke();
        ClearGenerated();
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
        ClearGenerated();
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
        if (generated != null && LastSettings != null) {
            StretchSettings again = LastSettings.Clone();
            again.seed = LastSeed;
            StartCoroutine(FadeThen(() => StartGenerated(again)));
            return;
        }
        StartCoroutine(FadeThen(StartRun));
    }

    // ---------------------------------------------------------------- the generated city

    // The tutorial: its fixed stretch, the music box and the lessons (TutorialDirector)
    // (the intro cutscene plays over its start; `intro` false goes straight in)
    public void StartTutorial(bool intro = true) {
        StartGenerated(TutorialStretch.Settings());
        if (intro && IntroCutscene.ShouldPlay)
            IntroCutscene.Play(player);
    }

    // Fades out, does something, fades back in (the tutorial's resets); the run keeps playing
    public void FadeThrough(System.Action action) => StartCoroutine(FadeAround(action));

    IEnumerator FadeAround(System.Action action) {
        player.InputBlocked = true;
        yield return FadeTo(1f);
        action();
        if (followCamera != null)
            followCamera.SnapToTarget();
        yield return FadeTo(0f);
        player.InputBlocked = false;
    }

    // Generates a stretch with these settings (seed 0 = a new one) and starts walking it
    public void StartGenerated(StretchSettings settings) {
        StopAllCoroutines();
        Fade = 0f;
        RunStarted?.Invoke();
        ClearGenerated();
        foreach (var room in rooms)
            room.ResetRoom();
        LastSettings = settings.Clone();
        LastSeed = settings.ResolveSeed();
        Stretch stretch = StretchGenerator.Generate(settings, RoomCatalog.Default, LastSeed);
        generated = StretchWorld.Build(stretch, generatedOrigin);
        SwapRooms(new List<Room>(generated.Rooms));
        InTraining = false;
        RunTime = 0f;
        EnemyProjectile.ClearAll();
        player.Revive();
        player.InputBlocked = false;
        RoomIndex = -1;
        player.Teleport(generated.StartPosition);
        if (followCamera != null)
            followCamera.SnapToTarget();
        State = Phase.Playing;
        if (settings.tutorial)
            tutorial = TutorialDirector.Begin(this, generated, player);
        GeneratedBuilt?.Invoke(generated);
    }

    void ClearGenerated() {
        if (IntroCutscene.Current != null)
            IntroCutscene.Current.Skip();
        if (generated == null)
            return;
        SwapRooms(sceneRooms ?? new List<Room>());
        if (tutorial != null) {
            tutorial.End();
            tutorial = null;
        }
        Destroy(generated.gameObject);
        generated = null;
        EnemyProjectile.ClearAll();
    }

    // Moves the run onto another list of rooms (events follow)
    void SwapRooms(List<Room> next) {
        foreach (var room in rooms) {
            if (room == null) continue;
            room.Cleared -= OnRoomCleared;
            if (room.ExitDoor != null)
                room.ExitDoor.Entered -= OnDoorEntered;
        }
        rooms = next;
        if (!isActiveAndEnabled)
            return;
        foreach (var room in rooms) {
            if (room == null) continue;
            room.Cleared += OnRoomCleared;
            if (room.ExitDoor != null)
                room.ExitDoor.Entered += OnDoorEntered;
        }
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
        // the tutorial puts you back at the door of the room instead
        if (tutorial != null && tutorial.HandleDeath())
            return;
        State = Phase.Dead;
    }
}
