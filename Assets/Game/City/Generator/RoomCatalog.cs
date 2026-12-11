using System;
using System.Collections.Generic;
using UnityEngine;

// One sub-environment band of the climb: its materials, planting, dressing and default time and weather
[Serializable]
public class AreaDef
{
    public string id;
    public string name;
    [TextArea] public string blurb;
    public string floor = "paving", alt = "paving", trim = "stoneTop", parapet = "plaster", retain = "retain";
    public string[] facades = { "facade" };
    public string[] roofs = { "roofTar" };
    public string tree = "fig", bush = "moss";
    public string time = "dusk", weather = "clear";
    [Tooltip("Share of windows that are lit")]
    public float lit = 0.1f;
    [Tooltip("Props scattered along back edges")]
    public string[] props = { "bin", "crate" };
    [Tooltip("Set-dressing kits (busker, cafe, laundry, crates, rehearsal, garden, tram)")]
    public string[] kits = { "busker", "cafe" };
    [Tooltip("How built-up the city around the path is")]
    public float density = 0.5f;
}

// One kind of room the generator can place. Class: O open (release), M middle, T tight (tension),
// S special non-combat, C connector piece. L = length along travel, W = width across.
[Serializable]
public class RoomTypeDef
{
    public string id;
    public string name;
    public bool enabled = true;
    public char cls = 'M';
    [Range(0f, 1f)] public float tension = 0.5f;
    public Vector2 length = new Vector2(14f, 16f);
    public Vector2 width = new Vector2(14f, 16f);
    [Tooltip("How often it is picked among rooms of its class")]
    public float weight = 1f;
    [Tooltip("Areas it can appear in (empty = all)")]
    public string[] areas = new string[0];
    [Tooltip("Height the room climbs inside itself (ledge, stair rooms)")]
    public float rise;
    [Tooltip("Keeps its axis: the next room continues straight on")]
    public bool straight;
    public bool special;
    public bool combat = true;
    [Tooltip("Ends the stretch (the area's big fight)")]
    public bool end;
    public bool hidden;
    public bool indoor;
    [Tooltip("Close-quarters indoor room: only appears in indoor runs or as a side room")]
    public bool close;
    [Tooltip("Enemy budget multiplier")]
    public float spawnScale = 1f;
    [TextArea] public string about;
    [TextArea] public string play;
    [Header("Authored variants")]
    [Tooltip("Hand-edited rooms of this type (made with Bake in the Room Generator window, edited in the Room Editor)")]
    public List<RoomLayout> variants = new List<RoomLayout>();
    [Tooltip("Chance a room of this type uses one of the variants instead of being generated")]
    [Range(0f, 1f)] public float variantChance = 0.5f;

    public bool InArea(string area) => areas == null || areas.Length == 0 || Array.IndexOf(areas, area) >= 0;
    public bool HasVariants {
        get {
            foreach (RoomLayout v in variants) {
                if (v != null)
                    return true;
            }
            return false;
        }
    }
}

// Everything the stretch generator can place: areas and room types. A ScriptableObject so new
// types, sizes, weights and authored variants are data (edit it in SynthGame > City > Room
// Generator, or the inspector). The procedural builder for a type is looked up by its id; a type
// without a builder of its own is built as a plaza or from its variants.
[CreateAssetMenu(menuName = "SynthGame/Room Catalog", fileName = "RoomCatalog")]
public class RoomCatalog : ScriptableObject
{
    public const string ResourcePath = "SynthGame/RoomCatalog";

    public List<AreaDef> areas = new List<AreaDef>();
    public List<RoomTypeDef> types = new List<RoomTypeDef>();

    static RoomCatalog instance;

    // The project's catalog (Resources), or the built-in defaults when there is none
    public static RoomCatalog Default {
        get {
            if (instance == null) {
                instance = Resources.Load<RoomCatalog>(ResourcePath);
                if (instance == null) {
                    instance = CreateInstance<RoomCatalog>();
                    instance.hideFlags = HideFlags.DontSave;
                    instance.ResetToDefaults();
                }
                else if (instance.Type("meadow") == null) {
                    // an asset older than the newest default types still gets them (in memory)
                    instance.AddMissingDefaults();
                }
            }
            return instance;
        }
    }

    public AreaDef Area(string id) {
        foreach (AreaDef a in areas) {
            if (a.id == id)
                return a;
        }
        return areas.Count > 0 ? areas[0] : null;
    }

    public RoomTypeDef Type(string id) {
        foreach (RoomTypeDef t in types) {
            if (t.id == id)
                return t;
        }
        return null;
    }

