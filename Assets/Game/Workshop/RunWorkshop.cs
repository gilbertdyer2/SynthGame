using System.Collections.Generic;
using UnityEngine;

// The run's workshop side, added by RunManager: a workbench in every room without waves (the
// lobby and safe zones like Stilt Row, and the safe rooms of a generated city stretch), and a
// part left behind when a combat room is cleared
// (a module most of the time, sometimes a synth; never Clock, Gate or Arpeggiator for now).
// Pickups are cleared when the run restarts; a player who left their synth on the ground gets a
// starter synth back then, so a new run can always be played.
// Placement is a draft: benches go beside the room's entry, rewards between the last
// player position and the exit, on free floor.
public class RunWorkshop : MonoBehaviour
{
    // Dev: rewards on room clear
    public static bool RewardDrops = true;
    // Dev: found synths keep the equipped synth's shape (off = any shape)
    public static bool SynthDropsKeepShape;

    [SerializeField] float synthDropChance = 0.25f;
    [Tooltip("Rarity weights for reward modules: Common, Rare, Epic, Legendary")]
    [SerializeField] float[] rarityWeights = { 0.6f, 0.28f, 0.1f, 0.02f };

    RunManager run;
    EnvelopeWeapon weapon;
    readonly HashSet<Room> equipped = new HashSet<Room>();
    readonly System.Random rng = new System.Random();

    void Awake() {
        run = GetComponent<RunManager>();
    }

    void Start() {
        weapon = FindObjectOfType<EnvelopeWeapon>();
        if (run == null)
            return;
        Equip(run.Rooms);
        run.RunStarted += PartPickup.ClearAll;
        run.RunStarted += GiveBackASynth;
        // A generated city stretch brings its own rooms (the tutorial's stretch hands out its own modules)
        run.GeneratedBuilt += world => {
            if (run.Tutorial == null)
                Equip(world.Rooms);
        };
    }

    void Equip(IReadOnlyList<Room> rooms) {
        foreach (var room in rooms) {
            if (room == null || equipped.Contains(room))
                continue;
            equipped.Add(room);
            room.Cleared += OnRoomCleared;
            if (room.WaveCount == 0)
                Workbench.Create(FreeSpot(room.EntryPosition + View.ScreenRight2D * 2.5f + View.ScreenUp2D * 1.5f, room.EntryPosition), room.transform);
        }
    }

    void OnDestroy() {
        foreach (var room in equipped) {
            if (room != null)
                room.Cleared -= OnRoomCleared;
        }
        if (run != null) {
            run.RunStarted -= PartPickup.ClearAll;
            run.RunStarted -= GiveBackASynth;
        }
    }

    // Parts on the ground are cleared when a run starts: a synth left there would be lost, so a
    // player without one gets a starter synth
    void GiveBackASynth() {
        if (weapon == null || weapon.Patch.HasSynth)
            return;
        SynthUnit.Starter().ApplyTo(weapon.Patch);
        weapon.RackChanged();
    }

    void OnRoomCleared(Room room) {
        if (!RewardDrops || weapon == null || room.WaveCount == 0)
            return;
        Vector2 player = PlayerController.Instance != null ? (Vector2)PlayerController.Instance.transform.position : room.EntryPosition;
        Vector2 exit = room.ExitDoor != null ? (Vector2)room.ExitDoor.transform.position : room.Bounds.center;
        Vector2 spot = FreeSpot(Vector2.Lerp(player, exit, 0.5f), player);
        DropReward(spot);
    }

    public void DropReward(Vector2 at) {
        SynthTuning tuning = weapon.Tuning;
        if (rng.NextDouble() < synthDropChance) {
            EnvelopeShapeKind? shape = SynthDropsKeepShape ? weapon.Patch.shape : (EnvelopeShapeKind?)null;
            PartPickup.Drop(SynthUnit.Roll(rng, tuning, shape, tuning.synthDriftChance), at);
            return;
        }
        var kinds = DroppedKinds;
        ModuleKind kind = kinds[rng.Next(0, kinds.Count)];
        PartPickup.Drop(ModuleInstance.Roll(tuning.GetModule(kind), RollRarity(), rng, tuning), at, tuning);
    }

    // Module kinds that don't drop in a run for now (the F1 dev panel still spawns them)
    public static readonly ModuleKind[] NotDropped = { ModuleKind.Clock, ModuleKind.Gate, ModuleKind.Arpeggiator };

    // Every module kind a room-clear reward can be
    public static List<ModuleKind> DroppedKinds {
        get {
            var kinds = new List<ModuleKind>((ModuleKind[])System.Enum.GetValues(typeof(ModuleKind)));
            kinds.RemoveAll(k => System.Array.IndexOf(NotDropped, k) >= 0);
            return kinds;
        }
    }

    Rarity RollRarity() {
        float total = 0f;
        foreach (float w in rarityWeights) total += w;
        float roll = (float)rng.NextDouble() * total;
        for (int i = 0; i < rarityWeights.Length; i++) {
            roll -= rarityWeights[i];
            if (roll <= 0f)
                return (Rarity)i;
        }
        return Rarity.Common;
    }

    // The nearest spot to `wanted` with nothing solid around it, searching outward; falls back to `fallback`
    public static Vector2 FreeSpot(Vector2 wanted, Vector2 fallback, float clearance = 1f) {
        if (!Obstacles.OverlapCircle(wanted, clearance))
            return wanted;
        for (float r = 0.5f; r <= 6f; r += 0.5f) {
            for (int a = 0; a < 12; a++) {
                float angle = a * Mathf.PI * 2f / 12f;
                Vector2 p = wanted + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
                if (!Obstacles.OverlapCircle(p, clearance))
                    return p;
            }
        }
        return fallback;
    }
}
