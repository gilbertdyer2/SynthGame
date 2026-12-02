using System;
using UnityEngine;

// The generated city's settings (the gear next to "City run" on the launch menu): seed, area, flow,
// climb, sizes and rates, veils, time and weather, and which room types may appear. IMGUI in the
// Faceplate look, laid out in the 1600x900 reference space. Changes are saved as you make them.
public class StretchSettingsPanel
{
    public const float Width = 1100f, Height = 760f;

    public StretchSettings Settings { get; private set; }
    string seedText;
    Vector2 typesScroll;
    GUIStyle title, label, small, value, button, lit, hint, track, thumb;

    static readonly string[] AreaIds = { "low", "terraces", "gardens", "concert" };

    public StretchSettingsPanel() {
        Settings = StretchSettings.Load();
        seedText = Settings.seed.ToString();
    }

    void Styles() {
        if (title != null) return;
        title = Faceplate.Label(26, Faceplate.Br6, TextAnchor.MiddleCenter);
        label = Faceplate.Label(13, Faceplate.Br5);
        small = Faceplate.Label(11, Faceplate.Tw6, TextAnchor.MiddleLeft, true);
        value = Faceplate.Readout(13, Faceplate.Le3, TextAnchor.MiddleCenter);
        button = Faceplate.Button(12);
        lit = Faceplate.Button(12, true);
        hint = Faceplate.Label(11, Faceplate.Tw6, TextAnchor.MiddleCenter);
        track = new GUIStyle { fixedHeight = 0f };
        thumb = new GUIStyle { fixedWidth = 14f, fixedHeight = 24f };
    }

