using System.Collections.Generic;
using UnityEngine;

// Practice-scene overlay (IMGUI, so the scene needs no UI prefabs): the controls help box
// and a "Show HUD" checkbox in the bottom-right corner (also on H). The synth, its rack
// and the tone readout live in the always-on RackHUD strip.
public class DemoHUD : MonoBehaviour
{
    [SerializeField] EnvelopeWeapon weapon;
    [SerializeField] SynthPlayerInput playerInput;
    [SerializeField] KeyCode resetDummiesKey = KeyCode.R;
    [SerializeField] KeyCode toggleHudKey = KeyCode.H;
    [SerializeField] bool showHud = true;
    [SerializeField] string helpTitle = "ADSR PRACTICE";
    [Tooltip("Extra lines appended to the help box")]
    [SerializeField] string[] extraHelp = new string[0];

    TrainingDummy[] dummies;
    Rect hudToggleScreenRect;  // GUI space (y down), unscaled pixels
    bool clickBlocked;
    GUIStyle smallLabel, headerLabel, toggleStyle;

    void Awake() {
        if (weapon == null)
            weapon = FindObjectOfType<EnvelopeWeapon>();
        if (playerInput == null && weapon != null)
            playerInput = weapon.GetComponent<SynthPlayerInput>();
        dummies = FindObjectsOfType<TrainingDummy>();
    }

    void OnDisable() {
        if (playerInput != null)
            playerInput.SetBlocked(this, false);
    }

    void Update() {
        if (weapon == null)
            return;

        if (Input.GetKeyDown(toggleHudKey))
            showHud = !showHud;

        // A click on the HUD toggle shouldn't also play a note. Decide while the buttons are
        // up and keep that for the whole press.
        if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1)) {
            Vector2 mouse = Input.mousePosition;
            mouse.y = Screen.height - mouse.y;
            clickBlocked = hudToggleScreenRect.Contains(mouse);
        }
        if (playerInput != null)
            playerInput.SetBlocked(this, clickBlocked);

        if (Input.GetKeyDown(resetDummiesKey)) {
            foreach (var dummy in dummies) {
                if (dummy != null)
                    dummy.ResetStats();
            }
        }
    }

    // Layout is authored for a 1600x900 view and scaled to fit
    const float RefWidth = 1600f, RefHeight = 900f;
    const float Margin = 12f, Pad = 8f, HelpWidth = 360f;
    static readonly GUIContent TempContent = new GUIContent();

    void OnGUI() {
        if (weapon == null)
            return;
        EnsureStyles();

        float scale = Mathf.Clamp(Mathf.Min(Screen.width / RefWidth, Screen.height / RefHeight), 0.7f, 3f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        float height = Screen.height / scale;

        Rect toggle = DrawHudToggle(width, height);
        hudToggleScreenRect = new Rect(toggle.x * scale, toggle.y * scale, toggle.width * scale, toggle.height * scale);

        if (showHud)
            DrawHelp(Margin, Margin, HelpWidth);
    }

    Rect DrawHudToggle(float width, float height) {
        string text = " Show HUD (" + toggleHudKey + ")";
        TempContent.text = text;
        Vector2 size = toggleStyle.CalcSize(TempContent) + new Vector2(12f, 6f);
        Rect area = new Rect(width - size.x - Margin, height - size.y - Margin, size.x, size.y);
        GUI.Box(area, GUIContent.none);
        showHud = GUI.Toggle(new Rect(area.x + 6, area.y + 3, size.x - 12, size.y - 6), showHud, text, toggleStyle);
        return area;
    }

    void DrawHelp(float x, float top, float width) {
        var lines = new List<string> {
            "WASD move  |  aim with mouse",
            "Hold LMB: play the note (press / hold / release)",
            "Hold RMB: Special mod slot" + (weapon.ModSlotUnlocked ? "" : " (locked)"),
        };
        if (weapon.GetComponent<PlayerController>() != null)
            lines.Add("Space / Shift: dash (i-frames)");
        lines.Add("Tab: open/close the rack  |  F1: dev panel");
        lines.Add("Rack: drag knobs, drag modules by their header, right-click to stash/equip");
        lines.Add(dummies.Length > 0 ? resetDummiesKey + ": reset dummies  |  " + toggleHudKey + ": hide help  |  Esc: pause / settings" : toggleHudKey + ": hide help  |  Esc: pause / settings");
        lines.AddRange(extraHelp);

        float inner = width - Pad * 2;
        float h = Pad * 2 + HudDraw.TextHeight(headerLabel, helpTitle, inner);
        foreach (var line in lines)
            h += HudDraw.TextHeight(smallLabel, line, inner);

        GUI.Box(new Rect(x, top, width, h), GUIContent.none);
        float y = HudDraw.Text(x + Pad, top + Pad, inner, helpTitle, headerLabel);
        foreach (var line in lines)
            y = HudDraw.Text(x + Pad, y, inner, line, smallLabel);
    }

    void EnsureStyles() {
        if (smallLabel != null)
            return;
        smallLabel = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
        headerLabel = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, wordWrap = true };
        toggleStyle = new GUIStyle(GUI.skin.toggle) { fontSize = 12 };
    }
}
