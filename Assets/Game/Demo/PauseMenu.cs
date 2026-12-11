using UnityEngine;

// Escape pauses the game (MenuDraw look): music, synth and ambience volume, and a bar of Resume, Settings
// and Return to Main Menu (when the scene has a title screen; leaving a city run asks first). In
// dev mode (DevMode, F1) it also steps the time of day and weather (Atmosphere) and shows the
// generated run's area and seed with New Run. Freezes time and blocks the weapon's input while open.
public class PauseMenu : MonoBehaviour
{
    enum Page { Main, Settings, Leave }

    [SerializeField] KeyCode key = KeyCode.Escape;
    [SerializeField] SynthPlayerInput playerInput;

    Page page;
    float timeScaleBefore = 1f;

    public bool Open { get; private set; }
    public static PauseMenu Current { get; private set; }

    void OnEnable() {
        Current = this;
    }

    void Update() {
        if (!Input.GetKeyDown(key) || TitleOpen)
            return;
        if (Open && page != Page.Main)
            page = Page.Main;
        else
            SetOpen(!Open);
    }

    static bool TitleOpen => LaunchMenu.Current != null && LaunchMenu.Current.IsOpen;

    public void SetOpen(bool open) {
        if (open == Open)
            return;
        Open = open;
        page = Page.Main;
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

    // Back to the title screen; a city run in progress asks first
    public void ReturnToMainMenu(bool confirmed = false) {
        LaunchMenu title = LaunchMenu.Current;
        if (title == null)
            return;
        if (!confirmed && InCityRun) {
            page = Page.Leave;
            return;
        }
        SetOpen(false);
        title.Open();
    }

    public bool AskingToLeave => Open && page == Page.Leave;

    static bool InCityRun {
        get {
            RunManager run = RunManager.Instance;
            return run != null && run.Generated != null && run.Tutorial == null && run.State == RunManager.Phase.Playing;
        }
    }

    void OnGUI() {
        if (!Open)
            return;
        Vector2 size = MenuDraw.Begin(-10);
        MenuDraw.Dim(size, page == Page.Main ? 0.55f : 0.7f);

        if (page == Page.Settings) {
            if (SettingsScreen.Draw(size))
                page = Page.Main;
            return;
        }

        MenuDraw.Heading("PAUSED");
        if (page == Page.Leave) {
            int answer = MenuDraw.Bar(size, new[] { MenuDraw.Item.Word("STAY"), MenuDraw.Item.Word("LEAVE RUN") }, "LEAVE THE RUN?");
            if (answer == 0) page = Page.Main;
            if (answer == 1) ReturnToMainMenu(true);
            return;
        }

        DrawPanel();

        bool title = LaunchMenu.Current != null;
        var items = title
            ? new[] { MenuDraw.Item.Word("RESUME"), MenuDraw.Item.Word("SETTINGS"), MenuDraw.Item.Word("RETURN TO MAIN MENU") }
            : new[] { MenuDraw.Item.Word("RESUME"), MenuDraw.Item.Word("SETTINGS") };
        int clicked = MenuDraw.Bar(size, items);
        if (clicked == 0) SetOpen(false);
        if (clicked == 1) page = Page.Settings;
        if (clicked == 2) ReturnToMainMenu();
    }

    void DrawPanel() {
        Atmosphere atmosphere = DevMode.On ? Atmosphere.Instance : null;
        RunManager run = RunManager.Instance;
        bool newRun = DevMode.On && run != null && run.Generated != null && run.Tutorial == null;
        float rows = 3f + (atmosphere != null ? 2f : 0f) + (newRun ? 1f : 0f);
        float height = rows * 48f + 50f + (rows > 3f ? 22f : 0f);

        Rect area = MenuDraw.Panel(new Rect(MenuDraw.Margin, MenuDraw.PanelTop, 700f, height));
        float y = area.y;
        GameSettings.MusicVolume = MenuDraw.Slider01(MenuDraw.Row(ref y, area), "MUSIC", GameSettings.MusicVolume);
        GameSettings.SynthVolume = MenuDraw.Slider01(MenuDraw.Row(ref y, area), "SYNTH", GameSettings.SynthVolume);
        GameSettings.AmbienceVolume = MenuDraw.Slider01(MenuDraw.Row(ref y, area), "AMBIENCE", GameSettings.AmbienceVolume);
        if (rows <= 3f)
            return;

        y += 4f;
        HudDraw.Fill(new Rect(area.x, y, area.width, 1f), Faceplate.Tw4);
        y += 18f;
        if (atmosphere != null) {
            string time = Step(MenuDraw.Row(ref y, area), "TIME", atmosphere.ShownTime, Atmosphere.TimeNames);
            string weather = Step(MenuDraw.Row(ref y, area), "WEATHER", atmosphere.ShownWeather, Atmosphere.WeatherNames);
            if (time != atmosphere.ShownTime || weather != atmosphere.ShownWeather)
                atmosphere.Set(time, weather);
        }
        if (newRun) {
            Rect row = MenuDraw.Row(ref y, area);
            StretchSettings s = run.LastSettings;
            AreaDef where = s != null ? RoomCatalog.Default.Area(s.area) : null;
            MenuDraw.RowLabel(row, "RUN");
            GUIStyle value = MenuDraw.ValueStyle;
            TextAnchor anchor = value.alignment;
            value.alignment = TextAnchor.MiddleLeft;
            GUI.Label(new Rect(row.x + MenuDraw.LabelWidth, row.y, 220f, row.height), (where != null ? where.name : "City").ToUpperInvariant(), value);
            GUI.Label(new Rect(row.x + MenuDraw.LabelWidth + 220f, row.y, 100f, row.height), run.LastSeed.ToString(), value);
            value.alignment = anchor;
            float w = MenuDraw.SmallWidth("NEW RUN");
            if (MenuDraw.Small(new Rect(row.xMax - w, row.y, w, row.height), "NEW RUN")) {
                StretchSettings next = s != null ? s.Clone() : new StretchSettings();
                next.seed = 0;
                SetOpen(false);
                run.StartGenerated(next);
            }
        }
    }

    // < name >, stepping through the names; "" shows as the room's own
    static string Step(Rect row, string name, string current, string[] names) {
        int step = MenuDraw.Stepper(row, name, string.IsNullOrEmpty(current) ? "ROOM'S OWN" : Atmosphere.Label(current).ToUpperInvariant());
        if (step == 0)
            return current;
        int i = System.Array.IndexOf(names, current);
        return names[(i + step + names.Length * 2) % names.Length];
    }
}
