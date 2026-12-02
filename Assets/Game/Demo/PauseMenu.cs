using UnityEngine;

// Escape pauses the game and shows the settings: resume, music volume, synth volume (IMGUI,
// Faceplate kit: a rack unit with brass fader caps). Freezes time and blocks the weapon's
// input while open.
public class PauseMenu : MonoBehaviour
{
    [SerializeField] KeyCode key = KeyCode.Escape;
    [SerializeField] SynthPlayerInput playerInput;

    const float Width = 460f, Height = 250f;
    const int FaderSegments = 24;

    GUIStyle title, label, value, button, hint, track, thumb;
    float timeScaleBefore = 1f;

    public bool Open { get; private set; }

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

        var resume = new Rect(plate.center.x - 80f, plate.yMax - 64f, 160f, 34f);
        if (GUI.Button(resume, "      RESUME", button))
            SetOpen(false);
        Faceplate.Led(new Rect(resume.x + 26f, resume.center.y - 4f, 8f, 8f), Faceplate.Le3, true);
        GUI.Label(new Rect(plate.x, plate.yMax - 26f, plate.width, 18f), "Esc to resume", hint);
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
        track = new GUIStyle { fixedHeight = 0f };
        thumb = new GUIStyle { fixedWidth = 16f, fixedHeight = 28f };
    }
}
