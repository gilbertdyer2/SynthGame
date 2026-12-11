using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Runs the tutorial: nine beats along one fixed stretch (TutorialStretch), led by the music box.
//   Meadow     wind the box up (hold E); it speeds off and its tune opens the stone door
//   Arcade     bells to play a first note at
//   Bridge     the checkpoint: sentry pipes fire down the deck, the dash goes through, a hit only sends you back
//   Court      the first enemy (a bassoon), waiting in sight until you step in
//   Workshop   the first effect (Chorus): three bookcases and three bells stand a fan apart
//   Market     cornet packs: the second one walks in through a gate
//   Rehearsal  the second effect (Distortion) lands before the first; three targets show what the order does
//   Plaza      the sousaphone
//   Camp       the fire, and the city across the valley
// Between the lessons the stretch has rooms with nothing in them but the walk. Controls are
// prompted where they are first needed (KeyPrompt: WASD at the start, LMB at the bells, SPACE on
// the bridge), taking a module brings up a plate explaining the rack, a sign by the first door
// names the place when you stand by it, and a door in the camp starts a city run on a new seed.
// The box leads and waits for you, hides in rooms with enemies until they are cleared, and at
// each stone door sings its call one note short: your note finishes it and the door opens.
// Dying puts you back at the door of the room. The two lesson modules are fields, not fixed.
public class TutorialDirector : MonoBehaviour
{
    public enum Beat { Meadow, Arcade, Bridge, Court, Workshop, Market, Rehearsal, Plaza, Camp, Done }

    static readonly string[] RoomTypes = { "meadow", "arcade", "bridge", "court", "workshop", "market", "rehearsal", "plaza", "camp" };

    public static TutorialDirector Active { get; private set; }

    // The two effects the order lesson uses: the second is put in before the first, and the lesson
    // is to move it after
    public ModuleKind firstModule = ModuleKind.Chorus, secondModule = ModuleKind.Distortion;
    [Tooltip("Seconds of holding E that wind the box up")]
    public float crankSeconds = 1.3f;
    [Tooltip("Debug: skip to the next beat")]
    public KeyCode skipKey = KeyCode.RightBracket;

    // Tests and footage: as if the interact key were held
    public bool AutoInteract { get; set; }
    public Beat Current { get; private set; }
    // What the current beat is waiting for (for the dev panel, tests and footage)
    public string Step { get; private set; } = "";
    public TutorialSet Set { get; private set; }
    public Companion Box { get; private set; }
    public KeyPrompt Prompt { get; private set; }
    // Standing prompts that don't belong to a beat: moving at the start, a sign's text, the camp's door
    public KeyPrompt MovePrompt { get; private set; }
    public KeyPrompt SignPlate { get; private set; }
    public KeyPrompt DoorPrompt { get; private set; }
    // The plate that explains the rack after a module is taken (title, text; empty when not shown)
    public string PopupTitle { get; private set; } = "";
    public string PopupText { get; private set; } = "";
    // Tests: as if E were pressed at the camp's door
    public bool CityRunRequested { get; private set; }
    public bool Finished => Current == Beat.Done;
    public int ChordsRung { get; private set; }

    RunManager run;
    StretchWorld world;
    PlayerController player;
    EnvelopeWeapon weapon;
    TutorialTune tune;
    Rack rackBefore;
    ModuleInventory inventoryBefore;
    bool stagesBefore;
    string timeBefore = "", weatherBefore = "";
    bool handlingDeath;
    int dashes;
    float bannerAt = -100f;
    GUIStyle bannerTitle, bannerSub;

    bool Interact => AutoInteract || Input.GetKey(KeyCode.E);
    Vector2 PlayerAt => player.transform.position;

    // ---------------------------------------------------------------- start and end

    public static TutorialDirector Begin(RunManager run, StretchWorld world, PlayerController player) {
        var go = new GameObject("Tutorial Director");
        go.transform.SetParent(world.transform, false);
        var d = go.AddComponent<TutorialDirector>();
        d.run = run;
        d.world = world;
        d.player = player;
        d.weapon = player.GetComponent<EnvelopeWeapon>();
        d.Setup();
        return d;
    }

