using UnityEngine;

// Run overlay (IMGUI, like the practice HUD): health, dash readiness, room / wave,
// death and run-complete screens, and the fade used between rooms.
public class RunHUD : MonoBehaviour
{
    [SerializeField] RunManager run;
    [SerializeField] PlayerController player;

    const float RefWidth = 1600f, RefHeight = 900f;
    static readonly Color HealthColor = new Color(0.9f, 0.25f, 0.3f);
    static readonly Color HealthBack = new Color(0f, 0f, 0f, 0.6f);
    static readonly Color DashColor = new Color(0.45f, 0.9f, 1f);

    GUIStyle label, title, big;
    float shownHealth = -1f;

    void Awake() {
        if (run == null)
            run = FindObjectOfType<RunManager>();
        if (player == null)
            player = FindObjectOfType<PlayerController>();
    }

    void OnGUI() {
        if (run == null || player == null)
            return;
        EnsureStyles();

        float scale = Mathf.Clamp(Mathf.Min(Screen.width / RefWidth, Screen.height / RefHeight), 0.7f, 3f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        float height = Screen.height / scale;

        DrawHealth(width);
        DrawRoomInfo(width);
        DrawCenterMessage(width, height);

        if (run.Fade > 0f) {
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, run.Fade);
            GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }

    void DrawHealth(float width) {
        Health health = player.Health;
        if (health == null)
            return;
        float fraction = Mathf.Clamp01(health.Current / health.Max);
        // The white "recent damage" chunk drains toward the real value
        shownHealth = shownHealth < 0f ? fraction : Mathf.MoveTowards(shownHealth, fraction, Time.unscaledDeltaTime * 0.6f);
        if (fraction > shownHealth)
            shownHealth = fraction;

        Rect bar = new Rect(width * 0.5f - 170, 14, 340, 20);
        Fill(bar.x - 3, bar.y - 3, bar.width + 6, bar.height + 6, HealthBack);
        Fill(bar.x, bar.y, bar.width * shownHealth, bar.height, new Color(1f, 1f, 1f, 0.8f));
        Fill(bar.x, bar.y, bar.width * fraction, bar.height, HealthColor);
        GUI.Label(bar, Mathf.CeilToInt(Mathf.Max(0f, health.Current)) + " / " + health.Max.ToString("0"), label);

        if (Time.time - run.LastHealTime < 1.5f)
            GUI.Label(new Rect(bar.xMax + 8, bar.y, 80, bar.height), "+" + run.LastHeal.ToString("0"), label);

        // Dash pip
        Rect dash = new Rect(width * 0.5f - 40, bar.yMax + 8, 80, 6);
        Fill(dash.x - 2, dash.y - 2, dash.width + 4, dash.height + 4, HealthBack);
        float ready = player.DashCooldown01;
        Fill(dash.x, dash.y, dash.width * ready, dash.height, ready >= 1f ? DashColor : new Color(DashColor.r, DashColor.g, DashColor.b, 0.45f));
    }

    void DrawRoomInfo(float width) {
        Room room = run.CurrentRoom;
        if (room == null)
            return;
        string text;
        if (run.RoomIndex == 0)
            text = room.DisplayName;
        else
            text = "Room " + run.RoomIndex + " / " + run.CombatRoomCount + "  ·  " + room.DisplayName;

        string status = "";
        switch (room.State) {
            case Room.Phase.Starting: status = "Get ready..."; break;
            case Room.Phase.Fighting:
                status = "Wave " + (room.WaveIndex + 1) + " / " + room.WaveCount + "   ·   " + room.AliveCount + " left";
                break;
            case Room.Phase.Cleared:
                status = run.RoomIndex == 0 ? "Exit is open  →" : run.RoomIndex >= run.CombatRoomCount ? "Cleared! Take the exit to finish  →" : "Room cleared  ·  exit is open  →";
                break;
        }
        GUI.Label(new Rect(width * 0.5f - 300, 54, 600, 22), text, title);
        GUI.Label(new Rect(width * 0.5f - 300, 76, 600, 20), status, label);
    }

    void DrawCenterMessage(float width, float height) {
        string heading = null, detail = null;
        if (run.State == RunManager.Phase.Dead) {
            heading = "YOU DIED";
            detail = "Reached room " + run.RoomIndex + " / " + run.CombatRoomCount + " in " + FormatTime(run.RunTime) +
                     "\nPress " + run.RestartKey + " to restart";
        }
        else if (run.State == RunManager.Phase.Complete) {
            heading = "RUN COMPLETE";
            detail = "All " + run.CombatRoomCount + " rooms in " + FormatTime(run.RunTime) +
                     "\nPress " + run.RestartKey + " to play again";
        }
        if (heading == null)
            return;

        Fill(0, height * 0.5f - 70, width, 140, new Color(0f, 0f, 0f, 0.65f));
        GUI.Label(new Rect(0, height * 0.5f - 60, width, 60), heading, big);
        GUI.Label(new Rect(0, height * 0.5f + 4, width, 50), detail, title);
    }

    static string FormatTime(float seconds) {
        int total = Mathf.FloorToInt(seconds);
        return (total / 60) + ":" + (total % 60).ToString("00");
    }

    static void Fill(float x, float y, float w, float h, Color color) {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
        GUI.color = previous;
    }

    void EnsureStyles() {
        if (label != null)
            return;
        label = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        title = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        big = new GUIStyle(GUI.skin.label) { fontSize = 40, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
    }
}
