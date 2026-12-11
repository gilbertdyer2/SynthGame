using UnityEngine;

// Two pieces of the rack HUD about numbers and timing:
//  - the hover plate: point at a device (bar or workbench), the Mod Wheel or a part in the case
//    and a plate above the rack says what it does, briefly, in numbers (DeviceReadout). Values
//    that follow the knob read a/b/c: the set notch (lit) and one either side; a part in the
//    case lights none (it isn't set yet).
//  - the quantize control: OFF to 1/2 note. On the bar it is a small LCD at the right end
//    (click for the next value, right-click for the previous, or scroll), on the workbench a
//    row of keys. Its BEAT LED blinks on the grid (on quarter notes when off), Q lights while a
//    press waits for the line.
public partial class RackHUD
{
    const float BarQuant = 72f;
    const float HoverRefresh = 0.3f;

    DeviceSlot hoverSlot;
    int hoverKnob;
    ModuleInstance hoverSpare;
    string hoverKey = "";
    float hoverBuilt = -100f;
    DeviceReadout.Text hoverText;
    GUIStyle hoverTitle, hoverBody, hoverFoot, quantLabel;

    static readonly DeviceReadout.Colors HoverColors = new DeviceReadout.Colors {
        dim = "#" + ColorUtility.ToHtmlStringRGB(Faceplate.Tw5),
        lit = "#" + ColorUtility.ToHtmlStringRGB(Faceplate.Br6),
        plain = "#" + ColorUtility.ToHtmlStringRGB(Faceplate.Br5),
    };

    void BeginHover() {
        hoverSlot = null;
        hoverSpare = null;
    }

    void HoverDevice(Rect r, DeviceSlot slot, int knob) {
        if (drag == Drag.None && slot != null && r.Contains(mouse)) {
            hoverSlot = slot;
            hoverKnob = knob;
        }
    }

    void HoverSpare(Rect r, ModuleInstance module) {
        if (drag == Drag.None && module != null && r.Contains(mouse))
            hoverSpare = module;
    }

    bool Hovering => hoverSlot != null || hoverSpare != null;

    // The plate, centred on `centerX` with its bottom edge at `bottom`; false when nothing is hovered
    bool DrawHover(float centerX, float bottom, float maxWidth) {
        if (!Hovering)
            return false;
        EnsureHoverStyles();
        string key = hoverSlot != null
            ? "d" + hoverSlot.device + (hoverSlot == weapon.Layout.Wheel ? "w" : "") + ":" + hoverKnob + ":" + (hoverKnob >= 0 && hoverKnob < hoverSlot.defs.Length ? hoverSlot.BaseNotch(hoverKnob) + "," + hoverSlot.Window(hoverKnob) : "")
            : "s" + hoverSpare.GetHashCode();
        if (key != hoverKey || Time.unscaledTime - hoverBuilt > HoverRefresh) {
            hoverKey = key;
            hoverBuilt = Time.unscaledTime;
            hoverText = hoverSlot != null
                ? DeviceReadout.Describe(weapon.Patch, weapon.Tuning, weapon.Layout, hoverSlot, hoverKnob, HoverColors)
                : DeviceReadout.DescribeSpare(weapon.Patch, weapon.Tuning, hoverSpare, HoverColors);
        }

        float w = Mathf.Min(maxWidth, 700f), inner = w - 32f;
        float titleH = 26f;
        float bodyH = hoverBody.CalcHeight(new GUIContent(hoverText.body), inner);
        float footH = string.IsNullOrEmpty(hoverText.footer) ? 0f : 22f;
        float h = 12f + titleH + bodyH + footH + 12f;
        var rect = new Rect(Mathf.Round(centerX - w * 0.5f), Mathf.Round(bottom - h), w, h);
        HudDraw.Fill(new Rect(rect.x, rect.y + 3f, rect.width, rect.height), new Color(0f, 0f, 0f, 0.35f));
        HudDraw.Fill(rect, new Color(Faceplate.Tw0.r, Faceplate.Tw0.g, Faceplate.Tw0.b, 0.94f));
        HudDraw.Outline(rect, Faceplate.Br2);
        HudDraw.Fill(new Rect(rect.x, rect.y, rect.width, 2f), Faceplate.Br4);
        float x = rect.x + 16f, y = rect.y + 12f;
        GUI.Label(new Rect(x, y, inner, titleH), hoverText.title, hoverTitle);
        y += titleH;
        GUI.Label(new Rect(x, y, inner, bodyH), hoverText.body, hoverBody);
        y += bodyH;
        if (footH > 0f)
            GUI.Label(new Rect(x, y + 4f, inner, footH - 4f), hoverText.footer, hoverFoot);
        return true;
    }