    void Setup() {
        Active = this;
        Set = TutorialSet.Build(world);
        Prompt = KeyPrompt.Create(transform);
        MovePrompt = KeyPrompt.Create(transform);
        SignPlate = KeyPrompt.Create(transform);
        DoorPrompt = KeyPrompt.Create(transform);
        startedAt = player.transform.position;
        MusicConductor music = MusicConductor.Active;
        tune = new TutorialTune(music != null ? music.Melody : null);
        float[] chord = tune.Triad();
        for (int i = 0; i < Set.triad.Count; i++) {
            Set.triad[i].Hz = chord[Mathf.Min(i, chord.Length - 1)] * 2f;
            Set.triad[i].Rang += OnTriadRang;
        }
        for (int i = 0; i < Set.arcadeBells.Count; i++)
            Set.arcadeBells[i].Hz = tune.Degree(i) * 2f;

        Box = Companion.Create(world, Set.Mark("meadow", "box"));
        Box.transform.SetParent(world.transform, true);
        Box.Voice.Tune = tune;

        // the synth starts bare: no modules in the rack or the inventory
        if (weapon != null) {
            rackBefore = weapon.Patch.rack.Clone();
            inventoryBefore = weapon.Inventory.Clone();
            stagesBefore = weapon.SignalStages;
            weapon.Patch.rack.modules.Clear();
            weapon.Patch.rack.synthIndex = 0;
            for (int i = 0; i < weapon.Inventory.Capacity; i++) weapon.Inventory.Take(i);
            weapon.SignalStages = false;
            weapon.RackChanged();
        }
        RackRules.PracticeArea = true;
        Atmosphere atmosphere = Atmosphere.Instance;
        if (atmosphere != null) {
            timeBefore = atmosphere.Time;
            weatherBefore = atmosphere.Weather;
        }
        player.Dashed += OnDashed;
        StartFrom(Beat.Meadow, false);
    }

    // Leaving the tutorial: the weapon gets its own rack back
    public void End() {
        StopAllCoroutines();
        if (Active == this) Active = null;
        RackRules.PracticeArea = false;
        if (player != null) player.Dashed -= OnDashed;
        if (weapon != null && rackBefore != null) {
            weapon.Patch.rack = rackBefore;
            for (int i = 0; i < weapon.Inventory.Capacity && i < inventoryBefore.Capacity; i++)
                weapon.Inventory.Put(i, inventoryBefore.Get(i));
            weapon.SignalStages = stagesBefore;
            weapon.RackChanged();
        }
        Atmosphere atmosphere = Atmosphere.Instance;
        if (atmosphere != null && (atmosphere.Time != timeBefore || atmosphere.Weather != weatherBefore))
            atmosphere.Set(timeBefore, weatherBefore);
        if (Box != null) Destroy(Box.gameObject);
    }

    void OnDestroy() {
        if (Active == this) {
            Active = null;
            RackRules.PracticeArea = false;
        }
    }

    void OnDashed() => dashes++;

    // ---------------------------------------------------------------- beats

    // Starts (or restarts) the sequence at a beat: everything before it counts as done (doors
    // open, modules in the rack), and the player and the box stand at its start
    public void StartFrom(Beat beat, bool move = true) {
        StopAllCoroutines();
        handlingDeath = false;
        Prompt.Hide();
        for (int b = 0; b < (int)beat && b < RoomTypes.Length; b++) {
            StoneDoor door = Set.DoorOutOf(RoomTypes[b]);
            if (door != null) door.Open(true);
        }
        if (beat > Beat.Workshop) Grant(firstModule, false);
        if (beat > Beat.Rehearsal) {
            Grant(secondModule, false);
            FixOrder();
        }
        if (beat >= Beat.Rehearsal) SetTime("dusk");
        if (beat > Beat.Bridge && Set.lane != null) ForcePassed();
        if (move && beat != Beat.Done) {
            StretchRoom R = Set.RoomOfType(RoomTypes[Mathf.Min((int)beat, RoomTypes.Length - 1)]);
            Vector2 at = beat == Beat.Meadow ? Set.Mark("meadow", "start") : EntryPoint(R, IsFight(R) ? 0.45f : 1.6f);
            player.Teleport(at);
            if (beat != Beat.Meadow) {
                Box.Place(at + Vector2.Perpendicular(Travel(R)) * 0.9f);
                Box.SetMood(MusicBoxRig.Mode.Idle);
            }
        }
        StartCoroutine(RunFrom(beat));
    }

    void ForcePassed() {
        // the lane reads the player's position; past beats simply never see them on the deck
    }

    public void SkipBeat() {
        if (Current < Beat.Done)
            StartFrom(Current + 1);
    }

