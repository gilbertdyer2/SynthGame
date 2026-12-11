using System.Collections.Generic;
using UnityEngine;

// The rack's two faces, as agreed in the HUD layout sandbox (Synth HUD Layout Sandbox artifact):
//  - the synth bar, always on in a fight, bottom centre beside the health plate: the Mod Wheel,
//    then every device in chain order, each with its one live dial (a modulator visibly turns
//    it), a symbol on each side for what the two ends of the knob do (the side it leans to is
//    lit) and an LED that blinks when the device touches a note. The synth shows its ADSR
//    envelope with a playhead. Standing on a part, dashed triangles open between the modules
//    with the number key that slots it in there (and the change in estimated DPS).
//  - the workbench view (expanded, Tab; opens by itself at a bench): the same chain, large,
//    with notch dials to drag up / down (or click), [+] to widen a window, patch cables from a modulator's OUT jack
//    to a knob's IN jack, the synth's envelope and oscilloscope, and the case below.
// Editing rules, drag and drop, merging and salvage stay in RackHUD.cs; this file only lays out
// and draws, filling in the hit areas (gapRects, deviceRects, wheelRect, ...) the drop code reads.
public partial class RackHUD
{
    [Header("Synth bar")]
    [Tooltip("Reference pixels (1600x900 GUI space) per bar unit; 1.24 is the size agreed in the sandbox")]
    [SerializeField] float barScale = 1.24f;
    [SerializeField] float toastSeconds = 3.5f;

    // The bar, in bar units
    const float BarPadY = 8f, BarPadX = 10f, BarModule = 112f, BarSynth = 220f, BarWheel = 78f, BarSep = 14f, BarSlot = 26f;
    const float BarHeight = 116f, BarBottom = 12f, HealthPlateRight = 400f;
    // The workbench, in reference pixels
    const float BenchWheel = 125f, BenchModule = 158f, BenchSynth = 370f, BenchGap = 13f, BenchModuleHeight = 197f;
    const float BenchHead = 37f, BenchTray = 117f;

    // True while the workbench view is open (RunHUD moves the health plate out of its way)
    public static bool BenchOpen { get; private set; }

    readonly Dictionary<long, Vector2> inJacks = new Dictionary<long, Vector2>();
    readonly Dictionary<int, Vector2> outJacks = new Dictionary<int, Vector2>();
    int patchFrom = int.MinValue;          // OUT jack picked up: -1 the Mod Wheel, else a rack device
    int synthKnobShown = -1;               // the synth knob the workbench dial shows
    // The dial held down (Ableton style: press anywhere on it, drag up / down; shift = fine)
    int dialDevice = -1, dialKnob = -1, dialFromNotch;
    float dialFromY;
    bool dialFine;
    const float DialPixelsPerNotch = 14f, DialFinePixelsPerNotch = 42f;
    string toastTitle = "", toastText = "";
    float toastAt = -100f;
    readonly List<ModuleInstance> knownModules = new List<ModuleInstance>();
    bool knownReady;
    GUIStyle barName, barSub, barTiny, barLcd, benchTitle, benchSub, benchTip, benchName, benchSmall, benchLcd, toastName, toastBody;

    static long JackKey(int device, int knob) => ((long)device << 16) | (uint)(knob & 0xffff);

    // ---------------------------------------------------------------- toast

    // A module that has just gone into the rack gets a line above the bar: its name and what it does
    void WatchForNewModules() {
        Rack rack = weapon.Patch.rack;
        if (knownReady) {
            foreach (ModuleInstance m in rack.modules) {
                if (m == null || knownModules.Contains(m))
                    continue;
                ModuleDef def = weapon.Tuning.GetModule(m.kind);
                if (def == null)
                    continue;
                toastTitle = def.displayName.ToUpper();
                toastText = def.subtitle;
                toastAt = Time.unscaledTime;
            }
        }
        knownModules.Clear();
        foreach (ModuleInstance m in rack.modules)
            if (m != null)
                knownModules.Add(m);
        knownReady = true;
    }

