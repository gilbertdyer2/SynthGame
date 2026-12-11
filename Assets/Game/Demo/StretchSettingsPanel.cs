using System;
using UnityEngine;

// The generated city's settings (the cog after City Run on the title screen, dev mode only): seed,
// area, flow, climb, indoor rooms, veils, time and weather, sizes and rates, what's included, and
// a second page of which room types may appear. MenuDraw look; saved as you change them.
public class StretchSettingsPanel
{
    public StretchSettings Settings { get; private set; }
    bool roomTypes;
    string seedText;
    Vector2 typesScroll;

    static readonly string[] AreaIds = { "low", "terraces", "gardens", "concert" };
    static readonly string[] SeedNames = { "RANDOM", "FIXED" };
    static readonly string[] IncludeNames = { "ENEMIES", "AUTHORED ROOMS", "FINALE" };

    public StretchSettingsPanel() {
        Settings = StretchSettings.Load();
        seedText = Settings.seed.ToString();
    }

    // Esc on the room types page goes back to the settings
    public bool Back() {
        if (!roomTypes) return false;
        roomTypes = false;
        return true;
    }

    // Draws the page and the bar; returns "play", "back" or null
    public string Draw(Vector2 size) {
        return roomTypes ? DrawRoomTypes(size) : DrawSettings(size);
    }

    string DrawSettings(Vector2 size) {
        MenuDraw.Heading("CITY GENERATION");
        StretchSettings s = Settings;
        bool changed = false;
        float top = MenuDraw.PanelTop;
        Rect inner = MenuDraw.Panel(new Rect(MenuDraw.Margin, top, size.x - MenuDraw.Margin * 2f, size.y - MenuDraw.BarHeight - 30f - top));
        float colWidth = (inner.width - 60f) * 0.5f;
        var left = new Rect(inner.x, inner.y, colWidth, inner.height);
        var right = new Rect(inner.x + colWidth + 60f, inner.y, colWidth, inner.height);

        // ---------------- left: what kind of stretch
        float y = left.y;
        float seedRowY = y;
        int seedMode = MenuDraw.Options(ref y, left, "SEED", SeedNames, s.seed == 0 ? 0 : 1);
        if (seedMode == 0 && s.seed != 0) { s.seed = 0; changed = true; }
        if (seedMode == 1 && s.seed == 0) { s.seed = UnityEngine.Random.Range(1, 99999); seedText = s.seed.ToString(); changed = true; }
        if (s.seed != 0) {
            float x = left.x + MenuDraw.LabelWidth + MenuDraw.SmallWidth("RANDOM") + MenuDraw.SmallWidth("FIXED") + 24f;
            string typed = GUI.TextField(new Rect(x, seedRowY + 4f, 90f, MenuDraw.RowHeight - 8f), seedText, 6, MenuDraw.ValueStyle);
            if (typed != seedText) {
                seedText = typed;
                if (int.TryParse(typed, out int parsed) && parsed > 0) { s.seed = parsed; changed = true; }
            }
            if (MenuDraw.Small(new Rect(x + 96f, seedRowY, MenuDraw.SmallWidth("NEW"), MenuDraw.RowHeight), "NEW")) {
                s.seed = UnityEngine.Random.Range(1, 99999);
                seedText = s.seed.ToString();
                changed = true;
            }
        }

        var areaNames = new string[AreaIds.Length];
        for (int i = 0; i < AreaIds.Length; i++) {
            AreaDef a = RoomCatalog.Default.Area(AreaIds[i]);
            areaNames[i] = a != null && a.id == AreaIds[i] ? a.name.ToUpperInvariant() : AreaIds[i].ToUpperInvariant();
        }
        changed |= Pick(ref s.area, ref y, left, "AREA", AreaIds, areaNames);
        changed |= Pick(ref s.flow, ref y, left, "FLOW", StretchSettings.Flows, Array.ConvertAll(StretchSettings.FlowNames, n => n.ToUpperInvariant()));
        changed |= Pick(ref s.climb, ref y, left, "CLIMB", StretchSettings.Climbs, new[] { "TERRACED", "ROLLING", "STEADY" });
        changed |= Pick(ref s.indoorAs, ref y, left, "INDOOR AS", StretchSettings.IndoorModes, new[] { "SIDE ROOMS", "BOTH", "ON THE PATH" });
        changed |= Pick(ref s.veils, ref y, left, "VEILS", StretchSettings.VeilModes, new[] { "ALL OPENINGS", "EXIT ONLY", "OFF" });
        changed |= Step(ref s.time, MenuDraw.Row(ref y, left), "TIME", Atmosphere.TimeNames);
        changed |= Step(ref s.weather, MenuDraw.Row(ref y, left), "WEATHER", Atmosphere.WeatherNames);

        // ---------------- right: how much of what
        y = right.y;
        float rooms = Mathf.InverseLerp(3f, 14f, s.rooms);
        float nextRooms = MenuDraw.Slider(MenuDraw.Row(ref y, right), "ROOMS", rooms, s.rooms.ToString());
        if (nextRooms != rooms) { s.rooms = Mathf.RoundToInt(Mathf.Lerp(3f, 14f, nextRooms)); changed = true; }
        float sizeT = Mathf.InverseLerp(0.9f, 1.8f, s.size);
        float nextSize = MenuDraw.Slider(MenuDraw.Row(ref y, right), "ROOM SIZE", sizeT, "x" + s.size.ToString("0.00"));
        if (nextSize != sizeT) { s.size = Mathf.Lerp(0.9f, 1.8f, nextSize); changed = true; }
        changed |= Rate(ref s.specials, MenuDraw.Row(ref y, right), "SPECIALS");
        changed |= Rate(ref s.stairFights, MenuDraw.Row(ref y, right), "STAIR FIGHTS");
        changed |= Rate(ref s.indoor, MenuDraw.Row(ref y, right), "INDOOR ROOMS");
        changed |= Rate(ref s.indoorRuns, MenuDraw.Row(ref y, right), "INDOOR RUNS");
        changed |= Rate(ref s.alleys, MenuDraw.Row(ref y, right), "ALLEYS");
        int flip = MenuDraw.Toggles(ref y, right, "INCLUDE", IncludeNames, new[] { s.fights, s.useVariants, s.ending });
        if (flip == 0) s.fights = !s.fights;
        if (flip == 1) s.useVariants = !s.useVariants;
        if (flip == 2) s.ending = !s.ending;
        changed |= flip >= 0;

        string result = null;
        int clicked = MenuDraw.Bar(size, new[] { MenuDraw.Item.Word("PLAY"), MenuDraw.Item.Word("ROOM TYPES"), MenuDraw.Item.Word("DEFAULTS"), MenuDraw.Item.Word("BACK") });
        if (clicked == 0) result = "play";
        if (clicked == 1) roomTypes = true;
        if (clicked == 2) {
            Settings = new StretchSettings();
            seedText = "0";
            changed = true;
        }
        if (clicked == 3) result = "back";
        if (changed)
            Settings.Save();
        return result;
    }