    IEnumerator RunFrom(Beat beat) {
        for (Beat b = beat; b < Beat.Done; b++) {
            Current = b;
            switch (b) {
                case Beat.Meadow: yield return Meadow(); break;
                case Beat.Arcade: yield return Arcade(); break;
                case Beat.Bridge: yield return Bridge(); break;
                case Beat.Court: yield return FightRoom("court"); break;
                case Beat.Workshop: yield return Workshop(); break;
                case Beat.Market: yield return FightRoom("market"); break;
                case Beat.Rehearsal: yield return Rehearsal(); break;
                case Beat.Plaza: yield return FightRoom("plaza"); break;
                case Beat.Camp: yield return Camp(); break;
            }
        }
        Current = Beat.Done;
        Step = "done";
    }

    IEnumerator Meadow() {
        Vector2 spot = Set.Mark("meadow", "box");
        Box.Place(spot);
        Box.SetMood(MusicBoxRig.Mode.Off);
        Box.Look(spot + new Vector2(0.7f, -0.7f));
        Step = "wind the music box";
        float wound = 0f, tick = 0f;
        while (wound < 1f) {
            bool near = Vector2.Distance(PlayerAt, spot) < 2.3f;
            if (near) Prompt.Show(Box.transform, View.ScreenUp(1.45f), "E", "hold: wind it up");
            else Prompt.Hide();
            if (near && Interact) {
                wound += Time.deltaTime / Mathf.Max(0.1f, crankSeconds);
                tick += Time.deltaTime;
                if (tick > 0.16f) {
                    tick = 0f;
                    // the ratchet: clicks that climb as the spring tightens
                    ToneBox.Play(tune.Degree(Mathf.FloorToInt(wound * 7f)) * 2f, new ToneBox.Tone { wave = ToneBox.Comb, brightness = 0.9f, attack = 0.001f, decay = 0.06f, volume = 0.35f });
                }
            } else {
                wound = Mathf.MoveTowards(wound, 0f, Time.deltaTime * 0.6f);
            }
            Box.Rig.wound = wound * 3f;
            yield return null;
        }
        Prompt.Hide();
        Box.Rig.wound = 0f;

        // it wakes
        Step = "the box wakes";
        Box.SetMood(MusicBoxRig.Mode.Joy);
        Box.Voice.Joy();
        Fx.Ring(spot, 1.2f, new Color(1f, 0.92f, 0.7f, 0.8f), 0.4f, 0.06f);
        yield return new WaitForSeconds(1.5f);
        Box.SetMood(MusicBoxRig.Mode.Idle);

        // and speeds off to the old door, which its tune opens
        StoneDoor door = Set.DoorOutOf("meadow");
        if (door != null) {
            Step = "follow it to the stone door";
            Box.GoTo(Beside(door), false);
            yield return new WaitUntil(() => Box.Arrived);
            Box.Look(PlayerAt);
            yield return new WaitUntil(() => Vector2.Distance(PlayerAt, door.Front) < 8.5f);
            Box.Look(door.Centre);
            yield return Box.Voice.Phrase(tune.Whole());
            door.Open();
            Box.SetMood(MusicBoxRig.Mode.Joy);
            yield return new WaitForSeconds(1.1f);
            Box.SetMood(MusicBoxRig.Mode.Idle);
        }
    }

    IEnumerator Arcade() {
        StretchRoom R = Set.RoomOfType("arcade");
        Step = "into the arcade";
        yield return Lead(Set.Mark("arcade", "wait"));
        // bells along the wall: something to play a first note at
        bool played = false;
        for (int i = 0; i < Set.arcadeBells.Count; i++) {
            Chime bell = Set.arcadeBells[i];
            if (bell.Rings > 0) continue;
            Step = "ring the bells";
            Vector2 stand = bell.Ground + (Centre(R) - bell.Ground).normalized * 1.3f;
            yield return Lead(stand);
            Box.Look(bell.Ground);
            Box.Voice.Sing(bell.Hz * 0.5f / Mathf.Pow(2f, Box.Voice.settings.octave));
            float waited = 0f;
            while (bell.Rings == 0 && waited < 18f && !Beyond(R, bell.Ground, 5f)) {
                if (!played && Vector2.Distance(PlayerAt, bell.Ground) < 7f) Prompt.Show(bell.Ground3(1.9f), "LMB", "play the synth: hold, or tap");
                else Prompt.Hide();
                waited += Time.deltaTime;
                yield return null;
            }
            Prompt.Hide();
            if (bell.Rings > 0) {
                played = true;
                yield return Cheer(0.5f);
            }
            if (Beyond(R, bell.Ground, 5f)) break;
        }
    }

