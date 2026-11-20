using UnityEngine;

// Escape pauses the game and shows the settings: resume, music volume, synth volume (IMGUI,
// like the other HUDs). Freezes time and blocks the weapon's input while open.
public class PauseMenu : MonoBehaviour
{
    [SerializeField] KeyCode key = KeyCode.Escape;
    [SerializeField] SynthPlayerInput playerInput;

    const float Width = 320f;

    GUIStyle title, label, button;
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

        HudDraw.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
        var area = new Rect((Screen.width - Width) * 0.5f, Screen.height * 0.5f - 110f, Width, 220f);
        GUILayout.BeginArea(area, GUI.skin.box);
        GUILayout.Label("PAUSED", title);
        GUILayout.Space(8);

        GameSettings.MusicVolume = Slider("Music", GameSettings.MusicVolume);
        GameSettings.SynthVolume = Slider("Synth", GameSettings.SynthVolume);

        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Resume", button, GUILayout.Height(30)))
            SetOpen(false);
        GUILayout.EndArea();
    }

    float Slider(string name, float value) {
        GUILayout.BeginHorizontal();
        GUILayout.Label(name, label, GUILayout.Width(60));
        value = GUILayout.HorizontalSlider(value, 0f, 1f);
        GUILayout.Label(Mathf.RoundToInt(value * 100f) + "%", label, GUILayout.Width(44));
        GUILayout.EndHorizontal();
        return value;
    }

    void EnsureStyles() {
        if (title != null)
            return;
        title = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        label = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleLeft };
        button = new GUIStyle(GUI.skin.button) { fontSize = 14 };
    }
}