    // Draws the panel; returns "play", "back" or null
    public string Draw(Rect plate) {
        Styles();
        Faceplate.Panel(plate);
        Faceplate.Engraved(new Rect(plate.x, plate.y + 12f, plate.width, 36f), "CITY RUN SETTINGS", title);
        HudDraw.Fill(new Rect(plate.x + 24f, plate.y + 52f, plate.width - 48f, 2f), Faceplate.Br1);
        StretchSettings s = Settings;
        bool changed = false;
        RoomCatalog catalog = RoomCatalog.Default;

        // ---------------- left column: what kind of stretch
        float x = plate.x + 30f, y = plate.y + 68f, w = 500f;
        Faceplate.Engraved(new Rect(x, y, 80f, 26f), "SEED", label);
        var seedRect = new Rect(x + 86f, y, 120f, 26f);
        Faceplate.Lcd(seedRect);
        string typed = GUI.TextField(Faceplate.Inset(seedRect, 3f), seedText, 6, value);
        if (typed != seedText) {
            seedText = typed;
            if (int.TryParse(typed, out int parsed) && parsed >= 0) { s.seed = parsed; changed = true; }
        }
        if (GUI.Button(new Rect(x + 214f, y, 70f, 26f), "NEW", button)) {
            s.seed = UnityEngine.Random.Range(1, 99999);
            seedText = s.seed.ToString();
            changed = true;
        }
        if (GUI.Button(new Rect(x + 290f, y, 120f, 26f), "EVERY RUN", s.seed == 0 ? lit : button)) {
            s.seed = 0;
            seedText = "0";
            changed = true;
        }
        GUI.Label(new Rect(x + 416f, y, 90f, 26f), s.seed == 0 ? "new each run" : "fixed", small);
        y += 38f;

        var areaNames = new string[AreaIds.Length];
        for (int i = 0; i < AreaIds.Length; i++) {
            AreaDef a = catalog.Area(AreaIds[i]);
            areaNames[i] = a != null && a.id == AreaIds[i] ? a.name.ToUpperInvariant() : AreaIds[i].ToUpperInvariant();
        }
        changed |= Choice(ref s.area, "AREA", AreaIds, areaNames, x, ref y, w, 2);
        AreaDef area = catalog.Area(s.area);
        if (area != null) {
            GUI.Label(new Rect(x + 86f, y - 4f, w - 86f, 30f), area.blurb, small);
            y += 30f;
        }
        changed |= Choice(ref s.flow, "FLOW", StretchSettings.Flows, Array.ConvertAll(StretchSettings.FlowNames, n => n.ToUpperInvariant()), x, ref y, w, 2);
        changed |= Choice(ref s.climb, "CLIMB", StretchSettings.Climbs, new[] { "TERRACED", "ROLLING", "STEADY" }, x, ref y, w, 3);
        string[] times = Atmosphere.TimeNames, weathers = Atmosphere.WeatherNames;
        changed |= Choice(ref s.time, "TIME", Prepend("", times), Prepend("AREA", Array.ConvertAll(times, t => Atmosphere.Label(t).ToUpperInvariant())), x, ref y, w, 5);
        changed |= Choice(ref s.weather, "WEATHER", Prepend("", weathers), Prepend("AREA", Array.ConvertAll(weathers, t => Atmosphere.Label(t).ToUpperInvariant())), x, ref y, w, 3);
        changed |= Choice(ref s.veils, "VEILS", StretchSettings.VeilModes, new[] { "ALL OPENINGS", "EXIT ONLY", "OFF" }, x, ref y, w, 3);
        changed |= Choice(ref s.indoorAs, "INDOOR", StretchSettings.IndoorModes, new[] { "SIDE ROOMS", "BOTH", "ON THE PATH" }, x, ref y, w, 3);
        float tx = x + 86f;
        changed |= Toggle(new Rect(tx, y, 150f, 26f), "ENEMIES", ref s.fights);
        changed |= Toggle(new Rect(tx + 158f, y, 170f, 26f), "AUTHORED ROOMS", ref s.useVariants);
        changed |= Toggle(new Rect(tx + 336f, y, 120f, 26f), "FINALE", ref s.ending);

        // ---------------- right column: how much of what
        float rx = plate.x + 570f, ry = plate.y + 68f, rw = 500f;
        float rooms = s.rooms;
        changed |= Fader(new Rect(rx, ry, rw, 26f), "ROOMS", ref rooms, 3f, 14f, rooms.ToString("0"));
        s.rooms = Mathf.RoundToInt(rooms);
        ry += 34f;
        changed |= Fader(new Rect(rx, ry, rw, 26f), "ROOM SIZE", ref s.size, 0.9f, 1.8f, "x" + s.size.ToString("0.00")); ry += 34f;
        changed |= Fader(new Rect(rx, ry, rw, 26f), "SPECIALS", ref s.specials, 0f, 1f, Pct(s.specials)); ry += 34f;
        changed |= Fader(new Rect(rx, ry, rw, 26f), "STAIR FIGHTS", ref s.stairFights, 0f, 1f, Pct(s.stairFights)); ry += 34f;
        changed |= Fader(new Rect(rx, ry, rw, 26f), "INDOOR ROOMS", ref s.indoor, 0f, 1f, Pct(s.indoor)); ry += 34f;
        changed |= Fader(new Rect(rx, ry, rw, 26f), "INDOOR RUNS", ref s.indoorRuns, 0f, 1f, Pct(s.indoorRuns)); ry += 34f;
        changed |= Fader(new Rect(rx, ry, rw, 26f), "ALLEYS", ref s.alleys, 0f, 1f, Pct(s.alleys)); ry += 42f;

        // ---------------- room types
        Faceplate.Engraved(new Rect(rx, ry, rw, 22f), "ROOM TYPES  (click to switch off)", label);
        ry += 26f;
        var view = new Rect(rx, ry, rw, plate.yMax - 74f - ry);
        Faceplate.Lcd(view);
        int columns = 3;
        float cell = (rw - 16f) / columns;
        int count = 0;
        foreach (RoomTypeDef t in catalog.types) if (!t.hidden) count++;
        var content = new Rect(0f, 0f, rw - 18f, Mathf.Ceil(count / (float)columns) * 26f + 6f);
        typesScroll = GUI.BeginScrollView(Faceplate.Inset(view, 3f), typesScroll, content);
        int k = 0;
        foreach (RoomTypeDef t in catalog.types) {
            if (t.hidden) continue;
            bool on = !s.Disabled(t.id) && t.enabled;
            var r = new Rect(3f + (k % columns) * cell, 3f + (k / columns) * 26f, cell - 6f, 22f);
            string tag = t.indoor ? "  · IN" : t.special ? "  · SP" : "";
            if (GUI.Button(r, t.name.ToUpperInvariant() + tag, on ? lit : button) && t.enabled) {
                s.SetDisabled(t.id, on);
                changed = true;
            }
            k++;
        }
        GUI.EndScrollView();

        // ---------------- buttons
        string result = null;
        float by = plate.yMax - 56f;
        if (GUI.Button(new Rect(plate.center.x - 250f, by, 160f, 36f), "PLAY", lit)) result = "play";
        if (GUI.Button(new Rect(plate.center.x - 80f, by, 160f, 36f), "DEFAULTS", button)) {
            Settings = new StretchSettings();
            seedText = "0";
            changed = true;
        }
        if (GUI.Button(new Rect(plate.center.x + 90f, by, 160f, 36f), "BACK", button)) result = "back";
        GUI.Label(new Rect(plate.x, plate.yMax - 18f, plate.width, 14f), "Saved as you change them  ·  IN indoor  ·  SP special  ·  room types and authored variants: SynthGame > City > Room Generator", hint);
        if (changed)
            Settings.Save();
        return result;
    }