    IEnumerator Bridge() {
        SentryLane lane = Set.lane;
        StoneDoor door = Set.DoorOutOf("bridge");
        if (lane != null) {
            Step = "the checkpoint";
            yield return Lead(lane.ResetPoint - lane.Forward * 0.4f);
            // it is low enough to run straight under the shots; you are not
            Box.GoTo(Set.Mark("bridge", "wait"), false);
            while (!lane.Passed) {
                Step = "dash through the volleys";
                bool onDeck = Vector2.Dot(PlayerAt - lane.ResetPoint, lane.Forward) > -2.5f;
                if (onDeck && dashes < 2) Prompt.Show(player.transform, View.ScreenUp(1.9f), "SPACE", "dash: attacks you dash through miss you");
                else Prompt.Hide();
                if (Box.Arrived) Box.Look(PlayerAt);
                yield return null;
            }
            Prompt.Hide();
            yield return Cheer(0.7f);
        }
        if (door != null) yield return OpenTogether(door);
    }

    IEnumerator FightRoom(string type) {
        StretchRoom R = Set.RoomOfType(type);
        Room room = world.RoomOf(R.index);
        if (room != null && room.State != Room.Phase.Cleared) {
            // in ahead of you, and straight behind the crates
            Step = "the box hides: clear the room";
            Vector2 hide = R.hide.HasValue ? world.ToGround(R.hide.Value.x, R.hide.Value.y) : EntryPoint(R, 1f);
            Box.GoTo(hide, false);
            bool cowering = false;
            while (room.State != Room.Phase.Cleared) {
                if (Box.Arrived && !cowering) {
                    cowering = true;
                    Box.SetMood(MusicBoxRig.Mode.Fear);
                    Box.Voice.Fear();
                    Box.Look(Centre(R));
                }
                yield return null;
            }
            Box.SetMood(MusicBoxRig.Mode.Joy);
            Box.Voice.Joy();
            yield return new WaitForSeconds(1.2f);
            Box.SetMood(MusicBoxRig.Mode.Idle);
        }
        StoneDoor door = Set.DoorOutOf(type);
        if (door != null) yield return OpenTogether(door);
    }

    IEnumerator Workshop() {
        Set.pickups.TryGetValue("chorus", out ModulePickup pickup);
        if (pickup != null && !pickup.Taken) {
            pickup.Kind = firstModule;
            yield return TakeModule(pickup, firstModule);
        } else if (!Has(firstModule)) {
            Grant(firstModule, false);
        }
        // three bookcases a fan apart: the box counts them out
        Step = "three bookcases, three voices";
        yield return Lead(Set.Mark("workshop", "trio"));
        if (Set.bookcases.Count > 0) Box.Look(Set.bookcases[Set.bookcases.Count / 2].Ground);
        float hint = 0f;
        while (!Set.BookcasesBroken) {
            hint -= Time.deltaTime;
            if (hint <= 0f && Vector2.Distance(PlayerAt, Box.Ground) < 9f) {
                hint = 7f;
                yield return Box.Voice.Phrase(new List<float> { tune.Degree(0), tune.Degree(0), tune.Degree(0) }, 0.7f);
            }
            yield return null;
        }
        yield return Cheer(1f);
        StoneDoor door = Set.DoorOutOf("workshop");
        if (door != null) yield return OpenTogether(door);
    }

    IEnumerator Rehearsal() {
        SetTime("dusk");
        Set.pickups.TryGetValue("distortion", out ModulePickup pickup);
        if (pickup != null && !pickup.Taken) {
            pickup.Kind = secondModule;
            yield return TakeModule(pickup, secondModule);
        } else if (!Has(secondModule)) {
            Grant(secondModule, true);
        }
        Step = "the order: " + Name(firstModule) + " before " + Name(secondModule);
        yield return Lead(Set.Mark("rehearsal", "trio"));
        if (Set.targets.Count > 0) Box.Look(Set.targets[Set.targets.Count / 2].Ground);
        while (!OrderCorrect()) {
            if (Has(firstModule) && Has(secondModule))
                Prompt.Show(player.transform, View.ScreenUp(1.75f), "TAB", "hold to open the rack: drag " + Name(secondModule) + " after " + Name(firstModule));
            else Prompt.Hide();
            yield return null;
        }
        Prompt.Hide();
        yield return Cheer(0.8f);
        // let the new numbers land on the targets before moving on
        int before = TargetHits();
        float waited = 0f;
        while (TargetHits() == before && waited < 6f) {
            waited += Time.deltaTime;
            yield return null;
        }
        StoneDoor door = Set.DoorOutOf("rehearsal");
        if (door != null) yield return OpenTogether(door);
    }