    // Every room type the generator may use; click one to leave it out
    string DrawRoomTypes(Vector2 size) {
        MenuDraw.Heading("ROOM TYPES");
        StretchSettings s = Settings;
        RoomCatalog catalog = RoomCatalog.Default;
        float top = MenuDraw.PanelTop;
        Rect inner = MenuDraw.Panel(new Rect(MenuDraw.Margin, top, size.x - MenuDraw.Margin * 2f, size.y - MenuDraw.BarHeight - 30f - top));
        const int columns = 4;
        float cell = (inner.width - 20f) / columns;
        int count = 0;
        foreach (RoomTypeDef t in catalog.types) if (!t.hidden) count++;
        var content = new Rect(0f, 0f, inner.width - 20f, Mathf.Ceil(count / (float)columns) * (MenuDraw.RowHeight + 4f));
        typesScroll = GUI.BeginScrollView(inner, typesScroll, content);
        bool changed = false;
        int k = 0;
        foreach (RoomTypeDef t in catalog.types) {
            if (t.hidden) continue;
            bool on = t.enabled && !s.Disabled(t.id);
            var r = new Rect((k % columns) * cell, (k / columns) * (MenuDraw.RowHeight + 4f), cell - 8f, MenuDraw.RowHeight);
            if (MenuDraw.Switch(r, t.name.ToUpperInvariant(), on) && t.enabled) {
                s.SetDisabled(t.id, on);
                changed = true;
            }
            k++;
        }
        GUI.EndScrollView();
        if (changed)
            s.Save();
        if (MenuDraw.Bar(size, new[] { MenuDraw.Item.Word("BACK") }) == 0)
            roomTypes = false;
        return null;
    }

    static bool Pick(ref string current, ref float y, Rect area, string name, string[] ids, string[] names) {
        int i = Array.IndexOf(ids, current ?? "");
        int next = MenuDraw.Options(ref y, area, name, names, i);
        if (next == i || next < 0) return false;
        current = ids[next];
        return true;
    }

    // "" is the area's own; the arrows step through it and the names
    static bool Step(ref string current, Rect row, string name, string[] names) {
        string shown = string.IsNullOrEmpty(current) ? "AREA'S OWN" : Atmosphere.Label(current).ToUpperInvariant();
        int step = MenuDraw.Stepper(row, name, shown);
        if (step == 0) return false;
        var all = new string[names.Length + 1];
        all[0] = "";
        Array.Copy(names, 0, all, 1, names.Length);
        int i = Mathf.Max(0, Array.IndexOf(all, current ?? ""));
        current = all[(i + step + all.Length) % all.Length];
        return true;
    }

    static bool Rate(ref float value, Rect row, string name) {
        float next = MenuDraw.Slider01(row, name, value);
        if (next == value) return false;
        value = next;
        return true;
    }
}