    // Adds any default type or area the catalog is missing (keeps edits to existing ones)
    public void AddMissingDefaults() {
        var defaults = CreateInstance<RoomCatalog>();
        defaults.ResetToDefaults();
        foreach (AreaDef a in defaults.areas) {
            if (!areas.Exists(x => x.id == a.id))
                areas.Add(a);
        }
        foreach (RoomTypeDef t in defaults.types) {
            if (Type(t.id) == null)
                types.Add(t);
        }
        if (Application.isPlaying)
            Destroy(defaults);
        else
            DestroyImmediate(defaults);
    }

    public void ResetToDefaults() {
        areas = DefaultAreas();
        types = DefaultTypes();
    }

    static List<AreaDef> DefaultAreas() => new List<AreaDef> {
        new AreaDef { id = "low", name = "Low city", blurb = "Street music and jazz: plaster tenements, arcades, stairs worn by buskers.",
            floor = "paving", alt = "paving", trim = "stoneTop", parapet = "plaster", retain = "retain",
            facades = new[] { "facade", "facadeDark", "facadeBrick" }, roofs = new[] { "roofTar", "roofTar", "roofGarden" },
            tree = "fig", bush = "moss", time = "dusk", weather = "clear", lit = 0.12f,
            props = new[] { "speakerPole", "bin", "bike", "caseOpen" }, kits = new[] { "busker", "cafe", "laundry", "tram" }, density = 0.62f },
        new AreaDef { id = "terraces", name = "Market terraces", blurb = "Everyday life stacked up the slope: stalls, crates, laundry lines, warm plaster.",
            floor = "paving", alt = "boards", trim = "stoneTop", parapet = "plasterWarm", retain = "retain",
            facades = new[] { "facadeWarm", "facadeWarm", "facade" }, roofs = new[] { "roofGarden", "roofTar" },
            tree = "fig", bush = "fern", time = "morning", weather = "mist", lit = 0.06f,
            props = new[] { "pot", "crate", "barrel", "bike", "lantern" }, kits = new[] { "laundry", "crates", "busker", "cafe" }, density = 0.58f },
        new AreaDef { id = "gardens", name = "Civic gardens", blurb = "Nicer plazas: gravel walks, hedges, fountains, bandshells, a glasshouse.",
            floor = "gravel", alt = "paving", trim = "stoneTop", parapet = "plaster", retain = "retain",
            facades = new[] { "facade", "facadeWarm" }, roofs = new[] { "roofGarden", "roofGarden", "roofTar" },
            tree = "leaf", bush = "leaf", time = "overcast", weather = "clear", lit = 0.05f,
            props = new[] { "bannerG", "pot", "chairRow", "stand" }, kits = new[] { "rehearsal", "cafe", "garden" }, density = 0.3f },
        new AreaDef { id = "concert", name = "Concert district", blurb = "Grand and quiet: marble, colonnades, opera stairs, first snow.",
            floor = "marbleTile", alt = "stoneTop", trim = "stoneTop", parapet = "marble", retain = "marble",
            facades = new[] { "facadeMarble", "facadeMarble", "facade" }, roofs = new[] { "roofTar", "roofGarden" },
            tree = "leaf", bush = "moss", time = "overcast", weather = "snow", lit = 0.2f,
            props = new[] { "bannerV", "statue", "stand", "bannerV" }, kits = new[] { "rehearsal", "tram", "cafe" }, density = 0.45f },
    };

    static RoomTypeDef T(string id, string name, char cls, float t, float l0, float l1, float w0, float w1, float w, string about, string play) =>
        new RoomTypeDef { id = id, name = name, cls = cls, tension = t, length = new Vector2(l0, l1), width = new Vector2(w0, w1), weight = w, about = about, play = play };