    IEnumerator Camp() {
        Step = "the camp";
        Vector2 fire = Set.Mark("camp", "fire");
        yield return Lead(fire + new Vector2(1.2f, 1.2f));
        yield return Cheer(1.2f);
        Step = "the lookout";
        Vector2 lookout = Set.Mark("camp", "lookout");
        yield return Lead(lookout + new Vector2(0.9f, -0.2f));
        Box.Look(lookout + new Vector2(-3f, 3f));
        yield return new WaitUntil(() => Vector2.Distance(PlayerAt, lookout) < 4f);
        bannerAt = Time.time;
        Box.Voice.Whole();
        yield return new WaitForSeconds(1.2f);
        Box.Voice.Sing(tune.Answer, 5, 1f, 2.2f);
    }

    // ---------------------------------------------------------------- pieces of a beat

    // The box drives ahead to a point, waiting whenever you fall behind
    IEnumerator Lead(Vector2 point) {
        Box.SetMood(MusicBoxRig.Mode.Idle);
        Box.GoTo(point, true);
        yield return new WaitUntil(() => Box.Arrived);
    }

    IEnumerator Cheer(float seconds) {
        Box.SetMood(MusicBoxRig.Mode.Joy);
        Box.Voice.Joy();
        yield return new WaitForSeconds(seconds);
        Box.SetMood(MusicBoxRig.Mode.Idle);
    }

    // At a stone door the box sings its call, one note short; your note finishes it
    IEnumerator OpenTogether(StoneDoor door) {
        if (door.IsOpen) yield break;
        Step = "the door: answer the box's call";
        yield return Lead(Beside(door));
        Box.Look(door.Centre);
        yield return new WaitUntil(() => Vector2.Distance(PlayerAt, door.Front) < 7.5f);
        int calls = 0;
        float next = 0f;
        int notes = NotesPlayed();
        bool answered = false;
        while (!answered) {
            if (Time.time >= next) {
                Box.Look(door.Centre);
                notes = NotesPlayed();
                yield return Box.Voice.Phrase(tune.Call());
                Box.Look(PlayerAt);
                calls++;
                next = Time.time + 4.5f;
            }
            answered = NotesPlayed() != notes && Vector2.Distance(PlayerAt, door.Front) < 10f;
            if (calls >= 2 && !answered) Prompt.Show(player.transform, View.ScreenUp(1.75f), "LMB", "finish its tune");
            yield return null;
        }
        Prompt.Hide();
        Box.Look(door.Centre);
        Box.Voice.Sing(tune.Answer, 4, 1f, 1.8f);
        door.Open();
        Box.SetMood(MusicBoxRig.Mode.Joy);
        yield return new WaitForSeconds(1.2f);
        Box.SetMood(MusicBoxRig.Mode.Idle);
    }

    IEnumerator TakeModule(ModulePickup pickup, ModuleKind kind) {
        Step = "take the " + Name(kind);
        yield return Lead(pickup.Ground + (PlayerAt - pickup.Ground).normalized * -1.1f);
        Box.Look(pickup.Ground);
        bool wasDown = Interact;
        while (!pickup.Taken) {
            bool near = Vector2.Distance(PlayerAt, pickup.Ground) < 1.9f;
            if (near) Prompt.Show(pickup.PromptPoint, "E", "take " + Name(kind));
            else Prompt.Hide();
            bool down = Interact;
            if (near && down && (!wasDown || AutoInteract)) {
                pickup.Take(player.transform);
                Grant(kind, kind == secondModule);
                ShowRackPopup(kind);
            }
            wasDown = down;
            yield return null;
        }
        Prompt.Hide();
        yield return Cheer(0.8f);
    }

    // ---------------------------------------------------------------- the rack

    string Name(ModuleKind kind) {
        ModuleDef def = weapon != null ? weapon.Tuning.GetModule(kind) : null;
        return (def != null && !string.IsNullOrEmpty(def.displayName) ? def.displayName : kind.ToString()).ToUpperInvariant();
    }

