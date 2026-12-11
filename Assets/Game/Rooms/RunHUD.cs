using UnityEngine;

// Run overlay (IMGUI, Faceplate kit): a health plate with an LED ladder and the dash LEDs in
// the bottom-left corner (beside the synth bar), the wave readout as a banner at the top centre
// that fades a few seconds after it changes, the death / run-complete plate, and the fade used
// between rooms. Room numbers and names aren't shown during play.
public class RunHUD : MonoBehaviour
{
    [SerializeField] RunManager run;
    [SerializeField] PlayerController player;

    const float PlateWidth = 387f, PlateHeight = 140f, Margin = 13f, BannerTop = 105f, BannerHold = 4f;
    const int Segments = 20, DashSegments = 3;

    GUIStyle title, readout, readoutDim, status, big, detail, heal, banner;
    float shownHealth = -1f;
    string bannerText = "";
    float bannerSince = -100f;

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
            // the workbench view fills the bottom of the screen: the plate waits in the top-left corner
            Rect plate = new Rect(Margin, RackHUD.BenchOpen ? Margin : Mathf.Round(height - Margin - PlateHeight), PlateWidth, PlateHeight);
            DrawHealth(plate);
            DrawWaveStrip(new Rect(width * 0.5f - 160f, BannerTop, 320f, 38f));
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
        float x = plate.x + 16f, right = plate.xMax - 16f;
        Faceplate.Engraved(new Rect(x, plate.y + 12f, 160f, 28f), "HEALTH", title);

        string number = Mathf.CeilToInt(Mathf.Max(0f, health.Current)).ToString();
        string max = " / " + health.Max.ToString("0");
        float nw = HudDraw.TextWidth(readout, number);
        float numberWidth = nw + HudDraw.TextWidth(readoutDim, max) + 12f;
        Rect lcd = new Rect(right - numberWidth, plate.y + 12f, numberWidth, 28f);
        Faceplate.Lcd(lcd);
        GUI.Label(new Rect(lcd.x + 6f, lcd.y, nw, lcd.height), number, readout);
        GUI.Label(new Rect(lcd.x + 6f + nw, lcd.y, lcd.width, lcd.height), max, readoutDim);
        if (Time.time - run.LastHealTime < 1.5f)
            GUI.Label(new Rect(lcd.x - 60f, lcd.y, 54f, lcd.height), "+" + run.LastHeal.ToString("0"), heal);

        Faceplate.VuLadder(new Rect(x, plate.y + 50f, right - x, 34f), fraction, shownHealth, Segments);

        // Dash: one block of LEDs per charge. A ready charge is jade, the one refilling fills in green
        float stamina = player.DashStamina;
        Faceplate.Engraved(new Rect(x, plate.y + 96f, 80f, 28f), "DASH", status);
        float lx = x + 80f;
        for (int charge = 0; charge < player.DashCharges; charge++) {
            float fill = Mathf.Clamp01(stamina - charge);
            for (int i = 0; i < DashSegments; i++) {
                bool on = (i + 1f) / DashSegments <= fill + 0.001f;
                Faceplate.Led(new Rect(lx, plate.y + 103f, 12f, 14f), fill >= 1f ? Faceplate.Jade : Faceplate.Le1, on);
                lx += 14f;
            }
            lx += 12f;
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
        // Shown when it changes (but not for the enemy count ticking down), then fades out
        string key = room.State == Room.Phase.Fighting ? "WAVE " + room.WaveIndex : text;
        if (key != bannerText) {
            bannerText = key;
            bannerSince = Time.time;
        }
        float age = Time.time - bannerSince;
        float alpha = room.State == Room.Phase.Starting ? 1f : Mathf.Clamp01((BannerHold + 1f - age) / 1f);
        if (alpha <= 0f)
            return;
        Color before = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        if (room.State == Room.Phase.Fighting)
            text = "WAVE " + (room.WaveIndex + 1) + " / " + room.WaveCount;

        int pips = safe ? 0 : room.WaveCount;
        float textWidth = HudDraw.TextWidth(banner, text);
        float w = textWidth + 28f + (pips > 0 ? pips * 16f + 8f : 0f);
        var rect = new Rect(Mathf.Round(strip.center.x - w * 0.5f), strip.y, Mathf.Round(w), strip.height);
        HudDraw.Fill(new Rect(rect.x, rect.y + 2f, rect.width, rect.height), new Color(0f, 0f, 0f, 0.5f));
        HudDraw.Fill(rect, Faceplate.Br3);
        Faceplate.Lcd(Faceplate.Inset(rect, 1f));
        GUI.Label(new Rect(rect.x + 14f, rect.y, textWidth + 4f, rect.height), text, banner);
        for (int i = 0; i < pips; i++) {
            bool done = room.State == Room.Phase.Cleared || i < room.WaveIndex;
            bool current = room.State == Room.Phase.Fighting && i == room.WaveIndex;
            var pip = new Rect(rect.x + 24f + textWidth + i * 16f, rect.center.y - 5f, 10f, 10f);
            Faceplate.Led(pip, current ? Faceplate.Br5 : Faceplate.Le3, done || current);
        }
        GUI.color = before;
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
        title = Faceplate.Label(18, Faceplate.Br5);
        status = Faceplate.Label(17, Faceplate.Tw6);
        readout = Faceplate.Readout(21, Faceplate.Le3);
        readoutDim = Faceplate.Readout(21, Faceplate.Le1);
        heal = Faceplate.Readout(19, Faceplate.Le4, TextAnchor.MiddleRight);
        banner = Faceplate.Readout(20, Faceplate.Le3);
        big = Faceplate.Label(40, Faceplate.Br6, TextAnchor.MiddleCenter);
        detail = Faceplate.Readout(17, Faceplate.Le3, TextAnchor.MiddleCenter);
    }
}
