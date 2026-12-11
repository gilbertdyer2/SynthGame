#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// The tutorial played from the meadow to the camp by an autopilot that walks the stretch's walk
// map and does what a player would: winds the box, rings a bell, is sent back by the checkpoint
// and then gets through, finds each room's first wave waiting, takes the two modules, breaks the
// bookcases with a split note, puts the effects in the right order and answers the box at every
// door. With TUTORIAL_FRAMES=<folder> and graphics (SYMPHONY_UNITY_GRAPHICS=1) it also saves a
// frame at each step: the way to look at the tutorial without opening the editor.
public class TutorialTests
{
    const string ScenePath = "Assets/Scenes/City_Demo.unity";

    RunManager run;
    PlayerController player;
    EnvelopeWeapon weapon;
    TutorialDirector director;
    StretchWorld world;
    string frames;
    int frameNumber;

    IEnumerator Load() {
        if (!File.Exists(ScenePath))
            Assert.Ignore("Build the scene first: SynthGame > City > Build City Demo Scene");
        SynthAudio.Muted = true;
        GameSettings.DormantOverride = true;
        // Wwise reports "Voice Starvation" when another Unity (the editor) holds the audio device:
        // that is the machine, not the tutorial. Every other error still fails the test (TearDown).
        errors.Clear();
        LogAssert.ignoreFailingMessages = true;
        Application.logMessageReceived += OnLog;
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        run = RunManager.Instance;
        player = PlayerController.Instance;
        Assert.That(run, Is.Not.Null);
        Assert.That(player, Is.Not.Null);
        weapon = player.GetComponent<EnvelopeWeapon>();
        run.StartTutorial();
        yield return null;
        yield return null;
        // after the start (it revives the player, which turns the mouse back on)
        player.GetComponent<SynthPlayerInput>().enabled = false;
        director = run.Tutorial;
        world = run.Generated;
        Assert.That(director, Is.Not.Null, "the tutorial has a director");
        frames = Environment.GetEnvironmentVariable("TUTORIAL_FRAMES");
        if (!string.IsNullOrEmpty(frames)) Directory.CreateDirectory(frames);
    }

    readonly List<string> errors = new List<string>();