    public bool Has(ModuleKind kind) => weapon != null && weapon.Patch.rack.modules.Exists(m => m != null && m.kind == kind);

    // Puts a lesson module in the rack. The second goes in straight after the synth, which is
    // before the first: the weaker order, for the player to put right.
    public void Grant(ModuleKind kind, bool beforeTheFirst) {
        if (weapon == null || Has(kind))
            return;
        ModuleDef def = weapon.Tuning.GetModule(kind);
        if (def == null)
            return;
        ModuleInstance module = ModuleInstance.Create(def, Rarity.Common, weapon.Tuning);
        // three voices, wide enough that a fan from a few metres covers three things a trio apart
        if (kind == ModuleKind.Chorus) SetNotch(module, def, TutorialStretch.ChorusNotch);
        // driven hard, so what the order does to its bonus is easy to read off the targets
        if (kind == ModuleKind.Distortion) SetNotch(module, def, TutorialStretch.DistortionNotch);
        Rack rack = weapon.Patch.rack;
        if (rack.IsFull) return;
        rack.Insert(module, beforeTheFirst ? rack.synthIndex + 1 : rack.DeviceCount);
        weapon.RackChanged();
    }

    // Sets the module's (one) knob to a notch, with its window centred there
    void SetNotch(ModuleInstance module, ModuleDef def, int notch) {
        if (module.knobs.Length == 0) return;
        int count = def.knobs[0].NotchCount(weapon.Tuning.knobNotches);
        module.knobs[0] = Knob.Centered(def.knobs[0].id, notch, Mathf.Max(1, module.knobs[0].width), count);
    }

    // The first lesson module sits before the second in the rack
    public bool OrderCorrect() {
        if (weapon == null) return true;
        List<ModuleInstance> modules = weapon.Patch.rack.modules;
        int a = modules.FindIndex(m => m != null && m.kind == firstModule), b = modules.FindIndex(m => m != null && m.kind == secondModule);
        return a >= 0 && b >= 0 && a < b;
    }

    // Debug / tests: what the player does in the rack
    public void FixOrder() {
        if (weapon == null || OrderCorrect()) return;
        Rack rack = weapon.Patch.rack;
        int b = rack.modules.FindIndex(m => m != null && m.kind == secondModule);
        if (b < 0) return;
        ModuleInstance module = rack.modules[b];
        rack.modules.RemoveAt(b);
        rack.modules.Add(module);
        weapon.RackChanged();
    }

    int NotesPlayed() => weapon != null && weapon.Runner != null ? weapon.Runner.NoteCount : 0;

    int TargetHits() {
        int n = 0;
        foreach (PracticeTarget t in Set.targets) n += t.Hits;
        return n;
    }

    // ---------------------------------------------------------------- the three bells

    void OnTriadRang(Chime chime) {
        // all three within a moment of each other: a chord
        foreach (Chime c in Set.triad) {
            if (Time.time - c.LastRung > 0.6f) return;
        }
        if (Time.time - lastChord < 1.2f) return;
        lastChord = Time.time;
        ChordsRung++;
        foreach (Chime c in Set.triad) {
            Fx.Ring(c.Ground, 1.4f, new Color(0.56f, 0.93f, 0.78f, 0.85f), 0.5f, 0.07f);
            ToneBox.Play(c.Hz * 2f, ToneBox.Bell, 0.12f);
        }
        if (Box != null && Box.Mood == MusicBoxRig.Mode.Idle) StartCoroutine(Cheer(0.7f));
    }

    float lastChord = -10f;

    // ---------------------------------------------------------------- places

    Vector2 Centre(StretchRoom R) => world.ToGround(R.Rect.Cx, R.Rect.Cy);

    // The way a room is walked (world ground)
    static Vector2 Travel(StretchRoom R) => R.axis == 'x' ? new Vector2(-1f, 0f) : new Vector2(0f, 1f);

    // A point `inside` metres in from the middle of the opening a room is entered by
    public Vector2 EntryPoint(StretchRoom R, float inside) {
        Opening o = R.open.Find(q => q.edge == R.entryEdge);
        float mid = o != null ? (o.a0 + o.a1) * 0.5f : (R.axis == 'x' ? R.Rect.Cy : R.Rect.Cx);
        Vector2 gen = R.axis == 'x' ? new Vector2(R.x1 - inside, mid) : new Vector2(mid, R.y1 - inside);
        return world.ToGround(gen.x, gen.y);
    }