    void EnsureHoverStyles() {
        if (hoverTitle != null)
            return;
        hoverTitle = Faceplate.Label(18, Faceplate.Br5);
        hoverTitle.fontStyle = FontStyle.Bold;
        hoverBody = Faceplate.Label(16, Faceplate.Tw7, TextAnchor.UpperLeft, true);
        hoverBody.richText = true;
        hoverFoot = Faceplate.Label(13, Faceplate.Tw5);
        quantLabel = Faceplate.Readout(Mathf.RoundToInt(11f * barScale), Faceplate.Le3, TextAnchor.MiddleCenter);
    }

    // ---------------------------------------------------------------- quantize

    void StepQuantize(int by) {
        int n = BeatGrid.Values.Length;
        weapon.Quantize = (NoteValue)((((int)weapon.Quantize + by) % n + n) % n);
    }

    // The grid LED: lit just after each line (quarter notes while quantize is off)
    bool BeatLit() {
        MusicConductor music = MusicConductor.Active;
        if (music == null || !music.Playing)
            return false;
        double step = music.GridStepMs(weapon.Quantize != NoteValue.Off ? weapon.Quantize : NoteValue.N4);
        if (step <= 0)
            return false;
        return BeatGrid.SinceLine(music.TimeMs, step) < System.Math.Min(90.0, step * 0.5);
    }

    void DrawBarQuantize(Rect r, float k) {
        EnsureHoverStyles();
        HudDraw.Fill(r, Faceplate.Tw1);
        HudDraw.Outline(r, Faceplate.Tw0);
        GUI.Label(new Rect(r.x, r.y + 2f * k, r.width, 12f * k), "QUANTIZE", barTiny);
        var lcd = new Rect(r.x + 5f * k, r.y + 18f * k, r.width - 10f * k, 26f * k);
        Faceplate.Lcd(lcd);
        GUI.Label(lcd, BeatGrid.Label(weapon.Quantize), quantLabel);
        var leftKey = new Rect(r.x + 5f * k, lcd.yMax + 5f * k, (r.width - 14f * k) * 0.5f, 16f * k);
        var rightKey = new Rect(leftKey.xMax + 4f * k, leftKey.y, leftKey.width, leftKey.height);
        if (GUI.Button(leftKey, "◂", button))
            StepQuantize(-1);
        if (GUI.Button(rightKey, "▸", button))
            StepQuantize(1);
        float ledY = leftKey.yMax + 7f * k;
        Faceplate.Led(new Rect(r.x + 8f * k, ledY, 7f * k, 7f * k), Faceplate.Le3, BeatLit());
        GUI.Label(new Rect(r.x + 17f * k, ledY - 3f * k, 30f * k, 12f * k), "BEAT", styleLeft(barTiny));
        Faceplate.Led(new Rect(r.xMax - 26f * k, ledY, 7f * k, 7f * k), Faceplate.Pe1, weapon.NoteQueued);
        GUI.Label(new Rect(r.xMax - 17f * k, ledY - 3f * k, 14f * k, 12f * k), "Q", styleLeft(barTiny));

        Event e = Event.current;
        if (lcd.Contains(e.mousePosition)) {
            if (e.type == EventType.MouseDown && (e.button == 0 || e.button == 1)) {
                StepQuantize(e.button == 0 ? 1 : -1);
                e.Use();
            }
            else if (e.type == EventType.ScrollWheel) {
                StepQuantize(e.delta.y > 0f ? -1 : 1);
                e.Use();
            }
        }
    }

    // The workbench's quantize plate: a key per grid
    void DrawBenchQuantize(Rect r) {
        Faceplate.Panel(r);
        GUI.Label(new Rect(r.x + 16f, r.y + 8f, 200f, 20f), "QUANTIZE  ·  notes wait for the grid", benchSmall);
        Faceplate.Led(new Rect(r.xMax - 64f, r.y + 13f, 8f, 8f), Faceplate.Le3, BeatLit());
        GUI.Label(new Rect(r.xMax - 52f, r.y + 8f, 40f, 18f), "BEAT", benchSmall);
        int n = BeatGrid.Values.Length;
        float w = (r.width - 32f - 4f * (n - 1)) / n;
        for (int i = 0; i < n; i++) {
            NoteValue v = BeatGrid.Values[i];
            if (Choice(new Rect(r.x + 16f + i * (w + 4f), r.y + 36f, w, 26f), v == weapon.Quantize, BeatGrid.Label(v)))
                weapon.Quantize = v;
        }
    }

    readonly System.Collections.Generic.Dictionary<GUIStyle, GUIStyle> leftStyles = new System.Collections.Generic.Dictionary<GUIStyle, GUIStyle>();

    GUIStyle styleLeft(GUIStyle s) {
        if (!leftStyles.TryGetValue(s, out GUIStyle d)) {
            d = new GUIStyle(s) { alignment = TextAnchor.UpperLeft };
            leftStyles[s] = d;
        }
        return d;
    }
}