    void DrawToast(Rect above) {
        float age = Time.unscaledTime - toastAt;
        if (age > toastSeconds)
            return;
        float a = Mathf.Clamp01(age / 0.2f) * Mathf.Clamp01((toastSeconds - age) / 0.6f);
        Color before = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, a);
        float nw = HudDraw.TextWidth(toastName, toastTitle), tw = HudDraw.TextWidth(toastBody, toastText);
        float w = Mathf.Max(420f, nw + tw + 60f), h = 45f;
        var rect = new Rect(Mathf.Round(above.center.x - w * 0.5f), Mathf.Round(above.y - h - 14f), w, h);
        HudDraw.Fill(rect, new Color(Faceplate.Tw0.r, Faceplate.Tw0.g, Faceplate.Tw0.b, 0.82f));
        float x = rect.center.x - (nw + 14f + tw) * 0.5f;
        GUI.Label(new Rect(x, rect.y, nw + 4f, h), toastTitle, toastName);
        GUI.Label(new Rect(x + nw + 14f, rect.y, tw + 4f, h), toastText, toastBody);
        GUI.color = before;
    }

    // ---------------------------------------------------------------- the synth bar (combat)

    void DrawBar(float width, float height) {
        BenchOpen = false;
        RackLayout layout = weapon.Layout;
        float k = barScale;

        // Standing on a part: where each number key would put it
        var insertKey = new Dictionary<int, int>();
        var replaceKey = new Dictionary<int, int>();
        HotswapPrompt hotswap = HotswapPrompt.Active;
        if (hotswap != null && hotswap.ForModule) {
            for (int i = 1; i < hotswap.Options.Count && i <= 9; i++) {
                HotswapOption o = hotswap.Options[i];
                if (o.action == HotswapAction.Insert) insertKey[o.gap] = i;
                else if (o.action == HotswapAction.Replace) replaceKey[o.device] = i;
            }
        }
        float Sep(int gap) => insertKey.ContainsKey(gap) ? BarSlot + 6f : BarSep;

        int count = layout.devices.Count;
        float units = BarPadX * 2f + BarWheel;
        for (int d = 0; d < count; d++)
            units += Sep(d) + (layout.devices[d].isSynth ? BarSynth : BarModule);
        if (insertKey.ContainsKey(count))
            units += BarSlot + 6f;
        units += BarSep + BarQuant;
        float barW = units * k, barH = BarHeight * k;
        float left = Mathf.Max(width * 0.5f - barW * 0.5f, HealthPlateRight + 12f);
        left = Mathf.Min(left, width - 12f - barW);
        var bar = new Rect(Mathf.Round(left), Mathf.Round(height - BarBottom - barH), Mathf.Round(barW), Mathf.Round(barH));
        Faceplate.Panel(bar);
        blockRect = bar;
        uiRects.Add(bar);

        float x = bar.x + BarPadX * k, top = bar.y + BarPadY * k, h = (BarHeight - BarPadY * 2f) * k;
        DrawBarWheel(new Rect(x, top, BarWheel * k - 4f, h), k);
        x += BarWheel * k;
        for (int d = 0; d <= count; d++) {
            float sw = (d < count || insertKey.ContainsKey(d) ? Sep(d) : 0f) * k;
            if (sw > 0f) {
                var sep = new Rect(x, top, sw, h);
                if (insertKey.TryGetValue(d, out int key))
                    DrawSlotTriangle(Faceplate.Inset(sep, 3f * k), key, hotswap.DpsChange(key), k, hotswap);
                else if (d > 0)
                    GUI.Label(sep, "›", barSub);
                x += sw;
            }
            if (d == count)
                break;
            DeviceSlot slot = layout.devices[d];
            float w = (slot.isSynth ? BarSynth : BarModule) * k;
            DrawBarModule(slot, new Rect(x, top, w, h), k, replaceKey.TryGetValue(d, out int swap) ? swap : 0, hotswap);
            x += w;
        }
        x += BarSep * k;
        DrawBarQuantize(new Rect(x, top, BarQuant * k - 4f, h), k);
        // Pointing at a device says what it does; otherwise a new module's toast
        if (!DrawHover(bar.center.x, bar.y - 12f, width - 24f))
            DrawToast(bar);
    }

    void DrawBarWheel(Rect r, float k) {
        HudDraw.Fill(r, Faceplate.Tw1);
        HudDraw.Outline(r, Faceplate.Tw0);
        HoverDevice(r, weapon.Layout.Wheel, 0);
        GUI.Label(new Rect(r.x, r.y + 2f * k, r.width, 12f * k), "MOD · RMB", barTiny);
        float level = Mathf.Clamp01(weapon.Modulator.WheelLevel);
        var slot = new Rect(r.center.x - 19f * k, r.y + 17f * k, 30f * k, 56f * k);
        HudDraw.Fill(slot, Faceplate.Tw3);
        Rect face = Faceplate.Inset(slot, 2f * k);
        HudDraw.Fill(face, Faceplate.Tw0);
        // ridges roll up as the wheel is pushed
        float pitch = 9f * k, offset = (level * 36f * k) % pitch;
        GUI.BeginClip(face);
        for (float y = -offset; y < face.height; y += pitch)
            HudDraw.Fill(new Rect(0f, y, face.width, 4f * k), Faceplate.Tw4);
        GUI.EndClip();
        var meter = new Rect(slot.xMax + 4f * k, slot.y, 6f * k, slot.height);
        HudDraw.Fill(meter, Faceplate.Tw0);
        HudDraw.Fill(new Rect(meter.x, meter.yMax - meter.height * level, meter.width, meter.height * level), Faceplate.Pa2);
        string aim = weapon.Layout.Wheel != null ? "→ " + ModWheel.AimLabel(weapon.Patch, weapon.Layout) : "empty";
        GUI.Label(new Rect(r.x, slot.yMax + 2f * k, r.width, 14f * k), aim, barTiny);
    }

    void DrawSlotTriangle(Rect r, int key, float delta, float k, HotswapPrompt hotswap) {
        Vector2 a = new Vector2(r.x, r.y), b = new Vector2(r.xMax, r.center.y), c = new Vector2(r.x, r.yMax);
        HudDraw.Fill(new Rect(r.x, r.y + r.height * 0.25f, r.width * 0.5f, r.height * 0.5f), new Color(Faceplate.Jade.r, Faceplate.Jade.g, Faceplate.Jade.b, 0.12f));
        Dashed(a, b, Faceplate.Jade, k);
        Dashed(b, c, Faceplate.Jade, k);
        Dashed(c, a, Faceplate.Jade, k);
        var text = new Rect(r.x, r.center.y - 14f * k, r.width * 0.72f, 14f * k);
        GUI.Label(text, key.ToString(), barLcd);
        GUI.Label(new Rect(r.x - 4f * k, text.yMax, r.width * 0.8f + 8f * k, 12f * k), (delta >= 0f ? "+" : "") + delta.ToString("0"), barTiny);
        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition)) {
            hotswap.Choose(key);
            e.Use();
        }
    }

    static void Dashed(Vector2 from, Vector2 to, Color color, float k) {
        float length = Vector2.Distance(from, to), dash = 3f * k, gap = 2f * k;
        for (float t = 0f; t < length; t += dash + gap) {
            Vector2 p = Vector2.Lerp(from, to, t / length), q = Vector2.Lerp(from, to, Mathf.Min(length, t + dash) / length);
            HudDraw.Line(p, q, color, Mathf.Max(1f, 1f * k));
        }
    }

    void DrawBarModule(DeviceSlot slot, Rect r, float k, int swapKey, HotswapPrompt hotswap) {
        if (slot.isSynth && !weapon.Patch.HasSynth) {
            DrawNoSynth(slot, r, k, barName, barSub);
            return;
        }
        HudDraw.Fill(r, Faceplate.Tw2);
        HudDraw.Outline(r, Faceplate.Tw0);
        HudDraw.Fill(new Rect(r.x, r.y, r.width, 3f * k), slot.isSynth ? Faceplate.Jade : Faceplate.RarityColor(slot.rarity));
        var head = new Rect(r.x, r.y + 3f * k, r.width, 18f * k);
        HudDraw.Fill(head, HeaderFill(slot));
        barName.normal.textColor = HeaderText(slot);
        GUI.Label(new Rect(head.x + 6f * k, head.y, head.width - 20f * k, head.height), BarTitle(slot), barName);
        bool lit = slot.device < pulse.Length && Time.unscaledTime - pulse[slot.device] < 0.15f;
        if (slot.IsModulator)
            lit = ModulatorLevel(slot) > 0.9f;
        Vector2 led = new Vector2(head.xMax - 8f * k, head.center.y);
        Faceplate.Dot(led, 3.5f * k, lit ? LedColor(slot) : Faceplate.Tw0);
        if (swapKey > 0) {
            var badge = new Rect(head.xMax - 50f * k, head.y + 1f * k, 34f * k, head.height - 2f * k);
            Faceplate.Lcd(badge);
            GUI.Label(badge, "[" + swapKey + "]⇄", barLcd);
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && badge.Contains(e.mousePosition)) {
                hotswap.Choose(swapKey);
                e.Use();
            }
        }

        int knob = ShownKnob(slot);
        HoverDevice(r, slot, knob);
        float rowY = head.yMax + 6f * k, dial = 50f * k, icon = 14f * k, gap = 6f * k;
        float rowW = icon * 2f + dial + gap * 2f + (slot.isSynth ? gap + 112f * k : 0f);
        float x = r.x + (r.width - rowW) * 0.5f;
        if (knob >= 0) {
            float lean = Lean(slot, knob);
            DrawEndIcon(new Rect(x, rowY + (dial - icon) * 0.5f, icon, icon), slot.defs[knob].id, -1, IconColor(lean, -1));
            Dial(new Vector2(x + icon + gap + dial * 0.5f, rowY + dial * 0.5f), dial * 0.5f, slot, knob, false);
            DrawEndIcon(new Rect(x + icon + gap * 2f + dial, rowY + (dial - icon) * 0.5f, icon, icon), slot.defs[knob].id, 1, IconColor(lean, 1));
        }
        if (slot.isSynth)
            DrawAdsr(new Rect(x + icon * 2f + dial + gap * 3f, rowY, 112f * k, dial), k);
        FitLabel(new Rect(r.x + 3f * k, rowY + dial + 3f * k, r.width - 6f * k, 16f * k), BarSubtitle(slot, knob, false), BarSubtitle(slot, knob, true), barSub, barSubSmall);
    }

    // ---------------------------------------------------------------- the workbench view

    void DrawBench(float width, float height) {
        BenchOpen = true;
        RackLayout layout = weapon.Layout;
        SynthPatch patch = weapon.Patch;
        Rack rack = patch.rack;
        inJacks.Clear();
        outJacks.Clear();

        // Darken the lower part of the screen (a ramp, then solid) so the bench reads over any floor
        for (int i = 0; i < 12; i++) {
            float y0 = height * (0.3f + i * 0.03f);
            HudDraw.Fill(new Rect(0f, y0, width, height * 0.03f + 1f), new Color(Faceplate.Tw0.r, Faceplate.Tw0.g, Faceplate.Tw0.b, 0.72f * (i + 1) / 13f));
        }
        HudDraw.Fill(new Rect(0f, height * 0.66f, width, height * 0.34f), new Color(Faceplate.Tw0.r, Faceplate.Tw0.g, Faceplate.Tw0.b, 0.72f));

        // Header plate
        var headPlate = new Rect(Mathf.Round(width * 0.5f - 232f), 27f, 465f, 77f);
        Faceplate.Panel(headPlate);
        string title = RackRules.AtBench ? "WORKBENCH" : CanEdit ? "THE RACK" : "THE RACK  ·  LOCKED";
        string sub = CanEdit ? "Equip and reorder effects. Drag a part off the rack to drop it." : "Edit at a workbench. Pick parts up to hotswap them in.";
        Faceplate.Engraved(new Rect(headPlate.x + 18f, headPlate.y + 10f, headPlate.width - 36f, 28f), title, benchTitle);
        GUI.Label(new Rect(headPlate.x + 18f, headPlate.y + 40f, headPlate.width - 36f, 26f), sub, benchSub);
        var quantPlate = new Rect(headPlate.xMax + 16f, headPlate.y, 340f, headPlate.height);
        DrawBenchQuantize(quantPlate);
        uiRects.Add(headPlate);
        uiRects.Add(quantPlate);

        // Chain: Mod Wheel, then every device with a gap before each and after the last
        int count = layout.devices.Count;
        float chainW = BenchWheel + BenchGap * (count + 1);
        for (int d = 0; d < count; d++)
            chainW += layout.devices[d].isSynth ? BenchSynth : BenchModule;
        if (!rack.IsFull)
            chainW += 100f + BenchGap;
        float panelW = chainW + 26f;
        float trayY = height - 23f - BenchTray;
        float panelH = BenchHead + BenchModuleHeight + 13f;
        float panelY = trayY - 21f - panelH;
        var panel = new Rect(Mathf.Round(width * 0.5f - panelW * 0.5f), panelY, panelW, panelH);

        GUI.Label(new Rect(panel.x, panel.y - 38f, panel.width, 30f),
            "Drag a module by its header into a gap to reorder. Drop on duplicate modules in the case to merge.", benchTip);
        Faceplate.Panel(panel);
        uiRects.Add(panel);
        GUI.Label(new Rect(panel.x + 16f, panel.y + 8f, 400f, 20f), "SIGNAL CHAIN  ›  left to right", benchSmall);

        float x = panel.x + 13f, top = panel.y + BenchHead;
        wheelRect = new Rect(x, top, BenchWheel, BenchModuleHeight);
        DrawBenchWheel(wheelRect);
        x += BenchWheel;
        for (int d = 0; d <= count; d++) {
            gapRects[d] = new Rect(x, top, BenchGap, BenchModuleHeight);
            DrawGap(d, gapRects[d]);
            x += BenchGap;
            if (d == count)
                break;
            DeviceSlot slot = layout.devices[d];
            var rect = new Rect(x, top, slot.isSynth ? BenchSynth : BenchModule, BenchModuleHeight);
            deviceRects[d] = rect;
            DrawBenchModule(slot, rect);
            x += rect.width;
        }
        placeholderRect = Rect.zero;
        if (!rack.IsFull) {
            placeholderRect = new Rect(x, top, 100f, BenchModuleHeight);
            bool hot = IsModuleDrag && placeholderRect.Contains(mouse);
            HudDraw.Fill(placeholderRect, new Color(1f, 1f, 1f, hot ? 0.1f : 0.04f));
            HudDraw.Outline(placeholderRect, hot ? DropOk : Dim);
            GUI.Label(placeholderRect, "+\nempty slot\n(" + (rack.Capacity - rack.modules.Count) + " free)", benchSmall);
        }
        DrawCables();
        if (patchFrom != int.MinValue && outJacks.TryGetValue(patchFrom, out Vector2 held))
            Faceplate.Cable(held, mouse, Faceplate.Pa2, 30f);
        if (weapon.SignalStages)
            DrawStages(panel.x, panel.y - 44f, panel.width);

        // The case
        var tray = new Rect(Mathf.Round(width * 0.5f - 612f), trayY, 1225f, BenchTray);
        uiRects.Add(tray);
        DrawTray(tray);
        DrawHover(width * 0.5f, panel.y - 8f, Mathf.Max(panel.width, 700f));
        // Clicks on these never play a note (the chain rect is in scaled space: widen generously)
        blockRect = new Rect(0f, Mathf.Min(headPlate.y, panelY - 44f), width, height);
        if (Event.current.type == EventType.MouseDown && patchFrom != int.MinValue && Event.current.button == 1) {
            patchFrom = int.MinValue;
            Event.current.Use();
        }
    }

    void DrawBenchWheel(Rect r) {
        bool hot = IsModuleDrag && r.Contains(mouse) && DraggedModule != null && DraggedModule.IsModulator;
        HoverDevice(r, weapon.Layout.Wheel, 0);
        HudDraw.Fill(r, Faceplate.Tw2);
        HudDraw.Outline(r, hot ? DropOk : Faceplate.Tw0, hot ? 2f : 1f);
        HudDraw.Fill(new Rect(r.x, r.y, r.width, 3f), Faceplate.Tw4);
        var head = new Rect(r.x, r.y + 3f, r.width, 22f);
        HudDraw.Fill(head, weapon.WheelActive ? Color.Lerp(Faceplate.Mo2, Color.white, 0.2f) : Faceplate.Mo2);
        benchName.normal.textColor = Faceplate.Le3;
        GUI.Label(new Rect(head.x + 6f, head.y, head.width - 8f, head.height), "MOD WHEEL", benchName);
        GUI.Label(new Rect(r.x + 6f, head.yMax + 2f, r.width - 8f, 16f), "RMB · any knob", benchSmall);

        DeviceSlot wheel = weapon.Layout.Wheel;
        var slot = new Rect(r.center.x - 17f, r.y + 55f, 34f, 80f);
        HudDraw.Fill(slot, Faceplate.Tw3);
        Rect face = Faceplate.Inset(slot, 2f);
        HudDraw.Fill(face, Faceplate.Tw0);
        float level = Mathf.Clamp01(weapon.Modulator.WheelLevel), pitch = 9f, offset = (level * 40f) % pitch;
        GUI.BeginClip(face);
        for (float y = -offset; y < face.height; y += pitch)
            HudDraw.Fill(new Rect(0f, y, face.width, 4f), Faceplate.Tw4);
        GUI.EndClip();

        Event e = Event.current;
        var nameRect = new Rect(r.x + 6f, r.y + 142f, r.width - 12f, 18f);
        GUI.Label(nameRect, wheel != null ? wheel.name + " · " + wheel.rarity : "empty: drop an LFO or Envelope", benchSmall);
        if (wheel != null && CanEdit && e.type == EventType.MouseDown && (nameRect.Contains(e.mousePosition) || face.Contains(e.mousePosition))) {
            if (e.button == 0) {
                drag = Drag.WheelModule;
                dragFrom = -1;
            }
            else if (e.button == 1) {
                if (weapon.Inventory.Add(weapon.Patch.wheel)) {
                    weapon.Patch.wheel = null;
                    weapon.RackChanged();
                }
                else {
                    Flash("The case is full");
                }
            }
            e.Use();
        }
        if (wheel != null)
            OutJack(-1, new Vector2(r.xMax - 16f, r.yMax - 16f), r);
    }

    // The synth's place when none is equipped: an empty outline that takes a synth from the case
    void DrawNoSynth(DeviceSlot slot, Rect r, float k, GUIStyle nameStyle, GUIStyle subStyle) {
        bool hot = drag == Drag.CaseSynth && r.Contains(mouse);
        HudDraw.Fill(r, new Color(1f, 1f, 1f, hot ? 0.1f : 0.03f));
        HudDraw.Outline(r, hot ? DropOk : Faceplate.Jade, hot ? 2f : 1f);
        HoverDevice(r, slot, -1);
        nameStyle.normal.textColor = Faceplate.Le3;
        GUI.Label(new Rect(r.x + 6f * k, r.y + 4f * k, r.width - 12f * k, 20f * k), "NO SYNTH", nameStyle);
        GUI.Label(new Rect(r.x + 6f * k, r.y + 26f * k, r.width - 12f * k, r.height - 30f * k), "Nothing plays. Pick a synth up, or drag one here from the case.", styleWrap(subStyle));
    }

    void DrawBenchModule(DeviceSlot slot, Rect r) {
        if (slot.isSynth && !weapon.Patch.HasSynth) {
            DrawNoSynth(slot, r, 1f, benchName, benchSmall);
            return;
        }
        bool synthTarget = slot.isSynth && drag == Drag.CaseSynth && r.Contains(mouse);
        HudDraw.Fill(r, Faceplate.Tw2);
        HudDraw.Outline(r, synthTarget ? DropOk : Faceplate.Tw0, synthTarget ? 2f : 1f);
        float glow = slot.device < pulse.Length ? Mathf.Clamp01(1f - (Time.unscaledTime - pulse[slot.device]) / 0.25f) : 0f;
        HudDraw.Fill(new Rect(r.x, r.y, r.width, 3f), slot.isSynth ? Faceplate.Jade : Faceplate.RarityColor(slot.rarity));
        var head = new Rect(r.x, r.y + 3f, r.width, 22f);
        HudDraw.Fill(head, Color.Lerp(HeaderFill(slot), Color.white, glow * 0.25f));
        benchName.normal.textColor = HeaderText(slot);
        string name = slot.isSynth ? "SYNTH  ·  " + (string.IsNullOrEmpty(weapon.Patch.synthName) ? "starter" : weapon.Patch.synthName) : slot.name.ToUpper();
        GUI.Label(new Rect(head.x + 6f, head.y, head.width - 12f, head.height), name, benchName);
        if (!slot.isSynth)
            GUI.Label(new Rect(head.x + 6f, head.y, head.width - 12f, head.height), slot.rarity.ToString().ToUpper(), benchSmallRight);
        string subtitle = slot.isSynth ? weapon.Stats.Shape.displayName + " · " + weapon.Patch.waveform + (weapon.Patch.layerHasOwnWaveform ? " + " + weapon.Patch.layerWaveform : "")
                                        : slot.def.subtitle;
        GUI.Label(new Rect(r.x + 6f, head.yMax, r.width - 12f, 16f), subtitle, benchSmall);

        Event e = Event.current;
        if (slot.isSynth && CanEdit && e.type == EventType.MouseDown && e.button == 0 && head.Contains(e.mousePosition)) {
            drag = Drag.RackSynth;
            dragFrom = slot.device;
            e.Use();
        }
        if (!slot.isSynth && CanEdit && e.type == EventType.MouseDown && head.Contains(e.mousePosition)) {
            if (e.button == 0) {
                drag = Drag.RackModule;
                dragFrom = slot.device;
            }
            else if (e.button == 1) {
                if (RackEditing.Stash(weapon.Patch.rack, slot.device, weapon.Inventory))
                    weapon.RackChanged();
                else
                    Flash("The case is full");
            }
            e.Use();
        }

        int knob = slot.isSynth ? BenchSynthKnob(slot) : (slot.defs.Length > 0 ? 0 : -1);
        HoverDevice(r, slot, knob);
        float dialR = 35f;
        Vector2 c = slot.isSynth ? new Vector2(r.x + 20f + dialR, r.y + 42f + dialR) : new Vector2(r.center.x, r.y + 42f + dialR);
        if (knob >= 0) {
            float lean = Lean(slot, knob);
            DrawEndIcon(new Rect(c.x - dialR - 26f, c.y - 10f, 20f, 20f), slot.defs[knob].id, -1, IconColor(lean, -1));
            DrawEndIcon(new Rect(c.x + dialR + 6f, c.y - 10f, 20f, 20f), slot.defs[knob].id, 1, IconColor(lean, 1));
            Dial(c, dialR, slot, knob, CanEdit);
            if (CanUpgrade && slot.knobs[knob].LaidOut && !slot.defs[knob].fullRange) {
                DrawWiden(slot, knob, new Rect(c.x - dialR - 18f, c.y + 18f, 16f, 16f), -1);
                DrawWiden(slot, knob, new Rect(c.x + dialR + 2f, c.y + 18f, 16f, 16f), +1);
            }
            GUI.Label(new Rect(c.x - 60f, r.y + 117f, 120f, 18f), slot.defs[knob].label.ToUpper(), benchName);
            Vector2 jack = new Vector2(c.x, r.y + 145f);
            InJack(slot, knob, jack);
            float ew = slot.isSynth ? 104f : r.width - 8f;
            var ends = new Rect(Mathf.Max(r.x + 4f, c.x - ew * 0.5f), r.y + 153f, ew, 14f);
            if (string.IsNullOrEmpty(slot.defs[knob].lowEnd)) {
                GUI.Label(ends, slot.defs[knob].Display(slot.ValueAt(knob, slot.liveNotch[knob]), Mathf.RoundToInt(slot.liveNotch[knob])), benchSmallCenter);
            }
            else {
                string lowText = "◂ " + Short(slot.defs[knob].lowEnd), highText = Short(slot.defs[knob].highEnd) + " ▸";
                FitLabel(ends, lowText, lowText, benchSmallCenter, benchTinyCenter);
                FitLabel(new Rect(ends.x, ends.yMax, ends.width, ends.height), highText, highText, benchSmallCenter, benchTinyCenter);
            }
        }
        // Signal Stages modules keep several knobs: small dials for the rest
        if (!slot.isSynth && slot.defs.Length > 1) {
            for (int i = 1; i < slot.defs.Length && i < 4; i++)
                Dial(new Vector2(r.x + 22f + (i - 1) * 40f, r.yMax - 22f), 14f, slot, i, CanEdit);
        }

        if (slot.isSynth) {
            DrawAdsr(new Rect(r.x + 118f, r.y + 42f, 120f, 100f), 1f);
            DrawScope(new Rect(r.x + 244f, r.y + 42f, 120f, 100f));
            DrawSynthTabs(slot, new Rect(r.x + 118f, r.y + 150f, r.width - 126f, 20f));
            string drift = weapon.Patch.synth.drift != null && weapon.Patch.synth.drift.on ? "drifts " + weapon.Patch.synth.drift.knob : "steady";
            GUI.Label(new Rect(r.x + 118f, r.y + 174f, r.width - 126f, 16f), drift + (weapon.Patch.subOsc ? "  ·  sub-osc" : ""), benchSmall);
        }
        if (slot.IsModulator) {
            string wave = slot.IsLfo ? ModuleDef.LfoWaveNames[Mathf.Clamp(slot.module.wave, 0, 3)] + " wave" : slot.module.invert ? "pushes down" : "pushes up";
            var waveRect = new Rect(r.x + 6f, r.yMax - 16f, r.width - 50f, 14f);
            if (slot.IsEnvelope && CanEdit && GUI.Button(waveRect, wave, button)) {
                slot.module.invert = !slot.module.invert;
                weapon.RackChanged();
            }
            else if (!slot.IsEnvelope) {
                GUI.Label(waveRect, wave + (slot.module.cable ? " · cable" : ""), benchSmall);
            }
            OutJack(slot.device, new Vector2(r.xMax - 16f, r.yMax - 16f), r);
            if (devPanel && GUI.Button(new Rect(r.x + 6f, r.yMax - 44f, r.width - 12f, 16f), slot.module.cable ? "dev: remove patch cable" : "dev: add patch cable", button)) {
                slot.module.cable = !slot.module.cable;
                weapon.RackChanged();
            }
        }
    }

    // Which synth knob the workbench dial shows: the one picked on its tabs, else what a
    // modulator or the Mod Wheel moves, else Detune
    int BenchSynthKnob(DeviceSlot synth) {
        if (synthKnobShown >= 0 && synthKnobShown < synth.defs.Length)
            return synthKnobShown;
        synthKnobShown = ShownKnob(synth);
        return synthKnobShown;
    }

    void DrawSynthTabs(DeviceSlot synth, Rect r) {
        int n = synth.defs.Length;
        if (n == 0)
            return;
        float w = r.width / n;
        for (int i = 0; i < n; i++) {
            var tab = new Rect(r.x + i * w, r.y, w - 3f, r.height);
            bool on = i == synthKnobShown;
            bool moved = Mathf.Abs(synth.liveNotch[i] - synth.BaseNotch(i)) > 0.01f;
            if (GUI.Button(tab, synth.defs[i].label.ToUpper(), on ? buttonLit : button))
                synthKnobShown = i;
            if (moved)
                HudDraw.Fill(new Rect(tab.x + 2f, tab.yMax - 3f, tab.width - 4f, 2f), Faceplate.Pa2);
            // cables to a knob not on the dial end at its tab
            inJacks[JackKey(synth.device, i)] = new Vector2(tab.center.x, tab.yMax);
        }
    }

    void OutJack(int source, Vector2 at, Rect module) {
        outJacks[source] = at;
        GUI.Label(new Rect(at.x - 40f, at.y - 8f, 28f, 16f), "OUT", benchSmallRight);
        Faceplate.Jack(at);
        if (patchFrom == source)
            Faceplate.Dot(at, 9f, new Color(Faceplate.Pa2.r, Faceplate.Pa2.g, Faceplate.Pa2.b, 0.4f));
        Event e = Event.current;
        if (CanEdit && e.type == EventType.MouseDown && e.button == 0 && Vector2.Distance(e.mousePosition, at) < 10f) {
            patchFrom = patchFrom == source ? int.MinValue : source;
            e.Use();
        }
    }

    void InJack(DeviceSlot slot, int knob, Vector2 at) {
        inJacks[JackKey(slot.device, knob)] = at;
        bool can = patchFrom != int.MinValue && CanPatch(patchFrom, slot);
        Faceplate.Jack(at);
        if (can)
            Faceplate.Dot(at, 9f, new Color(Faceplate.Le3.r, Faceplate.Le3.g, Faceplate.Le3.b, 0.35f + 0.25f * Mathf.Sin(Time.unscaledTime * 8f)));
        Event e = Event.current;
        if (patchFrom != int.MinValue && e.type == EventType.MouseDown && e.button == 0 && Vector2.Distance(e.mousePosition, at) < 10f) {
            if (can)
                Patch(patchFrom, slot, knob);
            else
                Flash("A modulator in the rack moves the device right after it; the Mod Wheel reaches any knob");
            patchFrom = int.MinValue;
            e.Use();
        }
    }

    bool CanPatch(int source, DeviceSlot target) {
        if (source == -1)
            return true;
        DeviceSlot from = source >= 0 && source < weapon.Layout.devices.Count ? weapon.Layout.devices[source] : null;
        return from != null && weapon.Layout.ModTarget(from) == target;
    }

    void Patch(int source, DeviceSlot target, int knob) {
        SynthPatch patch = weapon.Patch;
        if (source == -1) {
            if (target.isSynth)
                ModWheel.AimAtSynth(patch, target.defs[knob].id);
            else
                ModWheel.AimAtModule(patch, target.module);
        }
        else if (target.isSynth) {
            weapon.Layout.devices[source].module.lfoTarget = target.defs[knob].id;
        }
        weapon.RackChanged();
    }

    void DrawCables() {
        RackLayout layout = weapon.Layout;
        if (layout.Wheel != null && outJacks.TryGetValue(-1, out Vector2 wheelOut)) {
            DeviceSlot target = layout.WheelTarget(weapon.Patch, out int knob);
            if (target != null && inJacks.TryGetValue(JackKey(target.device, knob), out Vector2 to))
                Faceplate.Cable(wheelOut, to, Faceplate.Bl1, 40f + Mathf.Abs(to.x - wheelOut.x) * 0.12f);
        }
        foreach (DeviceSlot slot in layout.devices) {
            if (!slot.IsModulator || !outJacks.TryGetValue(slot.device, out Vector2 from))
                continue;
            DeviceSlot target = layout.ModTarget(slot);
            if (target == null)
                continue;
            int knob = target.isSynth ? target.TargetKnob(slot.module.lfoTarget) : 0;
            if (knob >= 0 && inJacks.TryGetValue(JackKey(target.device, knob), out Vector2 to))
                Faceplate.Cable(from, to, Faceplate.Pa1, 40f + Mathf.Abs(to.x - from.x) * 0.12f);
        }
    }

    void DrawTray(Rect tray) {
        ModuleInventory inventory = weapon.Inventory;
        Faceplate.Panel(tray);
        float x = tray.x + 16f, y = tray.y + 10f;
        float synthW = 220f, salvageW = 150f;
        float modulesW = tray.width - 32f - synthW - salvageW - 40f;
        GUI.Label(new Rect(x, y, modulesW, 18f), "CASE · MODULES " + inventory.Count + " / " + inventory.Capacity, benchSmall);
        if (inventoryRects.Length != inventory.Capacity)
            inventoryRects = new Rect[inventory.Capacity];
        Event e = Event.current;
        float cell = (modulesW - 8f * (inventory.Capacity - 1)) / Mathf.Max(1, inventory.Capacity);
        for (int i = 0; i < inventory.Capacity; i++) {
            var rect = new Rect(x + i * (cell + 8f), y + 24f, cell, tray.height - 44f);
            inventoryRects[i] = rect;
            ModuleInstance module = inventory.Get(i);
            HoverSpare(rect, module);
            bool hot = IsModuleDrag && rect.Contains(mouse);
            bool beingDragged = drag == Drag.InventoryModule && dragFrom == i;
            bool twin = IsModuleDrag && module != null && !beingDragged && ModuleInventory.CanMerge(DraggedModule, module);
            if (module != null && !beingDragged) {
                ModuleDef def = weapon.Tuning.GetModule(module.kind);
                HudDraw.Fill(rect, Faceplate.Tw2);
                HudDraw.Fill(new Rect(rect.x, rect.y, rect.width, 3f), Faceplate.RarityColor(module.rarity));
                benchName.normal.textColor = Faceplate.Br6;
                GUI.Label(new Rect(rect.x + 7f, rect.y + 5f, rect.width - 10f, 18f), def.displayName.ToUpper(), benchName);
                string word = def.subtitle.Split(':')[0];
                int ups = module.Upgrades(weapon.Tuning);
                GUI.Label(new Rect(rect.x + 7f, rect.y + 24f, rect.width - 10f, 16f), twin ? "twin: merge → " + (module.rarity + 1) : word + " · " + module.rarity + (ups > 0 ? " +" + ups : ""), benchSmall);
            }
            else {
                HudDraw.Outline(rect, Faceplate.Tw3);
            }
            if (twin)
                HudDraw.Outline(Faceplate.Inset(rect, -2f), Color.Lerp(Faceplate.Br4, Faceplate.Br6, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f)), 2f);
            else if (hot)
                HudDraw.Outline(rect, DropOk, 2f);
            if (CanEdit && module != null && e.type == EventType.MouseDown && rect.Contains(e.mousePosition)) {
                if (e.button == 0) {
                    drag = Drag.InventoryModule;
                    dragFrom = i;
                }
                else if (e.button == 1 && e.shift) {
                    inventory.Take(i);
                    Flash("Discarded " + weapon.Tuning.GetModule(module.kind).displayName);
                }
                else if (e.button == 1) {
                    Rack rack = weapon.Patch.rack;
                    if (RackEditing.Equip(inventory, i, rack, rack.DeviceCount))
                        weapon.RackChanged();
                    else
                        Flash(rack.IsFull ? "Rack is full (" + rack.Capacity + " modules)" : "Can't equip there");
                }
                e.Use();
            }
        }

        // Spare synths
        x += modulesW + 20f;
        GUI.Label(new Rect(x, y, synthW, 18f), "SPARE SYNTHS", benchSmall);
        float sw = (synthW - 8f * (inventory.SynthCapacity - 1)) / Mathf.Max(1, inventory.SynthCapacity);
        if (synthRects.Length != inventory.SynthCapacity)
            synthRects = new Rect[inventory.SynthCapacity];
        for (int i = 0; i < inventory.SynthCapacity; i++) {
            var rect = new Rect(x + i * (sw + 8f), y + 24f, sw, tray.height - 44f);
            synthRects[i] = rect;
            SynthUnit unit = inventory.GetSynth(i);
            if (drag == Drag.CaseSynth && dragFrom == i && !rect.Contains(mouse))
                unit = null;   // being dragged away
            if (drag == Drag.RackSynth && rect.Contains(mouse))
                HudDraw.Outline(Faceplate.Inset(rect, -2f), DropOk, 2f);
            if (unit != null) {
                HudDraw.Fill(rect, Faceplate.Tw2);
                HudDraw.Fill(new Rect(rect.x, rect.y, rect.width, 3f), Faceplate.Jade);
                benchName.normal.textColor = Faceplate.Le3;
                GUI.Label(new Rect(rect.x + 7f, rect.y + 5f, rect.width - 10f, 18f), weapon.Tuning.GetShape(unit.shape).displayName.ToUpper(), benchName);
                GUI.Label(new Rect(rect.x + 7f, rect.y + 24f, rect.width - 10f, 16f), unit.Drifting ? "drift · " + unit.device.drift.knob : unit.waveform.ToString(), benchSmall);
            }
            else {
                HudDraw.Outline(rect, Faceplate.Tw3);
            }
            if (CanEdit && unit != null && e.type == EventType.MouseDown && rect.Contains(e.mousePosition)) {
                if (e.button == 1 && e.shift) {
                    inventory.TakeSynth(i);
                    Flash("Discarded " + unit.name);
                }
                else if (e.button == 0) {
                    // a click plays it (let go on the same slot), a drag can take it elsewhere
                    drag = Drag.CaseSynth;
                    dragFrom = i;
                }
                else {
                    SynthUnit playing = SynthUnit.TakeFrom(weapon.Patch);
                    inventory.TakeSynth(i);
                    unit.ApplyTo(weapon.Patch);
                    if (playing != null)
                        inventory.AddSynth(playing);
                    synthKnobShown = -1;
                    weapon.RackChanged();
                    Flash("Playing " + unit.name);
                }
                e.Use();
            }
        }

        // Salvage bin with the spare parts
        x += synthW + 20f;
        GUI.Label(new Rect(x, y, salvageW, 18f), "SALVAGE", benchSmall);
        salvageRect = new Rect(x, y + 24f, salvageW, tray.height - 44f);
        bool salvageHot = IsModuleDrag && salvageRect.Contains(mouse);
        Dashed(new Vector2(salvageRect.x, salvageRect.y), new Vector2(salvageRect.xMax, salvageRect.y), salvageHot ? DropOk : Faceplate.Br2, 1f);
        Dashed(new Vector2(salvageRect.xMax, salvageRect.y), new Vector2(salvageRect.xMax, salvageRect.yMax), salvageHot ? DropOk : Faceplate.Br2, 1f);
        Dashed(new Vector2(salvageRect.xMax, salvageRect.yMax), new Vector2(salvageRect.x, salvageRect.yMax), salvageHot ? DropOk : Faceplate.Br2, 1f);
        Dashed(new Vector2(salvageRect.x, salvageRect.yMax), new Vector2(salvageRect.x, salvageRect.y), salvageHot ? DropOk : Faceplate.Br2, 1f);
        GUI.Label(new Rect(salvageRect.x, salvageRect.y + 2f, salvageRect.width, 28f), inventory.spareParts.ToString(), benchLcd);
        GUI.Label(new Rect(salvageRect.x, salvageRect.y + 30f, salvageRect.width, 16f), "spare parts · drop here", benchSmallCenter);
    }

    // ---------------------------------------------------------------- shared pieces

    // A notched dial: ticks round a 270° sweep (dim outside the window, brass inside, bright at
    // the set notch, violet where a modulator has it now), a needle at the live value. While
    // editing, press anywhere on the dial and drag up / down to turn it (shift: finer), like a DAW
    // knob; clicking a notch in the window or scrolling over the dial also sets it.
    void Dial(Vector2 c, float radius, DeviceSlot slot, int i, bool editable) {
        int count = slot.NotchCount(i);
        Vector2Int window = slot.Window(i);
        int set = slot.BaseNotch(i);
        float live = slot.liveNotch[i];
        int liveN = Mathf.RoundToInt(live);
        bool moved = Mathf.Abs(live - set) > 0.01f;
        Event e = Event.current;
        // A press can end anywhere (or while this dial isn't drawn): let go of the dial then
        if (dialDevice >= 0 && !Input.GetMouseButton(0) && e.type != EventType.MouseDrag)
            dialDevice = -1;
        bool held = editable && dialDevice == slot.device && dialKnob == i;
        Faceplate.Dot(c, radius, held ? Faceplate.Br3 : Faceplate.Tw3);
        Faceplate.Dot(c, radius - Mathf.Max(1.5f, radius * 0.08f), Faceplate.Tw0);
        float span = Mathf.Max(1, count - 1);
        float thick = Mathf.Max(2f, radius * 0.12f);
        for (int n = 0; n < count; n++) {
            float f = n / span;
            bool inside = n >= window.x && n <= window.y;
            Color col = moved && n == liveN ? Faceplate.Pa2 : n == set ? Faceplate.Br6 : inside ? Faceplate.Br3 : Faceplate.Tw2;
            Vector2 a = HudDraw.KnobPoint(c, radius * 0.66f, f), b = HudDraw.KnobPoint(c, radius * 0.86f, f);
            HudDraw.Line(a, b, col, thick);
            if (editable && inside && drag == Drag.None && e.type == EventType.MouseDown && e.button == 0
                && Vector2.Distance(e.mousePosition, (a + b) * 0.5f) < Mathf.Max(6f, radius * 0.22f)) {
                slot.SetNotch(i, n);
                weapon.KnobsChanged();
                HoldDial(slot, i, n, e);
                e.Use();
            }
        }
        if (editable && drag == Drag.None && e.type == EventType.MouseDown && e.button == 0 && Vector2.Distance(e.mousePosition, c) < radius) {
            HoldDial(slot, i, set, e);
            e.Use();
        }
        if (held && e.type == EventType.MouseDrag) {
            // Up turns it up; shift re-anchors so switching to fine doesn't jump
            if (e.shift != dialFine) {
                dialFine = e.shift;
                dialFromY = e.mousePosition.y;
                dialFromNotch = set;
            }
            float per = dialFine ? DialFinePixelsPerNotch : DialPixelsPerNotch;
            int to = dialFromNotch + Mathf.RoundToInt((dialFromY - e.mousePosition.y) / per);
            if (to != set) {
                slot.SetNotch(i, to);
                weapon.KnobsChanged();
                // Pushed past the window's end: turning back responds at once
                if (slot.BaseNotch(i) != to) {
                    dialFromNotch = slot.BaseNotch(i);
                    dialFromY = e.mousePosition.y;
                }
            }
            e.Use();
        }
        HudDraw.Line(c, HudDraw.KnobPoint(c, radius * 0.6f, live / span), moved ? Faceplate.Pa2 : Faceplate.Br6, thick);
        Faceplate.Dot(c, radius * 0.32f, Faceplate.Tw3);
        if (editable && drag == Drag.None && e.type == EventType.ScrollWheel && Vector2.Distance(e.mousePosition, c) < radius) {
            slot.SetNotch(i, set - (int)Mathf.Sign(e.delta.y));
            weapon.KnobsChanged();
            e.Use();
        }
    }

    void HoldDial(DeviceSlot slot, int i, int fromNotch, Event e) {
        dialDevice = slot.device;
        dialKnob = i;
        dialFromNotch = fromNotch;
        dialFromY = e.mousePosition.y;
        dialFine = e.shift;
    }

    // The envelope on a green screen: its shape, the part played so far, a playhead, the stage.
    // A Swell reads CHARGE / READY / FIRE (its release is the shot).
    void DrawAdsr(Rect r, float k) {
        Faceplate.Lcd(r);
        EnvelopeParams env = weapon.Stats.Envelope;
        EnvelopeRunner runner = weapon.Runner;
        Rect g = new Rect(r.x + 4f * k, r.y + 12f * k, r.width - 8f * k, r.height - 16f * k);
        float a = env.attack, d = env.sustain < 1f ? env.decay : 0f;
        float hold = env.IsOneShot ? 0f : Mathf.Max(0.3f, 0.35f * (a + d + env.release));
        float rel = env.IsOneShot ? 0f : env.release;
        float total = Mathf.Max(0.001f, a + d + hold + rel);
        Vector2 P(float time, float level) => new Vector2(g.x + g.width * time / total, g.yMax - g.height * level);
        EnvelopeStage stage = runner.Stage;
        float t;
        switch (stage) {
            case EnvelopeStage.Attack:  t = Mathf.Min(runner.StageTime, a); break;
            case EnvelopeStage.Decay:   t = a + Mathf.Min(runner.StageTime, d); break;
            case EnvelopeStage.Sustain: t = a + d + Mathf.Min(runner.StageTime, hold); break;
            case EnvelopeStage.Release: t = a + d + hold + Mathf.Min(runner.StageTime, rel); break;
            default:                    t = -1f; break;
        }
        var points = new List<(float time, float level)> { (0f, 0f), (a, 1f) };
        if (d > 0f) points.Add((a + d, env.sustain));
        if (!env.IsOneShot) {
            points.Add((a + d + hold, env.sustain));
            points.Add((total, 0f));
        }
        float width = Mathf.Max(1.5f, 1.5f * k);
        for (int i = 1; i < points.Count; i++) {
            var (t0, l0) = points[i - 1];
            var (t1, l1) = points[i];
            HudDraw.Line(P(t0, l0), P(t1, l1), Faceplate.Le1, width);
            if (t > t0) {
                float tt = Mathf.Min(t, t1), lt = Mathf.Lerp(l0, l1, (tt - t0) / Mathf.Max(0.0001f, t1 - t0));
                HudDraw.Line(P(t0, l0), P(tt, lt), Faceplate.Le3, width + 1f);
            }
        }
        if (t >= 0f) {
            Vector2 head = P(t, runner.Level);
            HudDraw.Line(new Vector2(head.x, g.y - 8f * k), new Vector2(head.x, g.yMax), new Color(Faceplate.Le1.r, Faceplate.Le1.g, Faceplate.Le1.b, 0.5f), 1f);
            Faceplate.Dot(head, 3f * k, Faceplate.Le4);
        }
        bool swell = env.releaseIsReload;
        string label = stage == EnvelopeStage.Attack ? (swell ? "CHARGE" : "ATTACK") : stage == EnvelopeStage.Decay ? "DECAY"
                     : stage == EnvelopeStage.Sustain ? (swell ? "READY" : "SUSTAIN") : stage == EnvelopeStage.Release ? (swell ? "FIRE" : "RELEASE") : "";
        var style = k > 1.01f ? barLcd : benchLcdSmall;
        GUI.Label(new Rect(r.x + 3f * k, r.y + 1f, r.width - 6f * k, 12f * k), "ADSR", styleDim(style));
        GUI.Label(new Rect(r.x + 3f * k, r.y + 1f, r.width - 6f * k, 12f * k), label, styleRight(style));
    }

    // The note's wave as its trace draws it: the oscillators summed (detune beats), clipped by
    // drive, its height following the envelope
    void DrawScope(Rect r) {
        Faceplate.Lcd(r);
        TraceStyle ts = TraceStyle.From(weapon.Stats, weapon.CurrentVoice);
        Rect g = Faceplate.Inset(r, 5f);
        HudDraw.Line(new Vector2(g.x, g.center.y), new Vector2(g.xMax, g.center.y), Faceplate.Mo2, 1f);
        float level = 0.15f + 0.85f * Mathf.Clamp01(weapon.Runner.Level);
        float drift = Time.unscaledTime * 0.7f;
        const int N = 48;
        Vector2 previous = Vector2.zero;
        for (int i = 0; i <= N; i++) {
            float u = i / (float)N;
            float phase = u * 3f + drift;
            float v = Osc(ts.osc1, phase, ts.pulseWidth) * 0.5f + Osc(ts.osc2, phase + ts.beat * u * 0.6f, ts.pulseWidth) * 0.5f;
            if (ts.drive > 1.01f)
                v = (float)(System.Math.Tanh(ts.drive * v) / System.Math.Tanh(ts.drive));
            var p = new Vector2(g.x + g.width * u, g.center.y - v * level * g.height * 0.45f);
            if (i > 0)
                HudDraw.Line(previous, p, Faceplate.Le3, 2f);
            previous = p;
        }
        GUI.Label(new Rect(r.x + 4f, r.y + 1f, r.width - 8f, 14f), "SCOPE", styleDim(benchLcdSmall));
    }

    static float Osc(Waveform wave, float phase, float pulseWidth) {
        float p = phase - Mathf.Floor(phase);
        switch (wave) {
            case Waveform.Sine:     return Mathf.Sin(p * Mathf.PI * 2f);
            case Waveform.Triangle: return 1f - 4f * Mathf.Abs(p - 0.5f);
            case Waveform.Square:   return p < Mathf.Clamp(pulseWidth, 0.05f, 0.95f) ? 1f : -1f;
            default:                return 2f * p - 1f;
        }
    }

    // Symbols for the two ends of a knob, drawn in a 16x16 box: side -1 the low end, +1 the high end
    static void DrawEndIcon(Rect r, string id, int side, Color c) {
        Vector2 P(float x, float y) => new Vector2(r.x + x / 16f * r.width, r.y + y / 16f * r.height);
        float lw = Mathf.Max(1.2f, r.width / 11f), s = r.width / 16f;
        void Path(params float[] xy) {
            for (int i = 2; i < xy.Length; i += 2)
                HudDraw.Line(P(xy[i - 2], xy[i - 1]), P(xy[i], xy[i + 1]), c, lw);
        }
        void Dot(float x, float y, float radius, float alpha = 1f) => Faceplate.Dot(P(x, y), radius * s, new Color(c.r, c.g, c.b, c.a * alpha));
        void Wave(float cycles, float amp) {
            const int n = 14;
            for (int i = 1; i <= n; i++) {
                float u0 = (i - 1f) / n, u1 = i / (float)n;
                HudDraw.Line(P(1f + 14f * u0, 8f - amp * Mathf.Sin(u0 * cycles * Mathf.PI * 2f)), P(1f + 14f * u1, 8f - amp * Mathf.Sin(u1 * cycles * Mathf.PI * 2f)), c, lw);
            }
        }
        bool lo = side < 0;
        switch (id) {
            case KnobIds.Rate:
                if (lo) Wave(1f, 6f); else Path(1, 8, 2.5f, 4.5f, 4, 11.5f, 5.5f, 4.5f, 7, 11.5f, 8.5f, 4.5f, 10, 11.5f, 11.5f, 4.5f, 13, 11.5f, 15, 8);
                break;
            case KnobIds.Detune:
                if (lo) Wave(1f, 5f); else Path(1, 9, 2.6f, 3.5f, 4, 12.5f, 5.6f, 2.5f, 7, 11, 8.6f, 4.5f, 10, 13.5f, 11.6f, 3.5f, 13, 10.5f, 15, 6.5f);
                break;
            case KnobIds.Echoes:
                if (lo) { Dot(4.5f, 8, 3.2f); Dot(12, 8, 2.8f, 0.6f); }
                else { Dot(2.8f, 8, 2.2f); Dot(7.3f, 8, 1.8f, 0.6f); Dot(11, 8, 1.5f, 0.6f); Dot(14.2f, 8, 1.2f, 0.32f); }
                break;
            case KnobIds.Grit:
                if (lo) Path(1, 8, 14.5f, 8, 11.5f, 5, 14.5f, 8, 11.5f, 11);
                else for (int i = 0; i < 8; i++) {
                    float ang = i * Mathf.PI / 4f;
                    HudDraw.Line(P(6, 8), P(6 + Mathf.Cos(ang) * (i % 2 == 0 ? 6f : 3.5f), 8 + Mathf.Sin(ang) * (i % 2 == 0 ? 6f : 3.5f)), c, lw);
                }
                break;
            case KnobIds.Linger:
                if (lo) { Path(8, 1.5f, 11, 8.5f); Path(8, 1.5f, 5, 8.5f); Dot(8, 10, 3.3f); }
                else { Dot(8, 4.5f, 1.6f); Dot(4.5f, 11.5f, 3.4f, 0.6f); Dot(8, 11.5f, 3.6f, 0.6f); Dot(11.5f, 11.5f, 3.4f, 0.6f); }
                break;
            case KnobIds.Calm:
                if (lo) Path(1, 12, 4, 4, 4, 12, 7.5f, 4, 7.5f, 12, 11, 4, 11, 12, 15, 4); else Wave(1f, 3.5f);
                break;
            case KnobIds.SpreadKnob:
                if (lo) { Path(2, 8, 14, 6.5f); Path(2, 8, 14, 8); Path(2, 8, 14, 9.5f); }
                else { Path(2, 8, 14, 1.5f); Path(2, 8, 14, 8); Path(2, 8, 14, 14.5f); }
                break;
            case KnobIds.Squash:
                if (lo) { Path(3, 14, 3, 9); Path(8, 14, 8, 2); Path(13, 14, 13, 6); }
                else { Path(3, 14, 3, 6); Path(8, 14, 8, 6); Path(13, 14, 13, 6); }
                break;
            case KnobIds.EnvShape:
            case KnobIds.Attack:
                if (lo) Path(1, 14, 3, 2, 15, 14); else Path(1, 14, 13, 2, 15, 14);
                break;
            case KnobIds.Decay:
            case KnobIds.Release:
                if (lo) Path(1, 2, 4, 14, 15, 14); else Path(1, 2, 15, 14);
                break;
            case KnobIds.Sustain:
                if (lo) Path(1, 13, 15, 13); else Path(1, 3, 15, 3);
                break;
            case KnobIds.PulseWidth:
                if (lo) Path(1, 13, 4, 13, 4, 3, 5.5f, 3, 5.5f, 13, 15, 13); else Path(1, 13, 1, 3, 8, 3, 8, 13, 15, 13);
                break;
            case KnobIds.Octave:
                if (lo) Path(4, 6, 8, 12, 12, 6); else Path(4, 10, 8, 4, 12, 10);
                break;
            default:
                if (lo) Path(11, 3, 4, 8, 11, 13); else Path(5, 3, 12, 8, 5, 13);
                break;
        }
    }

    // ---------------------------------------------------------------- small helpers

    // The knob a device shows on the bar: a module's one knob; on the synth, what a modulator
    // or the Mod Wheel moves, else Detune
    int ShownKnob(DeviceSlot slot) {
        if (slot.defs.Length == 0)
            return -1;
        if (!slot.isSynth)
            return 0;
        RackLayout layout = weapon.Layout;
        foreach (DeviceSlot d in layout.devices) {
            if (d.IsModulator && layout.ModTarget(d) == slot) {
                int k = slot.TargetKnob(d.module.lfoTarget);
                if (k >= 0) return k;
            }
        }
        if (layout.WheelTarget(weapon.Patch, out int wheelKnob) == slot && wheelKnob >= 0)
            return wheelKnob;
        int detune = slot.IndexOf(KnobIds.Detune);
        return detune >= 0 ? detune : 0;
    }

    // -1..1: which end the knob leans to now
    static float Lean(DeviceSlot slot, int knob) {
        float span = Mathf.Max(1, slot.NotchCount(knob) - 1);
        return Mathf.Clamp(slot.liveNotch[knob] / span * 2f - 1f, -1f, 1f);
    }

    static Color IconColor(float lean, int side) {
        if (Mathf.Abs(lean) < 0.05f)
            return Faceplate.Tw6;
        return (lean < 0f) == (side < 0) ? Faceplate.Br6 : Faceplate.Tw4;
    }

    static string Short(string end) {
        int cut = end.IndexOfAny(new[] { ',', ':' });
        return cut > 0 ? end.Substring(0, cut) : end;
    }

    string BarTitle(DeviceSlot slot) {
        if (slot.isSynth) return "SYNTH";
        string n = slot.name.ToUpper();
        return n.Length > 9 ? n.Substring(0, 7) : n;
    }

    // Draws `text`, or the shorter version if it doesn't fit, or that in the smaller style
    static void FitLabel(Rect r, string text, string shorter, GUIStyle style, GUIStyle small) {
        if (HudDraw.TextWidth(style, text) <= r.width) { GUI.Label(r, text, style); return; }
        if (HudDraw.TextWidth(style, shorter) <= r.width) { GUI.Label(r, shorter, style); return; }
        GUI.Label(r, shorter, small);
    }

    string BarSubtitle(DeviceSlot slot, int knob, bool brief) {
        if (knob < 0) return "";
        KnobDef def = slot.defs[knob];
        if (slot.isSynth)
            return brief ? def.label : def.label + " · " + weapon.Patch.waveform.ToString().ToLower();
        if (slot.IsModulator) {
            DeviceSlot target = weapon.Layout.ModTarget(slot);
            int tk = target == null ? -1 : target.isSynth ? target.TargetKnob(slot.module.lfoTarget) : 0;
            string word = slot.def.subtitle.Split(':')[0];
            string to = tk < 0 ? "nothing" : target.defs[tk].label;
            return brief ? "→ " + to : word + " → " + to;
        }
        string first = slot.def.subtitle.Split(':')[0];
        float lean = Lean(slot, knob);
        string side = Mathf.Abs(lean) < 0.05f ? "even" : Short(lean < 0f ? def.lowEnd : def.highEnd);
        return brief ? side : first + " · " + side;
    }

    float ModulatorLevel(DeviceSlot slot) {
        return slot.IsEnvelope ? weapon.Modulator.EnvelopeLevel(slot.device)
                               : 0.5f + 0.5f * RackModulator.Wave(slot.module.wave, weapon.Modulator.Phase(slot.device));
    }

    static Color HeaderFill(DeviceSlot slot) => slot.isSynth ? Faceplate.Jade : slot.IsModulator ? Faceplate.Tw3 : Faceplate.Br2;
    static Color HeaderText(DeviceSlot slot) => slot.isSynth ? Faceplate.Tw0 : slot.IsModulator ? Faceplate.Pa2 : Faceplate.Br6;

    static Color LedColor(DeviceSlot slot) {
        if (slot.isSynth) return Faceplate.Le4;
        if (slot.IsModulator) return Faceplate.Pa2;
        switch (slot.Kind) {
            case ModuleKind.Distortion: return Faceplate.Pe1;
            case ModuleKind.Reverb:     return Faceplate.Pa1;
            default:                    return Faceplate.Br5;
        }
    }

    GUIStyle benchSmallRight, benchSmallCenter, benchTinyCenter, benchLcdSmall, barSubSmall;
    readonly Dictionary<GUIStyle, GUIStyle> dimStyles = new Dictionary<GUIStyle, GUIStyle>(), rightStyles = new Dictionary<GUIStyle, GUIStyle>();

    GUIStyle styleDim(GUIStyle s) {
        if (!dimStyles.TryGetValue(s, out GUIStyle d)) {
            d = new GUIStyle(s) { alignment = TextAnchor.UpperLeft };
            d.normal.textColor = Faceplate.Le1;
            dimStyles[s] = d;
        }
        return d;
    }

    readonly Dictionary<GUIStyle, GUIStyle> wrapStyles = new Dictionary<GUIStyle, GUIStyle>();

    GUIStyle styleWrap(GUIStyle s) {
        if (!wrapStyles.TryGetValue(s, out GUIStyle d)) {
            d = new GUIStyle(s) { alignment = TextAnchor.UpperLeft, wordWrap = true };
            wrapStyles[s] = d;
        }
        return d;
    }

    GUIStyle styleRight(GUIStyle s) {
        if (!rightStyles.TryGetValue(s, out GUIStyle d)) {
            d = new GUIStyle(s) { alignment = TextAnchor.UpperRight };
            rightStyles[s] = d;
        }
        return d;
    }

    void EnsureViewStyles() {
        if (barName != null)
            return;
        float k = barScale;
        barName = Faceplate.Label(Mathf.RoundToInt(12f * k), Faceplate.Br6);
        barName.fontStyle = FontStyle.Bold;
        barSub = Faceplate.Label(Mathf.RoundToInt(11.5f * k), Faceplate.Tw6, TextAnchor.UpperCenter);
        barSubSmall = Faceplate.Label(Mathf.RoundToInt(9.5f * k), Faceplate.Tw6, TextAnchor.UpperCenter);
        barTiny = Faceplate.Label(Mathf.RoundToInt(8.5f * k), Faceplate.Pa2, TextAnchor.UpperCenter);
        barLcd = Faceplate.Readout(Mathf.RoundToInt(9f * k), Faceplate.Le3, TextAnchor.MiddleCenter);
        benchTitle = Faceplate.Label(22, Faceplate.Br6);
        benchSub = Faceplate.Label(17, Faceplate.Tw6);
        benchTip = Faceplate.Label(18, Faceplate.Tw6, TextAnchor.MiddleCenter);
        benchName = Faceplate.Label(14, Faceplate.Br6);
        benchName.fontStyle = FontStyle.Bold;
        benchSmall = Faceplate.Label(12, Faceplate.Tw6);
        benchSmallRight = Faceplate.Label(11, Faceplate.Tw6, TextAnchor.MiddleRight);
        benchSmallCenter = Faceplate.Label(12, Faceplate.Tw6, TextAnchor.MiddleCenter);
        benchTinyCenter = Faceplate.Label(10, Faceplate.Tw6, TextAnchor.MiddleCenter);
        benchLcd = Faceplate.Readout(24, Faceplate.Br5, TextAnchor.MiddleCenter);
        benchLcdSmall = Faceplate.Readout(11, Faceplate.Le3, TextAnchor.UpperRight);
        toastName = Faceplate.Label(21, Faceplate.Br5, TextAnchor.MiddleLeft);
        toastName.fontStyle = FontStyle.Bold;
        toastBody = Faceplate.Label(21, Faceplate.Tw7, TextAnchor.MiddleLeft);
    }
}