    bool IsFight(StretchRoom R) => R != null && world.RoomOf(R.index) != null;

    // The player has gone on past a point by `metres` (along the way the room is walked)
    bool Beyond(StretchRoom R, Vector2 point, float metres) => Vector2.Dot(PlayerAt - point, Travel(R)) > metres;

    // Where the box stands at a door: in front of it, off to one side of the way through
    Vector2 Beside(StoneDoor door) => door.Front + Vector2.Perpendicular(door.Through) * 0.95f + door.Through * 0.5f;

    void SetTime(string time) {
        Atmosphere atmosphere = Atmosphere.Instance;
        if (atmosphere != null && atmosphere.Time != time)
            atmosphere.Set(time, atmosphere.Weather);
    }

    // ---------------------------------------------------------------- dying

    // Called by RunManager when the player dies: a fade, and back at the door of the room
    public bool HandleDeath() {
        if (handlingDeath) return true;
        handlingDeath = true;
        StartCoroutine(Respawn());
        return true;
    }

    IEnumerator Respawn() {
        yield return new WaitForSeconds(0.9f);
        StretchRoom R = world.CurrentStretchRoom ?? Set.RoomOfType(RoomTypes[Mathf.Min((int)Current, RoomTypes.Length - 1)]);
        System.Action back = () => {
            Room room = R != null ? world.RoomOf(R.index) : null;
            if (room != null && room.State != Room.Phase.Cleared) world.ResetRoom(room);
            EnemyProjectile.ClearAll();
            player.Revive();
            player.InputBlocked = false;
            player.Teleport(R != null ? EntryPoint(R, 0.45f) : Set.Mark("meadow", "start"));
            handlingDeath = false;
        };
        if (run != null && run.isActiveAndEnabled) run.FadeThrough(back);
        else back();
    }

    // ---------------------------------------------------------------- the rack plate

    float popupUntil;

    // Taking an effect: a plate that says where it went and how the rack is worked
    void ShowRackPopup(ModuleKind kind) {
        PopupTitle = Name(kind).ToUpper() + " EQUIPPED";
        string what = kind == ModuleKind.Chorus ? "Splits every note into a fan."
                    : kind == ModuleKind.Distortion ? "Lifts weak hits. Red numbers are its bonus."
                    : "Every note now runs through it.";
        bool order = kind == secondModule && Has(firstModule);
        PopupText = what + "\n" + (order ? "Effects run left to right: order matters." : "Effects shape every note you play.")
                  + "\n" + (order ? "Hold [TAB] for the rack, anywhere: drag " + Name(secondModule) + " after " + Name(firstModule) : "Hold [TAB] to open the rack, anywhere");
        popupUntil = Time.time + 12f;
    }

    // ---------------------------------------------------------------- per frame: standing prompts, banner

    Vector2 startedAt;
    bool moved, leaving;

    void Update() {
        if (Input.GetKeyDown(skipKey) && run != null && run.DebugKeys)
            SkipBeat();
        if (PopupTitle.Length > 0 && Time.time > popupUntil) {
            PopupTitle = "";
            PopupText = "";
        }

        // WASD until you have walked a little
        if (!moved && Vector2.Distance(PlayerAt, startedAt) > 1.5f) moved = true;
        if (!moved && Current == Beat.Meadow) MovePrompt.Show(player.transform, View.ScreenUp(1.9f), "WASD", "move");
        else MovePrompt.Hide();

        // a sign says what it says to whoever stands by it
        bool reading = false;
        foreach (var (world, text) in Set.signs) {
            if (Vector2.Distance(PlayerAt, world) > 2.6f) continue;
            SignPlate.ShowText(world + View.ScreenUp(1.25f), text);
            reading = true;
        }
        if (!reading) SignPlate.Hide();

        // the camp's door: straight into a city run, on a new seed
        if (Set.cityDoor.HasValue && !leaving && Vector2.Distance(PlayerAt, Set.cityDoor.Value) < 1.9f && !player.IsDead) {
            DoorPrompt.Show(player.transform, View.ScreenUp(1.9f), "E", "into the city");
            if (Input.GetKeyDown(KeyCode.E) || AutoInteract)
                EnterCity();
        } else {
            DoorPrompt.Hide();
        }
    }

