using UnityEngine;

// Start-of-scene choice for the city demo: play the city run or go to the training room
// (open floor, training dummies). Time is frozen and the weapon blocked while it's open;
// M brings it back.
public class LaunchMenu : MonoBehaviour
{
    [SerializeField] RunManager run;
    [SerializeField] SynthPlayerInput playerInput;
    [SerializeField] KeyCode menuKey = KeyCode.M;
    [SerializeField] string title = "MOUNTAIN CITY";

    bool open;
    float timeScaleBefore = 1f;
    GUIStyle titleStyle, buttonStyle, hintStyle;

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
        Time.timeScale = open ? 0f : timeScaleBefore;
        if (playerInput != null)
            playerInput.SetBlocked(this, open);
    }

    void OnGUI() {
        if (!open || run == null)
            return;
        EnsureStyles();
        float scale = Mathf.Clamp(Screen.height / 900f, 0.7f, 3f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float w = Screen.width / scale, h = Screen.height / scale;

        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
        GUI.color = Color.white;

        Rect box = new Rect(w * 0.5f - 180f, h * 0.5f - 120f, 360f, 240f);
        GUI.Label(new Rect(box.x, box.y, box.width, 40f), title, titleStyle);
        if (GUI.Button(new Rect(box.x + 30f, box.y + 60f, box.width - 60f, 44f), "City run", buttonStyle)) {
            SetOpen(false);
            run.StartCity();
        }
        GUI.enabled = run.HasTraining;
        if (GUI.Button(new Rect(box.x + 30f, box.y + 114f, box.width - 60f, 44f), "Training room", buttonStyle)) {
            SetOpen(false);
            run.StartTraining();
        }
        GUI.enabled = true;
        GUI.Label(new Rect(box.x, box.y + 172f, box.width, 40f), "Training: open floor, dummies, no enemies\n[" + menuKey + "] back to this menu", hintStyle);
    }

    void EnsureStyles() {
        if (titleStyle != null)
            return;
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 16 };
        hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
        hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.7f);
    }
}