    static List<RoomTypeDef> DefaultTypes() {
        var list = new List<RoomTypeDef> {
            T("plaza", "Plaza", 'O', .15f, 16, 19, 16, 19, 3, "A neighbourhood square: benches under trees, a fountain or a statue in the middle, the cafés long shut.", "Space to move and to read big attacks; the centrepiece is the one thing to circle."),
            T("terrace", "Long terrace", 'O', .3f, 10, 12, 19, 23, 2, "A long shelf on the hillside: planters and benches against the wall behind, a parapet and the view in front.", "The fight comes along the shelf, so you keep turning to one flank or the other."),
            T("court", "Courtyard", 'M', .45f, 13, 15, 13, 15, 2, "A courtyard between buildings: shopfronts on two sides, a well, washing on the line.", "Corners matter; the well is the one thing to put between you and a charge."),
            T("street", "Street", 'M', .5f, 19, 23, 10, 11, 2, "A climbing street: a road down the middle, kiosks and benches on the pavements.", "The road is open ground; the pavements hold the clutter."),
            T("market", "Market lanes", 'M', .5f, 15, 18, 15, 18, 2, "Stall rows under coloured awnings along the back, crates everywhere, one lane through the middle.", "Enemies shelter behind counters; notes fly over the low ones."),
            T("water", "Water court", 'M', .4f, 15, 17, 15, 17, 1.5f, "An old water garden: two channels with footbridges, reeds growing out of the stone.", "Channels stop your feet but not your notes; fights bunch up at the footbridges."),
            T("rooftops", "Rooftops", 'M', .55f, 15, 17, 14, 16, 1.5f, "The flat roofs of a block, at different heights, joined by planks: water tanks, AC units, washing.", "Short drops and planks between roofs; the gaps are where you lose ground."),
            T("ledge", "Ledge climb", 'T', .85f, 19, 22, 6, 7, 2.5f, "A narrow walkway climbing along a wall in three short flights, the drop beside you.", "The tightest climb: you fight on the steps with nowhere wide to go."),
            T("stairhall", "Stair fight", 'T', .7f, 14, 16, 11, 13, 1, "A grand public stair with two landings and planters at the sides.", "Fight upward: the shooter holds the top while the small ones pour down."),
            T("bridge", "Bridge", 'T', .6f, 18, 22, 6, 7, 1.5f, "A footbridge over the gap between two terraces, lamps on the railings.", "Open on both sides and narrow underfoot; flyers love it."),
            T("overlook", "Overlook", 'O', .05f, 9, 11, 16, 19, 1, "A small terrace at the edge with a bench and a coin telescope pointed at the crown.", "No fight: a breath, and a look at where you are going."),
            T("buskers", "Busker's Steps", 'O', .25f, 16, 18, 16, 18, 1, "The busking corner: a low stage, an abandoned upright piano, open cases still holding coins.", "The stage is a perch at the back; the piano answers your notes."),
            T("bandshell", "Bandshell", 'O', .2f, 17, 19, 17, 19, 1, "A shell stage in the park with rows of chairs still facing it.", "The lawn is open; the chairs line the sides."),
            T("melody", "Melody door", 'S', .1f, 9, 10, 11, 12, 1, "A quiet court with a stone door etched with a melody.", "Echo the melody to open an alcove with a reward. Optional."),
            T("safe", "Safe zone", 'S', 0f, 10, 11, 12, 13, 1, "A warm room seen as a cutaway: recording studio, record shop, luthier or glasshouse, with the workbench inside.", "Never a fight. Rest, retune, and a resident who speaks in notes."),
            T("reward", "Reward landing", 'S', .1f, 7, 8, 8, 9, 1, "A small landing with the reward on a plinth, a bench and two trees.", "A short breath before the next climb."),
            T("miniboss", "Miniboss plaza", 'O', .2f, 20, 22, 20, 22, 0, "The area's main square: a stopped tram, a clock tower base, café tables, planters in a ring.", "The big fight of the area, with room to circle."),
            T("amphi", "The amphitheater", 'O', .2f, 22, 24, 24, 26, 0, "The open-air amphitheater at the crown: tiers rise behind the stage, the whole city below.", "The finale, and the last human."),
            T("alley", "Alley", 'T', .8f, 13, 16, 5.5f, 6.5f, 2, "A narrow lane between buildings: shopfronts close on one side, a parapet on the other.", "Close quarters: everything comes at you down one line."),
            T("grand", "Grand square", 'O', .1f, 25, 29, 23, 27, .7f, "A civic square two screens across: a stopped tram along one side, café tables, a clock tower base.", "The biggest breath in a stretch: room to run, and the most enemies at once."),
            T("arcade", "Covered arcade", 'T', .75f, 16, 20, 6, 7, 1, "A covered shopping arcade: shop windows down one side, tiled floor, benches in the middle.", "A long, narrow fight with the shop windows at your back."),
            T("stairwell", "Stairwell", 'T', .8f, 11, 13, 7, 8, 1, "A tenement stairwell: tiled walls, a handrail, one flight and a landing.", "Close quarters on the steps; the fight comes down at you."),
            T("backrooms", "Back rooms", 'T', .7f, 11, 13, 10, 12, 1, "Storerooms behind the shops: partition walls, shelves, crates stacked high.", "Short sightlines; enemies come round the partitions."),
            T("club", "Bar and stage", 'M', .55f, 13, 15, 12, 14, 1, "A bar with a small stage: round tables, the counter along the back wall, lamps still warm.", "Close and dim. Tables break up the floor, and the stage is a step up in the corner."),
            T("shop", "Corner shop", 'T', .7f, 11, 13, 9, 10, 1, "A corner shop: shelves of tins and jars, a counter, crates in the aisle.", "A short, close fight in the aisles between the counters."),
            T("hall", "Assembly hall", 'O', .3f, 16, 18, 15, 17, 1, "An assembly hall: tall windows, a wooden floor, rows of chairs pushed to the walls.", "Open and bright inside; the chairs line the edges."),
            T("concourse", "Station concourse", 'O', .25f, 20, 23, 15, 17, 1, "A station concourse: a long hall with tall windows, the departure board still up, benches in rows.", "A big indoor breath; pillars stand only along the walls."),
            T("glasshouse", "Glasshouse", 'M', .45f, 15, 17, 13, 15, 1, "An overgrown glasshouse: planting beds, a gravel path, a piano among the palms.", "The beds stop your feet; the glass roof hides nothing."),
            T("landing", "Landing", 'C', .3f, 6, 7, 6.5f, 7.5f, 0, "A small flat landing between flights.", "A flat rest between flights."),
            // the tutorial's own rooms (hidden: the climb's planner never picks them)
            T("meadow", "Meadow overlook", 'S', 0f, 26, 26, 24, 24, 0, "A meadow above the valley, outside the city: the old road, an overlook, the outer wall and its stone door.", "Where the tutorial begins: no fight."),
            T("workshop", "Instrument workshop", 'S', 0f, 13, 13, 12, 12, 0, "A repair workshop: a bench of modules, bookcases of scores, bells on a rack, instruments waiting to be mended.", "Safe. The first effect is found here; three bookcases and three bells answer a split note."),
            T("rehearsal", "Rehearsal room", 'S', 0f, 15, 15, 13, 13, 0, "A rehearsal room: tall windows, an upright piano, stands, and three practice targets.", "Safe. A second effect, and room to hear what the order of two effects does."),
            T("camp", "Camp", 'S', 0f, 26, 26, 24, 24, 0, "A camp in a small ruined garden on a cliff outside the city: tents round a fire, a workbench, the city across the valley.", "Where the tutorial ends, and where runs begin."),
        };
        RoomTypeDef Get(string id) => list.Find(t => t.id == id);
        Get("street").areas = new[] { "low", "terraces", "concert" };
        Get("market").areas = new[] { "terraces", "low" };
        Get("water").areas = new[] { "gardens", "low", "terraces" };
        Get("rooftops").areas = new[] { "low", "terraces" };
        Get("buskers").areas = new[] { "low", "terraces" };
        Get("bandshell").areas = new[] { "gardens", "concert" };
        Get("amphi").areas = new[] { "concert" };
        Get("grand").areas = new[] { "low", "gardens", "concert" };
        Get("club").areas = new[] { "low", "terraces" };
        Get("shop").areas = new[] { "terraces", "low" };
        Get("hall").areas = new[] { "gardens", "concert" };
        Get("concourse").areas = new[] { "low", "concert", "terraces" };
        Get("glasshouse").areas = new[] { "gardens" };
        foreach (string id in new[] { "ledge", "stairhall", "bridge", "stairwell" })
            Get(id).straight = true;
        Get("ledge").rise = 3f;
        Get("stairhall").rise = 4.5f;
        Get("stairwell").rise = 3.4f;
        foreach (string id in new[] { "overlook", "buskers", "bandshell", "melody", "safe", "reward", "miniboss", "amphi", "meadow", "workshop", "rehearsal", "camp" })
            Get(id).special = true;
        foreach (string id in new[] { "overlook", "melody", "safe", "reward", "landing", "meadow", "workshop", "rehearsal", "camp" })
            Get(id).combat = false;
        foreach (string id in new[] { "meadow", "workshop", "rehearsal", "camp" })
            Get(id).hidden = true;
        Get("workshop").indoor = true;
        Get("rehearsal").indoor = true;
        Get("miniboss").end = true;
        Get("amphi").end = true;
        Get("landing").hidden = true;
        foreach (string id in new[] { "arcade", "stairwell", "backrooms", "club", "shop", "hall", "concourse", "glasshouse" })
            Get(id).indoor = true;
        foreach (string id in new[] { "arcade", "stairwell", "backrooms" })
            Get(id).close = true;
        return list;
    }
}