    // Leaves the tutorial for a generated city run on a new seed (the launch menu's defaults otherwise)
    public void EnterCity() {
        if (leaving) return;
        leaving = true;
        CityRunRequested = true;
        var settings = new StretchSettings { seed = 0 };
        if (run != null && run.isActiveAndEnabled) run.FadeThrough(() => run.StartGenerated(settings));
    }

    GUIStyle popupTitleStyle, popupTextStyle, popupKeyStyle;

    void OnGUI() {
        if (HudVisibility.Hidden)
            return;
        if (PopupTitle.Length > 0) {
            popupTitleStyle ??= Faceplate.Label(24, Faceplate.Br6, TextAnchor.MiddleCenter);
            popupTextStyle ??= Faceplate.Label(19, Faceplate.Br5, TextAnchor.MiddleCenter);
            float s = Faceplate.GuiScale();
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float sw = Screen.width / s, sh = Screen.height / s;
            float fade = Mathf.Clamp01((popupUntil - Time.time) / 0.6f) * Mathf.Clamp01((Time.time - (popupUntil - 12f)) / 0.3f);
            GUI.color = new Color(1f, 1f, 1f, fade);
            // one short line each: what the effect does, the rule, the key
            string[] lines = PopupText.Split('\n');
            var plate = new Rect(Mathf.Round(sw * 0.5f - 290f), Mathf.Round(sh * 0.13f), 580f, 66f + lines.Length * 30f);
            Faceplate.Panel(plate);
            Faceplate.Engraved(new Rect(plate.x, plate.y + 12f, plate.width, 32f), PopupTitle, popupTitleStyle);
            HudDraw.Fill(new Rect(plate.x + 22f, plate.y + 50f, plate.width - 44f, 2f), Faceplate.Br1);
            for (int i = 0; i < lines.Length; i++) {
                bool key = lines[i].StartsWith("[");
                var line = new Rect(plate.x + 20f, plate.y + 58f + i * 30f, plate.width - 40f, 28f);
                if (key) {
                    int close = lines[i].IndexOf(']');
                    string cap = lines[i].Substring(1, close - 1), rest = lines[i].Substring(close + 1).Trim();
                    float cw = HudDraw.TextWidth(popupTextStyle, cap) + 16f, tw = HudDraw.TextWidth(popupTextStyle, rest);
                    float x0 = line.center.x - (cw + 10f + tw) * 0.5f;
                    var capRect = new Rect(x0, line.y + 1f, cw, 26f);
                    Faceplate.Lcd(capRect);
                    popupKeyStyle ??= Faceplate.Readout(18, Faceplate.Le3, TextAnchor.MiddleCenter);
                    GUI.Label(capRect, cap, popupKeyStyle);
                    GUI.Label(new Rect(capRect.xMax + 10f, line.y, tw + 4f, 28f), rest, popupTextStyle);
                }
                else {
                    GUI.Label(line, lines[i], popupTextStyle);
                }
            }
            GUI.color = Color.white;
            GUI.matrix = Matrix4x4.identity;
        }
        float age = Time.time - bannerAt;
        if (age < 0f || age > 9f)
            return;
        bannerTitle ??= Faceplate.Label(44, Faceplate.Br6, TextAnchor.MiddleCenter);
        bannerSub ??= Faceplate.Label(16, Faceplate.Br4, TextAnchor.MiddleCenter);
        float scale = Faceplate.GuiScale();
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float w = Screen.width / scale, h = Screen.height / scale;
        float a = Mathf.Clamp01(age / 0.8f) * Mathf.Clamp01((9f - age) / 1.5f);
        GUI.color = new Color(1f, 1f, 1f, a);
        HudDraw.Fill(new Rect(0f, h * 0.2f - 46f, w, 104f), new Color(Faceplate.Tw0.r, Faceplate.Tw0.g, Faceplate.Tw0.b, 0.55f));
        Faceplate.Engraved(new Rect(0f, h * 0.2f - 40f, w, 56f), "THE CAMP", bannerTitle);
        GUI.Label(new Rect(0f, h * 0.2f + 20f, w, 26f), "the city is across the valley  ·  [M] menu", bannerSub);
        GUI.color = Color.white;
    }
}

// Small helpers the director uses on the tutorial's props
public static class TutorialPropExtensions
{
    // A world point `height` metres above a bell's ground point
    public static Vector3 Ground3(this Chime chime, float height) => View.Lift(chime.Ground, height);
}
