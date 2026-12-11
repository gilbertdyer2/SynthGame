using UnityEngine;

// The title screen of the city demo: the camp lookout behind, the title top left and a bar of
// words along the bottom (MenuDraw): City Run, Tutorial, Training Room, Settings, Quit. In dev
// mode (DevMode, F1) a cog after City Run opens the generated city's settings and Lookbook Rooms
// joins the bar. Time is frozen and the weapon blocked while it's open; the pause menu's Return
// to Main Menu brings it back (and M does too, in dev mode). Skipped in batch mode.
public class LaunchMenu : MonoBehaviour
{
    enum Page { Title, Settings, Generation }

    [SerializeField] RunManager run;
    [SerializeField] SynthPlayerInput playerInput;
    [SerializeField] KeyCode menuKey = KeyCode.M;
    // The game's name (in code, not the scene, so a rename needs no scene rebuild)
    public const string Title = "Synthe";

    bool open;
    Page page;
    float timeScaleBefore = 1f;
    StretchSettingsPanel panel;

    public bool IsOpen => open;
    public static LaunchMenu Current { get; private set; }

    void OnEnable() {
        Current = this;
    }

    void Start() {
        // Headless runs (tests, screenshots) go straight into the run
        if (!Application.isBatchMode)
            Open();
    }

    void OnDisable() {
        if (open)
            SetOpen(false);
        if (Current == this)
            Current = null;
    }

    void Update() {
        if (!open) {
            if (DevMode.On && Input.GetKeyDown(menuKey) && !PauseOpen)
                Open();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape) && page != Page.Title) {
            if (page != Page.Generation || panel == null || !panel.Back())
                page = Page.Title;
        }
    }

    static bool PauseOpen => PauseMenu.Current != null && PauseMenu.Current.Open;

    // Shows the title screen (over whatever is loaded; the next choice replaces it)
    public void Open() {
        page = Page.Title;
        if (IntroCutscene.Current != null)
            IntroCutscene.Current.Skip();
        SetOpen(true);
    }

    void SetOpen(bool value) {
        if (value == open)
            return;
        if (value && Time.timeScale > 0f)
            timeScaleBefore = Time.timeScale;
        open = value;
        Time.timeScale = open ? 0f : timeScaleBefore;
        if (playerInput != null)
            playerInput.SetBlocked(this, open);
    }

    void Begin(System.Action start) {
        SetOpen(false);
        start();
    }

    void PlayCity() {
        panel ??= new StretchSettingsPanel();
        StretchSettings settings = panel.Settings;
        Begin(() => run.StartGenerated(settings));
    }

    void OnGUI() {
        if (!open || run == null)
            return;
        Vector2 size = MenuDraw.Begin(-20);
        MenuDraw.Backdrop(size);

        if (page == Page.Settings) {
            MenuDraw.Dim(size, 0.55f);
            if (SettingsScreen.Draw(size))
                page = Page.Title;
            return;
        }
        if (page == Page.Generation) {
            MenuDraw.Dim(size, 0.55f);
            panel ??= new StretchSettingsPanel();
            string result = panel.Draw(size);
            if (result == "play") PlayCity();
            else if (result == "back") page = Page.Title;
            return;
        }

        MenuDraw.Heading(Title);
        var items = new System.Collections.Generic.List<MenuDraw.Item>();
        var actions = new System.Collections.Generic.List<System.Action>();
        void Add(MenuDraw.Item item, System.Action action) { items.Add(item); actions.Add(action); }

        Add(MenuDraw.Item.Word("CITY RUN"), PlayCity);
        if (DevMode.On)
            Add(MenuDraw.Item.Icon(MenuDraw.Gear, "City generation"), () => page = Page.Generation);
        Add(MenuDraw.Item.Word("TUTORIAL"), () => Begin(() => run.StartTutorial()));
        if (run.HasTraining)
            Add(MenuDraw.Item.Word("TRAINING ROOM"), () => Begin(run.StartTraining));
        if (DevMode.On && run.HasSceneRun)
            Add(MenuDraw.Item.Word("LOOKBOOK ROOMS"), () => Begin(run.StartCity));
        Add(MenuDraw.Item.Word("SETTINGS"), () => page = Page.Settings);
        Add(MenuDraw.Item.Word("QUIT", true), Quit);

        int clicked = MenuDraw.Bar(size, items.ToArray());
        if (clicked >= 0)
            actions[clicked]();
    }

    static void Quit() {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