    static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";

    static string[] Prepend(string first, string[] rest) {
        var a = new string[rest.Length + 1];
        a[0] = first;
        Array.Copy(rest, 0, a, 1, rest.Length);
        return a;
    }

    bool Choice(ref string current, string name, string[] ids, string[] names, float x, ref float y, float w, int perRow) {
        Faceplate.Engraved(new Rect(x, y, 84f, 26f), name, label);
        bool changed = false;
        int rows = Mathf.CeilToInt(ids.Length / (float)perRow);
        float cw = (w - 86f) / perRow;
        for (int i = 0; i < ids.Length; i++) {
            var r = new Rect(x + 86f + (i % perRow) * cw, y + (i / perRow) * 28f, cw - 4f, 24f);
            bool on = (current ?? "") == ids[i];
            if (GUI.Button(r, names[i], on ? lit : button) && !on) {
                current = ids[i];
                changed = true;
            }
        }
        y += rows * 28f + 8f;
        return changed;
    }

    bool Toggle(Rect r, string name, ref bool on) {
        if (GUI.Button(r, name, on ? lit : button)) {
            on = !on;
            return true;
        }
        return false;
    }

    // An LCD fader with a brass cap, like the pause menu's
    bool Fader(Rect row, string name, ref float amount, float min, float max, string shown) {
        Faceplate.Engraved(new Rect(row.x, row.y, 120f, row.height), name, label);
        var lcd = new Rect(row.x + 124f, row.center.y - 6f, row.width - 124f - 70f, 12f);
        Faceplate.Lcd(lcd);
        float t = Mathf.InverseLerp(min, max, amount);
        Faceplate.Meter(Faceplate.Inset(lcd, 2f), t, 24, Faceplate.Le2);
        var valueRect = new Rect(lcd.xMax + 8f, row.y + 2f, 62f, row.height - 4f);
        Faceplate.Lcd(valueRect);
        GUI.Label(valueRect, shown, value);
        float next = GUI.HorizontalSlider(new Rect(lcd.x, row.y, lcd.width, row.height), t, 0f, 1f, track, thumb);
        float cx = Mathf.Lerp(lcd.x + 3f, lcd.xMax - 3f, next);
        var cap = new Rect(cx - 7f, row.y + 1f, 14f, row.height - 2f);
        HudDraw.Fill(cap, Faceplate.Br1);
        HudDraw.Fill(Faceplate.Inset(cap, 1f), Faceplate.Br4);
        HudDraw.Fill(new Rect(cap.x + 1f, cap.y + 1f, cap.width - 2f, 4f), Faceplate.Br6);
        if (Mathf.Abs(next - t) > 1e-4f) {
            amount = Mathf.Lerp(min, max, next);
            return true;
        }
        return false;
    }
}
