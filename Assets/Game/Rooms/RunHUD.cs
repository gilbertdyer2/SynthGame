using UnityEngine;

// Run overlay (IMGUI, Faceplate kit): a health plate with an LED ladder and the dash LEDs at
// the top centre, the wave readout on an LCD strip under it, the death / run-complete plate,
// and the fade used between rooms. Room numbers and names aren't shown during play.
public class RunHUD : MonoBehaviour
{
    [SerializeField] RunManager run;
    [SerializeField] PlayerController player;

    const float PlateWidth = 380f, PlateHeight = 74f, Top = 12f;
    const int Segments = 20, DashSegments = 3;

    GUIStyle title, readout, readoutDim, status, big, detail, heal;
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

        float scale = Faceplate.GuiScale();
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        float height = Screen.height / scale;

        // Hide HUD (dev panel, F2) leaves only the fade between rooms
        if (!HudVisibility.Hidden) {
            Rect plate = new Rect(Mathf.Round(width * 0.5f - PlateWidth * 0.5f), Top, PlateWidth, PlateHeight);
            DrawHealth(plate);
            DrawWaveStrip(new Rect(plate.center.x - 130f, plate.yMax + 8f, 260f, 22f));
            DrawCenterMessage(width, height);
        }

        if (run.Fade > 0f)
            HudDraw.Fill(new Rect(0, 0, width, height), new Color(0f, 0f, 0f, run.Fade));
    }

    void DrawHealth(Rect plate) {
        Health health = player.Health;
        if (health == null)
            return;
        float fraction = Mathf.Clamp01(health.Current / health.Max);
        // Recently lost segments flash and drain toward the real value
        shownHealth = shownHealth < 0f ? fraction : Mathf.MoveTowards(shownHealth, fraction, Time.unscaledDeltaTime * 0.6f);
        if (fraction > shownHealth)
            shownHealth = fraction;

        Faceplate.Panel(plate);
        float x = plate.x + 14f, right = plate.xMax - 14f;
        Faceplate.Engraved(new Rect(x, plate.y + 6f, 120f, 18f), "HEALTH", title);

        string number = Mathf.CeilToInt(Mathf.Max(0f, health.Current)).ToString();
        string max = " / " + health.Max.ToString("0");
        float nw = HudDraw.TextWidth(readout, number);
        float numberWidth = nw + HudDraw.TextWidth(readoutDim, max) + 12f;
        Rect lcd = new Rect(right - numberWidth, plate.y + 6f, numberWidth, 18f);
        Faceplate.Lcd(lcd);
        GUI.Label(new Rect(lcd.x + 6f, lcd.y, nw, lcd.height), number, readout);
        GUI.Label(new Rect(lcd.x + 6f + nw, lcd.y, lcd.width, lcd.height), max, readoutDim);
        if (Time.time - run.LastHealTime < 1.5f)
            GUI.Label(new Rect(lcd.x - 60f, lcd.y, 54f, lcd.height), "+" + run.LastHeal.ToString("0"), heal);

        Faceplate.VuLadder(new Rect(x, plate.y + 28f, right - x, 22f), fraction, shownHealth, Segments);

        // Dash: one block of LEDs per charge. A ready charge is jade, the one refilling fills in green
        float stamina = player.DashStamina;
        Faceplate.Engraved(new Rect(x, plate.y + 53f, 50f, 16f), "DASH", status);
        float lx = x + 44f;
        for (int charge = 0; charge < player.DashCharges; charge++) {
            float fill = Mathf.Clamp01(stamina - charge);
            for (int i = 0; i < DashSegments; i++) {
                bool on = (i + 1f) / DashSegments <= fill + 0.001f;
                Faceplate.Led(new Rect(lx, plate.y + 58f, 9f, 6f), fill >= 1f ? Faceplate.Jade : Faceplate.Le1, on);
                lx += 11f;
            }
            lx += 7f;
        }
    }

    void DrawWaveStrip(Rect strip) {
        Room room = run.CurrentRoom;
        if (room == null)
            return;
        bool safe = room.WaveCount == 0;
        string text = "";
        switch (room.State) {
            case Room.Phase.Starting: text = "GET READY"; break;
            case Room.Phase.Fighting: text = "WAVE " + (room.WaveIndex + 1) + "/" + room.WaveCount + "  ·  " + room.AliveCount + " LEFT"; break;
            case Room.Phase.Cleared:
                if (run.Generated != null)
                    text = run.IsLastRoom ? "CLEARED  ·  THE CLIMB IS DONE" : "CLEARED  ·  THE VEILS LIFT  →";
                else
                    text = safe ? "EXIT OPEN  →" : run.IsLastRoom ? "CLEARED  ·  TAKE THE EXIT TO FINISH  →" : "CLEARED  ·  EXIT OPEN  →";
                break;
        }
        if (text.Length == 0)
            return;

        int pips = safe ? 0 : room.WaveCount;
        float textWidth = HudDraw.TextWidth(readout, text);
        float w = textWidth + 20f + (pips > 0 ? pips * 14f + 8f : 0f);
        var rect = new Rect(Mathf.Round(strip.center.x - w * 0.5f), strip.y, Mathf.Round(w), strip.height);
        HudDraw.Fill(new Rect(rect.x, rect.y + 2f, rect.width, rect.height), new Color(0f, 0f, 0f, 0.5f));
        HudDraw.Fill(rect, Faceplate.Br3);
        Faceplate.Lcd(Faceplate.Inset(rect, 1f));
        GUI.Label(new Rect(rect.x + 10f, rect.y, textWidth + 4f, rect.height), text, readout);
        for (int i = 0; i < pips; i++) {
            bool done = room.State == Room.Phase.Cleared || i < room.WaveIndex;
            bool current = room.State == Room.Phase.Fighting && i == room.WaveIndex;
            var pip = new Rect(rect.x + 18f + textWidth + i * 14f, rect.center.y - 4f, 8f, 8f);
            Faceplate.Led(pip, current ? Faceplate.Br5 : Faceplate.Le3, done || current);
        }
    }

    void DrawCenterMessage(float width, float height) {
        string heading = null, text = null;
        if (run.State == RunManager.Phase.Dead) {
            heading = "YOU DIED";
            text = "Reached room " + run.CombatIndex + " / " + run.CombatRoomCount + " in " + FormatTime(run.RunTime) +
                   "\nPress " + run.RestartKey + " to restart";
        }
        else if (run.State == RunManager.Phase.Complete) {
            heading = "RUN COMPLETE";
            text = "All " + run.CombatRoomCount + " rooms in " + FormatTime(run.RunTime) +
                   "\nPress " + run.RestartKey + " to play again";
        }
        if (heading == null)
            return;

        HudDraw.Fill(new Rect(0, 0, width, height), new Color(Faceplate.Tw0.r, Faceplate.Tw0.g, Faceplate.Tw0.b, 0.45f));
        var plate = new Rect(Mathf.Round(width * 0.5f - 280f), Mathf.Round(height * 0.5f - 90f), 560f, 170f);
        Faceplate.Panel(plate);
        Faceplate.Engraved(new Rect(plate.x, plate.y + 18f, plate.width, 56f), heading, big);
        var lcd = new Rect(plate.x + 40f, plate.y + 92f, plate.width - 80f, 56f);
        Faceplate.Lcd(lcd);
        GUI.Label(lcd, text, detail);
    }

    static string FormatTime(float seconds) {
        int total = Mathf.FloorToInt(seconds);
        return (total / 60) + ":" + (total % 60).ToString("00");
    }

    void EnsureStyles() {
        if (title != null)
            return;
        title = Faceplate.Label(14, Faceplate.Br5);
        status = Faceplate.Label(11, Faceplate.Br5);
        readout = Faceplate.Readout(15, Faceplate.Le3);
        readoutDim = Faceplate.Readout(15, Faceplate.Le1);
        heal = Faceplate.Readout(15, Faceplate.Le4, TextAnchor.MiddleRight);
        big = Faceplate.Label(40, Faceplate.Br6, TextAnchor.MiddleCenter);
        detail = Faceplate.Readout(17, Faceplate.Le3, TextAnchor.MiddleCenter);
    }
}