    void OnLog(string message, string stack, LogType type) {
        if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && !message.Contains("Wwise"))
            errors.Add(message);
    }

    [UnityTearDown]
    public IEnumerator TearDown() {
        Application.logMessageReceived -= OnLog;
        LogAssert.ignoreFailingMessages = false;
        Time.timeScale = 1f;
        SynthAudio.Muted = false;
        GameSettings.DormantOverride = null;
        Scene empty = SceneManager.CreateScene("Empty after TutorialTests " + Time.frameCount);
        SceneManager.SetActiveScene(empty);
        for (int i = SceneManager.sceneCount - 1; i >= 0; i--) {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene != empty && scene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(scene);
        }
        Assert.That(errors, Is.Empty, "errors logged while the tutorial ran");
    }

    // ---------------------------------------------------------------- autopilot

    static IEnumerator Until(Func<bool> condition, float timeout, string what) {
        float start = Time.time;
        while (!condition()) {
            if (Time.time - start > timeout)
                Assert.Fail("timed out waiting for " + what);
            yield return null;
        }
    }

    static IEnumerator Wait(float seconds) {
        float start = Time.time;
        while (Time.time - start < seconds) yield return null;
    }

    // Walks the player over the walk map to a ground point (stops `within` metres short)
    IEnumerator Walk(Vector2 to, float within = 0.3f, float speed = 6.5f) {
        WalkMap walk = world.Stretch.walk;
        Vector2 origin = world.transform.position;
        int[] field = walk.Reach(to - origin, 1);
        float start = Time.time;
        while (Vector2.Distance(player.transform.position, to) > within) {
            if (Time.time - start > 40f)
                Assert.Fail("the autopilot could not walk to " + to + " from " + (Vector2)player.transform.position + " (" + director.Current + ": " + director.Step + ")");
            Vector2 at = player.transform.position;
            Vector2 aim = walk.Toward(field, at - origin, to - origin) + origin;
            player.Teleport(Vector2.MoveTowards(at, aim, speed * Time.deltaTime));
            yield return null;
        }
    }

    // Plays one note toward a ground point
    IEnumerator Play(Vector2 at) {
        weapon.AimDirection = (at - (Vector2)player.transform.position).normalized;
        // hold the key until a note has actually left the synth, then let go and let it land
        int fired = 0;
        Action<HitSpec, NoteProjectile> count = (h, n) => fired++;
        weapon.Fired += count;
        weapon.Gate = true;
        float start = Time.time;
        while (fired == 0 && Time.time - start < 2f) yield return null;
        weapon.Fired -= count;
        weapon.Gate = false;
        yield return Wait(0.5f);
    }

    // Saves the frame the player would see (only with TUTORIAL_FRAMES and a graphics device)
    void Frame(string name) {
        if (string.IsNullOrEmpty(frames))
            return;
        PixelView view = UnityEngine.Object.FindObjectOfType<PixelView>();
        if (view == null || !view.isActiveAndEnabled)
            return;
        Texture2D shot = view.Capture(960, 540);
        if (shot == null)
            return;
        File.WriteAllBytes(Path.Combine(frames, (++frameNumber).ToString("00") + "-" + name + ".png"), shot.EncodeToPNG());
        UnityEngine.Object.Destroy(shot);
    }

    // At a stone door: wait for the box's call, answer it, go through once it is down
    IEnumerator Answer(string roomType, string frame) {
        StoneDoor door = director.Set.DoorOutOf(roomType);
        Assert.That(door, Is.Not.Null, "a stone door closes the way out of the " + roomType);
        Assert.That(door.IsOpen, Is.False, "the " + roomType + "'s door is shut until it is answered");
        yield return Walk(door.Front, 0.4f);
        yield return Until(() => director.Step.Contains("answer") && director.Box.Arrived, 20f, "the box at the " + roomType + "'s door");
        yield return Until(() => director.Box.Voice.Speaking, 10f, "the box's call");
        yield return Until(() => !director.Box.Voice.Speaking, 10f, "the end of the call");
        Frame(frame + "-call");
        yield return Play(door.Centre + door.Through * 3f);
        yield return Until(() => door.IsOpen, 8f, "the " + roomType + "'s door to open on the answer");
        yield return Wait(0.6f);
        Frame(frame + "-opening");
        yield return Wait(1.2f);
    }

    // A room whose first wave is waiting: seen from the way in, then fought
    IEnumerator Fight(string roomType, string frame, int waves) {
        StretchRoom R = director.Set.RoomOfType(roomType);
        Room room = world.RoomOf(R.index);
        Assert.That(room, Is.Not.Null);
        yield return Walk(director.EntryPoint(R, 0.4f), 0.3f);
        yield return Wait(0.6f);
        Assert.That(room.State, Is.EqualTo(Room.Phase.Idle), "the " + roomType + " has not started at its doorway");
        Assert.That(room.Prepared, Is.True, "its first wave is already standing in it");
        Assert.That(room.AliveCount, Is.GreaterThan(0));
        foreach (Enemy e in room.Alive) {
            Assert.That(e.Dormant, Is.True, "waiting enemies are dormant");
            Assert.That(e.GetComponent<Damageable>().Invulnerable, Is.True, "and can't be hurt");
        }
        Frame(frame + "-waiting");
        yield return Walk(world.FloorPointIn(R), 2.5f);
        yield return Until(() => room.State == Room.Phase.Fighting, 6f, "the " + roomType + " to start");
        foreach (Enemy e in room.Alive)
            Assert.That(e.Dormant, Is.False, "the room starting wakes them");
        yield return Until(() => director.Box.Mood == MusicBoxRig.Mode.Fear, 8f, "the box to hide");
        yield return Wait(1.0f);
        Frame(frame + "-fight");
        for (int w = 0; w < waves; w++) {
            if (w > 0) {
                int wave = w;
                yield return Until(() => room.WaveIndex == wave && room.AliveCount > 0, 10f, "wave " + (w + 1) + " of the " + roomType);
                bool outside = false;
                foreach (Enemy e in room.Alive) outside |= e.WalkingIn;
                Assert.That(outside, Is.True, "a later wave walks in instead of appearing");
                yield return Wait(1.1f);
                Frame(frame + "-wave-walks-in");
            }
            room.KillAll();
            yield return null;
        }
        yield return Until(() => room.State == Room.Phase.Cleared, 10f, "the " + roomType + " to clear");
        yield return Wait(1.4f);
    }

    [UnityTest, Timeout(600000)]
    public IEnumerator TutorialPlaysFromTheMeadowToTheCamp() {
        yield return Load();
        TutorialSet set = director.Set;
        player.GodMode = true;
        Assert.That(weapon.Patch.rack.modules.Count, Is.EqualTo(0), "the synth starts with an empty rack");
        Assert.That(set.bookcases.Count, Is.EqualTo(3));
        Assert.That(set.triad.Count, Is.EqualTo(3));
        Assert.That(set.targets.Count, Is.EqualTo(3));
        yield return Wait(0.5f);
        Assert.That(director.MovePrompt.Visible && director.MovePrompt.Key == "WASD", Is.True, "the start says how to move");
        Frame("meadow-start");

        // ---- meadow: wind the box, follow it to the door its tune opens
        Vector2 box = set.Mark("meadow", "box");
        Assert.That(director.Box.Mood, Is.EqualTo(MusicBoxRig.Mode.Off), "the box is found run down");
        yield return Walk(box, 1.5f);
        yield return Wait(0.4f);
        Frame("meadow-box-found");
        director.AutoInteract = true;
        yield return Until(() => director.Box.Mood != MusicBoxRig.Mode.Off, 6f, "the box to wake when wound");
        director.AutoInteract = false;
        yield return Wait(0.5f);
        Frame("meadow-box-wakes");
        StoneDoor first = set.DoorOutOf("meadow");
        Assert.That(first.IsOpen, Is.False);
        Assert.That(director.MovePrompt.Visible, Is.False, "the move prompt goes once you have walked");
        yield return Until(() => Vector2.Distance(director.Box.Ground, first.Front) < 3f, 12f, "the box to speed off to the door");
        Assert.That(Vector2.Distance(player.transform.position, director.Box.Ground), Is.GreaterThan(4f), "it leaves you behind");
        yield return Walk(first.Front, 3.5f);
        yield return Until(() => first.IsOpen, 12f, "the box's tune to open the stone door");
        // the sign by the door names the place to whoever stands by it
        Assert.That(director.SignPlate.Visible, Is.False);
        yield return Walk(set.signs[0].world, 1.2f);
        yield return Wait(0.5f);
        Assert.That(director.SignPlate.Visible && director.SignPlate.Words == "OUTER CITY LIMITS", Is.True);
        Frame("meadow-sign");
        yield return Wait(0.5f);
        Frame("meadow-door-opening");
        yield return Wait(1.5f);

        // ---- arcade: a bell rings when a note passes it
        yield return Until(() => director.Current == TutorialDirector.Beat.Arcade, 6f, "the arcade beat");
        yield return Walk(set.Mark("arcade", "wait"), 0.5f);
        Assert.That(set.arcadeBells.Count, Is.GreaterThan(0));
        Chime bell = set.arcadeBells[0];
        yield return Walk(bell.Ground + new Vector2(2.6f, -1.6f), 0.5f);
        yield return Wait(0.8f);
        Frame("arcade-bell");
        yield return Play(bell.Ground);
        yield return Until(() => bell.Rings > 0, 3f, "the bell to ring when a note reaches it");
        Frame("arcade-bell-rung");

        // ---- bridge: a shot sends you back, the dash (here: no-damage) gets through
        SentryLane lane = set.lane;
        Assert.That(lane, Is.Not.Null);
        yield return Walk(lane.ResetPoint, 0.4f);
        yield return Until(() => lane.Volleys >= 2, 10f, "the pipes to fire");
        Frame("bridge-volley");
        player.GodMode = false;
        float health = player.Health.Current;
        Vector2 down = lane.ResetPoint + lane.Forward * 9f;
        float started = Time.time;
        while (lane.Resets == 0 && Time.time - started < 14f) {
            player.Teleport(Vector2.MoveTowards(player.transform.position, down, 4f * Time.deltaTime));
            yield return null;
        }
        Assert.That(lane.Resets, Is.GreaterThan(0), "a volley touched the player on the deck");
        yield return Wait(1.2f);
        Assert.That(Vector2.Distance(player.transform.position, lane.ResetPoint), Is.LessThan(1.5f), "a hit puts you back at the start of the deck");
        Assert.That(player.Health.Current, Is.EqualTo(health), "and costs no health");
        player.GodMode = true;
        yield return Walk(set.Mark("bridge", "safe"), 0.4f);
        Assert.That(lane.Passed, Is.True, "past the pipes the checkpoint is over");
        yield return Wait(0.8f);
        Frame("bridge-passed");
        yield return Answer("bridge", "bridge-door");

        // ---- court: the first enemy, waiting
        yield return Fight("court", "court", 1);
        yield return Answer("court", "court-door");

        // ---- workshop: the first effect, three bookcases, three bells
        ModulePickup chorus = set.pickups["chorus"];
        yield return Walk(chorus.Ground, 1.3f);
        yield return Wait(0.5f);
        Frame("workshop-pickup");
        director.AutoInteract = true;
        yield return Until(() => chorus.Taken, 8f, "the first module to be taken");
        director.AutoInteract = false;
        Assert.That(director.Has(director.firstModule), Is.True, "it goes into the rack");
        Assert.That(director.PopupTitle, Does.Contain("EQUIPPED"), "a plate explains the rack");
        yield return Walk(set.Mark("workshop", "trio"), 0.3f);
        yield return Wait(0.8f);
        Frame("workshop-bookcases");
        Vector2 middle = set.bookcases[1].Ground;
        bool framed = false;
        for (int shot = 0; shot < 40 && !set.BookcasesBroken; shot++) {
            yield return Play(middle);
            if (shot == 0) {
                yield return Wait(0.3f);
                foreach (Breakable b in set.bookcases)
                    Assert.That(b.HitsTaken, Is.GreaterThan(0), "one split note reaches all three bookcases");
            }
            foreach (Breakable b in set.bookcases)
                Assert.That(Mathf.Abs(b.HitsTaken - set.bookcases[1].HitsTaken), Is.LessThanOrEqualTo(2), "the three wear down together");
            if (!framed && set.bookcases[1].Stage >= 2) {
                framed = true;
                Frame("workshop-bookcases-damaged");
            }
        }
        Assert.That(set.BookcasesBroken, Is.True, "split notes break all three bookcases");
        foreach (Breakable b in set.bookcases)
            Assert.That(b.HitsTaken, Is.EqualTo(TutorialSet.BookcaseHits), "each takes ten attacks");
        yield return Wait(0.5f);
        Frame("workshop-bookcases-broken");
        // the three bells: stand square to the middle one, a fan's reach away
        Chime mid = set.triad[1];
        Vector2 along = (set.triad[2].Ground - set.triad[0].Ground).normalized, away = Vector2.Perpendicular(along);
        StretchRoom shop = set.RoomOfType("workshop");
        if (Vector2.Dot(world.FloorPointIn(shop) - mid.Ground, away) < 0f) away = -away;
        yield return Walk(mid.Ground + away * 5.2f, 0.25f);
        yield return Play(mid.Ground);
        yield return Wait(0.4f);
        Frame("workshop-bells");
        Assert.That(director.ChordsRung, Is.GreaterThan(0), "a split note rings the three bells as a chord");
        yield return Answer("workshop", "workshop-door");

        // ---- market: packs; the second walks in
        yield return Fight("market", "market", 2);

        // ---- rehearsal: the second effect and the order
        ModulePickup second = set.pickups["distortion"];
        yield return Walk(second.Ground, 1.3f);
        director.AutoInteract = true;
        yield return Until(() => second.Taken, 8f, "the second module to be taken");
        director.AutoInteract = false;
        Assert.That(director.OrderCorrect(), Is.False, "it lands before the first effect: the weaker order");
        yield return Walk(set.Mark("rehearsal", "trio"), 0.3f);
        yield return Wait(0.6f);
        PracticeTarget target = set.targets[1];
        // (a crit doubles the numbers: compare plain hits)
        for (int tries = 0; tries < 8; tries++) {
            yield return Play(target.Ground);
            if (!target.LastCrit) break;
        }
        yield return Wait(0.15f);
        Frame("rehearsal-wrong-order");
        // a full-strength hit has little for Distortion to lift: before the split its number is small or absent
        float weak = target.LastBonus;
        director.FixOrder();
        yield return Wait(0.8f);
        for (int tries = 0; tries < 8; tries++) {
            yield return Play(target.Ground);
            if (!target.LastCrit) break;
        }
        yield return Wait(0.15f);
        Frame("rehearsal-right-order");
        Assert.That(target.LastBonus, Is.GreaterThan(0f), "the second effect's damage is its own number");
        Assert.That(target.LastBonus, Is.GreaterThan(weak * 1.5f + 0.5f), "after the split, Distortion lifts every quieter voice");
        yield return Answer("rehearsal", "rehearsal-door");

        // ---- plaza: the big one
        yield return Fight("plaza", "plaza", 1);
        yield return Answer("plaza", "plaza-door");

        // ---- camp
        yield return Until(() => director.Current == TutorialDirector.Beat.Camp, 6f, "the camp beat");
        yield return Walk(set.Mark("camp", "fire") + new Vector2(-1.5f, -1.5f), 0.5f);
        yield return Wait(1.2f);
        Frame("camp-fire");
        yield return Walk(set.Mark("camp", "lookout"), 0.6f);
        yield return Until(() => director.Finished, 20f, "the tutorial to finish at the lookout");
        yield return Wait(1f);
        Frame("camp-lookout");
        Assert.That(run.State, Is.EqualTo(RunManager.Phase.Playing), "the camp is somewhere to stay, not a results screen");

        // ---- the camp's door: straight into a city run on a new seed
        Assert.That(set.cityDoor.HasValue, Is.True);
        yield return Walk(set.cityDoor.Value, 1.2f);
        yield return Wait(0.6f);
        Assert.That(director.DoorPrompt.Visible, Is.True);
        Frame("camp-city-door");
        director.AutoInteract = true;
        yield return Until(() => run.Tutorial == null && run.Generated != null, 8f, "the city run to start");
        Assert.That(run.LastSettings.tutorial, Is.False);
        Assert.That(run.LastSeed, Is.Not.EqualTo(0), "a seed was rolled");
        Assert.That(weapon.Patch.rack.modules.Count + weapon.Inventory.Count, Is.GreaterThan(0), "the synth has its own modules back");
    }

    [UnityTest]
    public IEnumerator DyingInTheTutorialPutsYouBackAtTheDoorOfTheRoom() {
        yield return Load();
        director.StartFrom(TutorialDirector.Beat.Court);
        yield return null;
        StretchRoom R = director.Set.RoomOfType("court");
        Room room = world.RoomOf(R.index);
        yield return Walk(world.FloorPointIn(R), 2.5f);
        yield return Until(() => room.State == Room.Phase.Fighting, 6f, "the court to start");
        player.Damageable.TakeHit(new DamageInfo { amount = 10000f, point = player.transform.position });
        Assert.That(player.IsDead, Is.True);
        yield return Until(() => !player.IsDead, 6f, "the tutorial to revive the player");
        yield return Wait(0.8f);
        Assert.That(run.State, Is.EqualTo(RunManager.Phase.Playing));
        Assert.That(Vector2.Distance(player.transform.position, director.EntryPoint(R, 0.45f)), Is.LessThan(1.2f), "back at the room's door");
        Assert.That(room.State, Is.EqualTo(Room.Phase.Idle), "the room is as it was");
        Assert.That(player.Health.Current, Is.EqualTo(player.Health.Max));
    }

    [UnityTest]
    public IEnumerator WithTheSettingOffNothingWaitsAndWavesSpawnIn() {
        yield return Load();
        GameSettings.DormantOverride = false;
        director.StartFrom(TutorialDirector.Beat.Market);
        yield return null;
        player.GodMode = true;
        StretchRoom R = director.Set.RoomOfType("market");
        Room room = world.RoomOf(R.index);
        yield return Wait(0.8f);
        Assert.That(room.Prepared, Is.False, "nothing is stood in the room beforehand");
        Assert.That(room.AliveCount, Is.EqualTo(0));
        yield return Walk(world.FloorPointIn(R), 2.5f);
        yield return Until(() => room.State == Room.Phase.Fighting && room.AliveCount > 0, 8f, "the first wave to spawn in");
        foreach (Enemy e in room.Alive)
            Assert.That(e.Dormant || e.WalkingIn, Is.False);
        room.KillAll();
        yield return Until(() => room.WaveIndex == 1 && room.AliveCount > 0, 10f, "the second wave to spawn in");
        foreach (Enemy e in room.Alive) {
            Assert.That(e.WalkingIn, Is.False, "it appears on its telegraph inside the room");
            Assert.That(room.Bounds.Contains(e.transform.position), Is.True);
        }
    }
}
#endif
