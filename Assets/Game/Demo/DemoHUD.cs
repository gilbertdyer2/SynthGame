using System.Collections.Generic;
using UnityEngine;

// Practice-scene overlay (IMGUI, Faceplate kit, so the scene needs no UI prefabs): the controls
// help plate and a "Show HUD" switch in the bottom-right corner (also on H). The synth, its
// rack and the tone readout live in the always-on RackHUD strip.
public class DemoHUD : MonoBehaviour
{
    [SerializeField] EnvelopeWeapon weapon;
    [SerializeField] SynthPlayerInput playerInput;
    [SerializeField] KeyCode resetDummiesKey = KeyCode.R;
    [SerializeField] KeyCode toggleHudKey = KeyCode.H;
    [SerializeField] bool showHud;
    [SerializeField] string helpTitle = "ADSR PRACTICE";
    [Tooltip("Extra lines appended to the help box")]
    [SerializeField] string[] extraHelp = new string[0];

    TrainingDummy[] dummies;
    Rect hudToggleScreenRect;  // GUI space (y down), unscaled pixels
    bool clickBlocked;
    GUIStyle smallLabel, headerLabel, switchStyle, switchLabel;

    void Awake() {
        if (weapon == null)
            weapon = FindObjectOfType<EnvelopeWeapon>();
        if (playerInput == null && weapon != null)
            playerInput = weapon.GetComponent<SynthPlayerInput>();
        dummies = FindObjectsOfType<TrainingDummy>();
        // The help plate starts hidden (H shows it), whatever the scene saved
        showHud = false;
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
    const float Margin = 12f, Pad = 12f, HelpWidth = 380f;

    void OnGUI() {
        if (weapon == null)
            return;
        if (HudVisibility.Hidden) {
            hudToggleScreenRect = Rect.zero;
            return;
        }
        EnsureStyles();

        float scale = Faceplate.GuiScale();
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        float height = Screen.height / scale;

        Rect toggle = DrawHudToggle(width, height);
        hudToggleScreenRect = new Rect(toggle.x * scale, toggle.y * scale, toggle.width * scale, toggle.height * scale);

        if (showHud)
            DrawHelp(Margin, Margin, HelpWidth);
    }

    Rect DrawHudToggle(float width, float height) {
        string text = "SHOW HUD (" + toggleHudKey + ")";
        float w = HudDraw.TextWidth(switchLabel, text) + 40f;
        Rect area = new Rect(width - w - Margin, height - 30f - Margin, w, 30f);
        if (GUI.Button(area, "", switchStyle))
            showHud = !showHud;
        Faceplate.Led(new Rect(area.x + 10f, area.center.y - 4f, 8f, 8f), Faceplate.Le3, showHud);
        GUI.Label(new Rect(area.x + 26f, area.y, w - 30f, area.height), text, switchLabel);
        return area;
    }

    void DrawHelp(float x, float top, float width) {
        var lines = new List<string> {
            "WASD move  |  aim with mouse",
            "Hold LMB: play the note (press / hold / release)",
            "Hold RMB: Mod Wheel (moves one knob); while playing, chords arpeggiate downward" + (weapon.ModSlotUnlocked ? "" : " (locked)"),
        };
        if (weapon.GetComponent<PlayerController>() != null)
            lines.Add("Space / Shift: dash (i-frames)");
        lines.Add("Tab: open/close the rack  |  F1: dev panel  |  F3: balance");
        lines.Add(RackRules.PracticeRoom
            ? "Rack: click notches, drag modules by their header, right-click to stash/equip"
            : "Rack: edit at a workbench  |  walk onto a part to hotswap it (E / 1-9)");
        lines.Add(dummies.Length > 0 ? resetDummiesKey + ": reset dummies  |  " + toggleHudKey + ": hide help  |  Esc: pause / settings" : toggleHudKey + ": hide help  |  Esc: pause / settings");
        lines.AddRange(extraHelp);

        float inner = width - Pad * 2;
        float h = Pad * 2 + 26f;
        foreach (var line in lines)
            h += HudDraw.TextHeight(smallLabel, line, inner);

        Faceplate.Panel(new Rect(x, top, width, h));
        Faceplate.Engraved(new Rect(x + Pad + 6f, top + Pad - 2f, inner, 20f), helpTitle.ToUpper(), headerLabel);
        HudDraw.Fill(new Rect(x + Pad, top + Pad + 21f, inner, 1f), Faceplate.Br1);
        float y = top + Pad + 26f;
        foreach (var line in lines)
            y = HudDraw.Text(x + Pad, y, inner, line, smallLabel);
    }

    void EnsureStyles() {
        if (smallLabel != null)
            return;
        smallLabel = Faceplate.Label(12, Faceplate.Tw7, TextAnchor.UpperLeft, true);
        headerLabel = Faceplate.Label(14, Faceplate.Br5);
        switchStyle = Faceplate.Button(12);
        switchLabel = Faceplate.Label(12, Faceplate.Br5);
    }
}
