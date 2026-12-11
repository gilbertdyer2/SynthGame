using UnityEngine;

// Escape pauses the game and shows the settings: resume, music volume, synth volume, time of day
// and weather (Atmosphere), the depth lean (GameSettings.Depth: Off / Subtle / Strong), and in the
// generated city its seed with a new-stretch button (IMGUI,
// Faceplate kit: a rack unit with brass fader caps). Freezes time and blocks the weapon's input
// while open.
public class PauseMenu : MonoBehaviour
{
    [SerializeField] KeyCode key = KeyCode.Escape;
    [SerializeField] SynthPlayerInput playerInput;

    const float Width = 520f, Height = 480f;
    const int FaderSegments = 24;

    GUIStyle title, label, value, button, hint, track, thumb, small;
    float timeScaleBefore = 1f;

    public bool Open { get; private set; }
    public static PauseMenu Current { get; private set; }

    void OnEnable() {
        Current = this;
    }

    void Update() {
        if (Input.GetKeyDown(key))
            SetOpen(!Open);
    }

    public void SetOpen(bool open) {
        if (open == Open)
            return;
        Open = open;
        if (open) {
            timeScaleBefore = Time.timeScale;
            Time.timeScale = 0f;
        }
        else {
            Time.timeScale = timeScaleBefore;
        }
        if (playerInput != null)
            playerInput.SetBlocked(this, open);
    }

    void OnDisable() {
        SetOpen(false);
    }

    void OnGUI() {
        if (!Open)
            return;
        EnsureStyles();
        // Draw above the other HUDs
        GUI.depth = -10;

        float scale = Faceplate.GuiScale();
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        float height = Screen.height / scale;

        HudDraw.Fill(new Rect(0, 0, width, height), new Color(Faceplate.Tw0.r, Faceplate.Tw0.g, Faceplate.Tw0.b, 0.62f));
        var plate = new Rect(Mathf.Round((width - Width) * 0.5f), Mathf.Round(height * 0.44f - Height * 0.5f), Width, Height);
        Faceplate.Panel(plate);
        Faceplate.Engraved(new Rect(plate.x, plate.y + 16f, plate.width, 40f), "PAUSED", title);
        HudDraw.Fill(new Rect(plate.x + 24f, plate.y + 62f, plate.width - 48f, 2f), Faceplate.Br1);

        float y = plate.y + 80f;
        GameSettings.MusicVolume = Fader(new Rect(plate.x + 30f, y, plate.width - 60f, 30f), "MUSIC", GameSettings.MusicVolume);
        GameSettings.SynthVolume = Fader(new Rect(plate.x + 30f, y + 44f, plate.width - 60f, 30f), "SYNTH", GameSettings.SynthVolume);

        // the world: time of day and weather (T / Y outside the menu)
        Atmosphere atmosphere = Atmosphere.Instance;
        if (atmosphere != null) {
            float wy = y + 96f;
            string time = Stepper(new Rect(plate.x + 30f, wy, plate.width - 60f, 30f), "TIME", atmosphere.ShownTime, Atmosphere.TimeNames);
            string weather = Stepper(new Rect(plate.x + 30f, wy + 40f, plate.width - 60f, 30f), "WEATHER", atmosphere.ShownWeather, Atmosphere.WeatherNames);
            if (time != atmosphere.ShownTime || weather != atmosphere.ShownWeather)
                atmosphere.Set(time, weather);
        }
        // the view: how much tall things lean as they pass (DepthLean)
        int depth = Choice(new Rect(plate.x + 30f, y + 182f, plate.width - 60f, 30f), "DEPTH", (int)GameSettings.Depth, GameSettings.DepthNames);
        GameSettings.Depth = (GameSettings.DepthLevel)depth;

        // rooms: the first wave waits in sight, later waves walk in (off: every wave spawns in)
        int waiting = Choice(new Rect(plate.x + 30f, y + 222f, plate.width - 60f, 30f), "ENEMIES", GameSettings.DormantEnemies ? 0 : 1, EnemyModes);
        GameSettings.DormantEnemies = waiting == 0;

        RunManager run = RunManager.Instance;
        if (run != null && run.Generated != null) {
            float gy = y + 266f;
            StretchSettings s = run.LastSettings;
            AreaDef area = s != null ? RoomCatalog.Default.Area(s.area) : null;
            GUI.Label(new Rect(plate.x + 30f, gy, 260f, 30f), (area != null ? area.name : "City") + "  ·  seed " + run.LastSeed, small);
            if (GUI.Button(new Rect(plate.xMax - 30f - 150f, gy, 150f, 30f), "NEW STRETCH", button)) {
                StretchSettings next = s != null ? s.Clone() : new StretchSettings();
                next.seed = 0;
                SetOpen(false);
                run.StartGenerated(next);
            }
        }

        var resume = new Rect(plate.center.x - 80f, plate.yMax - 64f, 160f, 34f);
        if (GUI.Button(resume, "      RESUME", button))
            SetOpen(false);
        Faceplate.Led(new Rect(resume.x + 26f, resume.center.y - 4f, 8f, 8f), Faceplate.Le3, true);
        GUI.Label(new Rect(plate.x, plate.yMax - 26f, plate.width, 18f), "Esc to resume  ·  T / Y cycle time and weather in play", hint);
    }

