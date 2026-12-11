using UnityEngine;

// Start-of-scene choice for the city demo: the generated city run (with its settings behind the
// gear next to it), the lookbook rooms, or the training room (open floor, training dummies). Time
// is frozen and the weapon blocked while it's open; M brings it back.
public class LaunchMenu : MonoBehaviour
{
    [SerializeField] RunManager run;
    [SerializeField] SynthPlayerInput playerInput;
    [SerializeField] KeyCode menuKey = KeyCode.M;
    [SerializeField] string title = "THE LAST HUB";

    bool open;
    bool settingsOpen;
    float timeScaleBefore = 1f;
    StretchSettingsPanel panel;
    GUIStyle titleStyle, buttonStyle, litStyle, hintStyle, smallStyle;

    public bool IsOpen => open;

    void Start() {
        // Headless runs (tests, screenshots) go straight into the run
        if (!Application.isBatchMode)
            SetOpen(true);
    }

    void OnDisable() {
        if (open)
            SetOpen(false);
    }

    void Update() {
        if (!open && Input.GetKeyDown(menuKey))
            SetOpen(true);
    }

    void SetOpen(bool value) {
        if (value && Time.timeScale > 0f)
            timeScaleBefore = Time.timeScale;
        open = value;
        if (!open) settingsOpen = false;
        Time.timeScale = open ? 0f : timeScaleBefore;
        if (playerInput != null)
            playerInput.SetBlocked(this, open);
    }

    void PlayCity() {
        panel ??= new StretchSettingsPanel();
        SetOpen(false);
        run.StartGenerated(panel.Settings);
    }

    void OnGUI() {
        if (!open || run == null)
            return;
        EnsureStyles();
        GUI.depth = -20;
        float scale = Faceplate.GuiScale();
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float w = Screen.width / scale, h = Screen.height / scale;
        HudDraw.Fill(new Rect(0, 0, w, h), new Color(Faceplate.Tw0.r, Faceplate.Tw0.g, Faceplate.Tw0.b, 0.7f));

        if (settingsOpen) {
            panel ??= new StretchSettingsPanel();
            var plate = new Rect(Mathf.Round((w - StretchSettingsPanel.Width) * 0.5f), Mathf.Round((h - StretchSettingsPanel.Height) * 0.5f), StretchSettingsPanel.Width, StretchSettingsPanel.Height);
            string result = panel.Draw(plate);
            if (result == "play") PlayCity();
            else if (result == "back") settingsOpen = false;
            return;
        }

        var box = new Rect(Mathf.Round(w * 0.5f - 210f), Mathf.Round(h * 0.46f - 195f), 420f, 390f);
        Faceplate.Panel(box);
        Faceplate.Engraved(new Rect(box.x, box.y + 16f, box.width, 40f), title, titleStyle);
        HudDraw.Fill(new Rect(box.x + 24f, box.y + 62f, box.width - 48f, 2f), Faceplate.Br1);

        float y = box.y + 82f;
        if (GUI.Button(new Rect(box.x + 40f, y, box.width - 80f - 56f, 46f), "CITY RUN", litStyle))
            PlayCity();
        // the gear: the generated city's settings
        var gearRect = new Rect(box.xMax - 40f - 48f, y, 48f, 46f);
        if (GUI.Button(gearRect, "", buttonStyle))
            settingsOpen = true;
        GUI.color = Faceplate.Br5;
        GUI.DrawTexture(new Rect(gearRect.center.x - 12f, gearRect.center.y - 12f, 24f, 24f), Gear);
        GUI.color = Color.white;
        panel ??= new StretchSettingsPanel();
        StretchSettings s = panel.Settings;
        AreaDef area = RoomCatalog.Default.Area(s.area);
        GUI.Label(new Rect(box.x + 40f, y + 48f, box.width - 80f, 18f),
            (area != null ? area.name : s.area) + "  ·  " + FlowName(s.flow) + "  ·  " + (s.seed == 0 ? "new seed" : "seed " + s.seed), smallStyle);
        y += 76f;
        if (GUI.Button(new Rect(box.x + 40f, y, box.width - 80f, 40f), "TUTORIAL", buttonStyle)) {
            SetOpen(false);
            run.StartTutorial();
        }
        y += 50f;
        GUI.enabled = run.HasSceneRun;
        if (GUI.Button(new Rect(box.x + 40f, y, box.width - 80f, 40f), "LOOKBOOK ROOMS", buttonStyle)) {
            SetOpen(false);
            run.StartCity();
        }
        y += 50f;
        GUI.enabled = run.HasTraining;
        if (GUI.Button(new Rect(box.x + 40f, y, box.width - 80f, 40f), "TRAINING ROOM", buttonStyle)) {
            SetOpen(false);
            run.StartTraining();
        }
        GUI.enabled = true;
        GUI.Label(new Rect(box.x, box.yMax - 50f, box.width, 40f), "City run: a generated climb (the cog: its settings)  ·  Tutorial: the way to camp\nTraining: open floor, dummies  ·  [" + menuKey + "] back to this menu", hintStyle);
    }

    static Texture2D gear;

    // A small cog, drawn tinted on the settings button
    static Texture2D Gear {
        get {
            if (gear != null) return gear;
            const int size = 48;
            gear = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    float dx = x - c, dy = y - c, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                    float tooth = Mathf.Repeat(a / (Mathf.PI * 2f) * 8f, 1f);
                    float outer = tooth < 0.5f ? 22f : 17f;
                    bool on = r < outer && r > 7.5f;
                    gear.SetPixel(x, y, on ? Color.white : new Color(1f, 1f, 1f, 0f));
                }
            }
            gear.Apply();
            return gear;
        }
    }

    static string FlowName(string id) {
        int i = System.Array.IndexOf(StretchSettings.Flows, id);
        return i >= 0 ? StretchSettings.FlowNames[i] : id;
    }

    void EnsureStyles() {
        if (titleStyle != null)
            return;
        titleStyle = Faceplate.Label(28, Faceplate.Br6, TextAnchor.MiddleCenter);
        buttonStyle = Faceplate.Button(16);
        litStyle = Faceplate.Button(18, true);
        hintStyle = Faceplate.Label(12, Faceplate.Tw6, TextAnchor.MiddleCenter);
        smallStyle = Faceplate.Label(12, Faceplate.Br4, TextAnchor.MiddleCenter);
    }
}