    static readonly string[] EnemyModes = { "Wait in the room", "Spawn in" };

    // A row that steps through names: < name >; "" shows as the area's own
    string Stepper(Rect row, string name, string current, string[] names) {
        int step = StepRow(row, name, string.IsNullOrEmpty(current) ? "ROOM'S OWN" : Atmosphere.Label(current).ToUpperInvariant());
        if (step == 0)
            return current;
        int i = System.Array.IndexOf(names, current);
        return names[(i + step + names.Length * 2) % names.Length];
    }

    // The same row over a fixed list, by index
    int Choice(Rect row, string name, int index, string[] names) {
        int step = StepRow(row, name, names[index].ToUpperInvariant());
        return (index + step + names.Length) % names.Length;
    }

    // Draws < shown > and returns -1 / +1 when an arrow is pressed
    int StepRow(Rect row, string name, string shown) {
        Faceplate.Engraved(new Rect(row.x, row.y, 90f, row.height), name, label);
        var lcd = new Rect(row.x + 136f, row.y + 2f, row.width - 136f - 46f, row.height - 4f);
        Faceplate.Lcd(lcd);
        GUI.Label(lcd, shown, value);
        if (GUI.Button(new Rect(row.x + 96f, row.y + 2f, 34f, row.height - 4f), "<", button))
            return -1;
        if (GUI.Button(new Rect(lcd.xMax + 6f, row.y + 2f, 34f, row.height - 4f), ">", button))
            return 1;
        return 0;
    }

    // A fader: LCD track with LED segments, a brass cap you drag
    float Fader(Rect row, string name, float amount) {
        Faceplate.Engraved(new Rect(row.x, row.y, 70f, row.height), name, label);
        Rect lcd = new Rect(row.x + 76f, row.center.y - 7f, row.width - 76f - 60f, 14f);
        Faceplate.Lcd(lcd);
        Faceplate.Meter(Faceplate.Inset(lcd, 3f), amount, FaderSegments, Faceplate.Le2);
        Rect valueRect = new Rect(lcd.xMax + 10f, row.y + 6f, 50f, row.height - 12f);
        Faceplate.Lcd(valueRect);
        GUI.Label(valueRect, Mathf.RoundToInt(amount * 100f) + "%", value);

        amount = GUI.HorizontalSlider(new Rect(lcd.x, row.y, lcd.width, row.height), amount, 0f, 1f, track, thumb);
        // The cap, drawn over the invisible slider thumb
        float cx = Mathf.Lerp(lcd.x + 3f, lcd.xMax - 3f, amount);
        var cap = new Rect(cx - 8f, row.y + 1f, 16f, row.height - 2f);
        HudDraw.Fill(cap, Faceplate.Br1);
        HudDraw.Fill(Faceplate.Inset(cap, 1f), Faceplate.Br4);
        HudDraw.Fill(new Rect(cap.x + 1f, cap.y + 1f, cap.width - 2f, 4f), Faceplate.Br6);
        HudDraw.Fill(new Rect(cap.x + 1f, cap.yMax - 6f, cap.width - 2f, 5f), Faceplate.Br2);
        HudDraw.Fill(new Rect(cap.x + 2f, cap.center.y - 1f, cap.width - 4f, 2f), Faceplate.Br0);
        return amount;
    }

    void EnsureStyles() {
        if (title != null)
            return;
        title = Faceplate.Label(30, Faceplate.Br6, TextAnchor.MiddleCenter);
        label = Faceplate.Label(14, Faceplate.Br5);
        value = Faceplate.Readout(14, Faceplate.Le3, TextAnchor.MiddleCenter);
        button = Faceplate.Button(15);
        hint = Faceplate.Label(11, Faceplate.Tw6, TextAnchor.MiddleCenter);
        small = Faceplate.Label(13, Faceplate.Br4);
        track = new GUIStyle { fixedHeight = 0f };
        thumb = new GUIStyle { fixedWidth = 16f, fixedHeight = 28f };
    }
}
