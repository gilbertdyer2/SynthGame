using UnityEngine;

// The "Faceplate" UI kit shared by the IMGUI HUDs: every panel is a piece of synth hardware.
// Dark anodised Twilight plates with brass trim and corner screws, green LCD inserts for
// numbers, LEDs for state. Colours are Mountain City palette entries (docs/art-direction);
// fonts are Chakra Petch (labels) and Share Tech Mono (readouts), both OFL, in Resources.
// Shapes are hard-edged on purpose so the UI sits with the pixel world.
public static class Faceplate
{
    static Color C(byte r, byte g, byte b) => new Color32(r, g, b, 255);

    // Palette (mountain-city.gpl)
    public static readonly Color Tw0 = C(18, 14, 28), Tw1 = C(30, 24, 48), Tw2 = C(45, 36, 66), Tw3 = C(67, 52, 87),
        Tw4 = C(94, 74, 110), Tw5 = C(125, 101, 133), Tw6 = C(160, 138, 160), Tw7 = C(199, 179, 189);
    public static readonly Color Br0 = C(42, 29, 22), Br1 = C(74, 50, 34), Br2 = C(110, 76, 44), Br3 = C(148, 104, 58),
        Br4 = C(185, 140, 76), Br5 = C(214, 178, 106), Br6 = C(236, 215, 154);
    public static readonly Color Mo0 = C(15, 26, 22), Mo2 = C(42, 63, 46), Le1 = C(94, 138, 85), Le2 = C(134, 171, 104),
        Le3 = C(182, 207, 136), Le4 = C(224, 232, 180);
    public static readonly Color Pe0 = C(192, 120, 106), Pe1 = C(224, 159, 128), Pe2 = C(242, 195, 155);
    public static readonly Color Pa0 = C(111, 120, 168), Pa1 = C(148, 163, 200), Pa2 = C(188, 205, 224);
    public static readonly Color Bl1 = C(199, 128, 154), Bl3 = C(246, 208, 208), Co2 = C(85, 80, 90), Co4 = C(149, 140, 142);
    public static readonly Color Ru2 = C(154, 82, 54);
    // Jade is the player's colour; rose marks enemies
    public static readonly Color Jade = C(106, 167, 155), Rose = C(196, 112, 143);

    public static Color RarityColor(Rarity rarity) {
        switch (rarity) {
            case Rarity.Rare:      return Pa1;
            case Rarity.Epic:      return Bl1;
            case Rarity.Legendary: return Br5;
            default:               return Co4;
        }
    }

    // ---------------------------------------------------------------- fonts and styles

    static Font labelFont, readoutFont;
    public static Font LabelFont => labelFont != null ? labelFont : labelFont = Resources.Load<Font>("SynthGame/Fonts/ChakraPetch-SemiBold");
    public static Font ReadoutFont => readoutFont != null ? readoutFont : readoutFont = Resources.Load<Font>("SynthGame/Fonts/ShareTechMono-Regular");

    // Plain text style; call from OnGUI (needs GUI.skin)
    public static GUIStyle Label(int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false) {
        var style = new GUIStyle(GUI.skin.label) { font = LabelFont, fontSize = size, alignment = anchor, wordWrap = wrap, padding = new RectOffset(0, 0, 0, 0) };
        SetTextColor(style, color);
        return style;
    }

    public static GUIStyle Readout(int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft) {
        GUIStyle style = Label(size, color, anchor);
        style.font = ReadoutFont;
        return style;
    }

    // Panel button: dark key with brass rim; lit = LCD green
    public static GUIStyle Button(int size, bool lit = false) {
        var style = new GUIStyle(GUI.skin.button) { font = LabelFont, fontSize = size, alignment = TextAnchor.MiddleCenter, border = new RectOffset(2, 2, 2, 2), padding = new RectOffset(4, 4, 1, 1) };
        if (lit) {
            style.normal.background = style.onNormal.background = Key(Mo2, Le2);
            style.hover.background = style.onHover.background = Key(Mo2, Le4);
            style.active.background = style.onActive.background = Key(Mo0, Le3);
            SetTextColor(style, Le4);
        }
        else {
            style.normal.background = style.onNormal.background = Key(Tw2, Br2);
            style.hover.background = style.onHover.background = Key(Tw3, Br4);
            style.active.background = style.onActive.background = Key(Tw1, Br5);
            SetTextColor(style, Br5);
            style.hover.textColor = style.onHover.textColor = Br6;
        }
        style.focused = style.normal;
        return style;
    }

    public static GUIStyle Toggle(int size) {
        var style = new GUIStyle(GUI.skin.toggle) { font = LabelFont, fontSize = size };
        SetTextColor(style, Tw7);
        return style;
    }

    static void SetTextColor(GUIStyle style, Color color) {
        style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = color;
        style.onNormal.textColor = style.onHover.textColor = style.onActive.textColor = style.onFocused.textColor = color;
    }

    // ---------------------------------------------------------------- textures

    static Texture2D disc, gradient, brushed;
    static readonly System.Collections.Generic.Dictionary<string, Texture2D> keys = new System.Collections.Generic.Dictionary<string, Texture2D>();

    // Soft-edged white disc, tinted with GUI.color
    static Texture2D Disc {
        get {
            if (disc != null)
                return disc;
            const int size = 64;
            disc = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    disc.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d)));
                }
            disc.Apply();
            return disc;
        }
    }

    // Plate face: Tw2 at the top to Tw1 at the bottom
    static Texture2D Gradient {
        get {
            if (gradient != null)
                return gradient;
            gradient = new Texture2D(1, 16, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < 16; y++)
                gradient.SetPixel(0, y, Color.Lerp(Tw1, Tw2, y / 15f));   // texture y is up
            gradient.Apply();
            return gradient;
        }
    }

    // Faint brushed-metal lines, one light row in three
    static Texture2D Brushed {
        get {
            if (brushed != null)
                return brushed;
            brushed = new Texture2D(1, 3, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
            brushed.SetPixel(0, 0, new Color(1f, 1f, 1f, 0.03f));
            brushed.SetPixel(0, 1, Color.clear);
            brushed.SetPixel(0, 2, Color.clear);
            brushed.Apply();
            return brushed;
        }
    }

    // 6x6 key with a one-pixel rim, for 9-sliced buttons
    static Texture2D Key(Color fill, Color rim) {
        string id = ColorUtility.ToHtmlStringRGB(fill) + ColorUtility.ToHtmlStringRGB(rim);
        if (keys.TryGetValue(id, out Texture2D cached) && cached != null)
            return cached;
        var tex = new Texture2D(6, 6, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < 6; y++)
            for (int x = 0; x < 6; x++) {
                bool edge = x == 0 || y == 0 || x == 5 || y == 5;
                tex.SetPixel(x, y, edge ? rim : (y == 4 ? Color.Lerp(fill, rim, 0.25f) : fill));
            }
        tex.Apply();
        keys[id] = tex;
        return tex;
    }

    // ---------------------------------------------------------------- drawing

    static void Tinted(Rect rect, Texture texture, Color color) {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, texture);
        GUI.color = previous;
    }

    public static void Dot(Vector2 center, float radius, Color color) {
        Tinted(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), Disc, color);
    }

    // A faceplate: shadow, brass rim, graded face with brushed lines, top highlight, screws
    public static void Panel(Rect rect, bool shadow = true, bool screws = true) {
        if (shadow)
            HudDraw.Fill(new Rect(rect.x, rect.y + 3, rect.width, rect.height), new Color(Tw0.r, Tw0.g, Tw0.b, 0.8f));
        HudDraw.Fill(rect, Br4);
        Rect face = Inset(rect, 2f);
        GUI.DrawTexture(face, Gradient);
        GUI.DrawTextureWithTexCoords(face, Brushed, new Rect(0f, 0f, 1f, face.height / 3f));
        HudDraw.Fill(new Rect(face.x, face.y, face.width, 1f), new Color(Br6.r, Br6.g, Br6.b, 0.35f));
        if (screws && rect.width > 40f && rect.height > 30f) {
            Screw(new Vector2(face.x + 5f, face.y + 5f));
            Screw(new Vector2(face.xMax - 5f, face.y + 5f));
            Screw(new Vector2(face.x + 5f, face.yMax - 5f));
            Screw(new Vector2(face.xMax - 5f, face.yMax - 5f));
        }
    }

    public static void Screw(Vector2 c) {
        HudDraw.Fill(new Rect(c.x - 3f, c.y - 3f, 6f, 6f), Br1);
        HudDraw.Fill(new Rect(c.x - 2f, c.y - 2f, 4f, 4f), Br4);
        HudDraw.Fill(new Rect(c.x - 2f, c.y - 2f, 2f, 2f), Br6);
    }

    // Green LCD insert (moss rim, near-black face)
    public static void Lcd(Rect rect) {
        HudDraw.Fill(rect, Mo2);
        HudDraw.Fill(Inset(rect, 1f), Mo0);
    }

    // LCD insert sized to its text
    public static Rect LcdLabel(Vector2 center, string text, GUIStyle style) {
        float w = HudDraw.TextWidth(style, text) + 10f;
        var rect = new Rect(Mathf.Round(center.x - w * 0.5f), center.y, Mathf.Round(w), 16f);
        Lcd(rect);
        GUI.Label(rect, text, style);
        return rect;
    }

    public static void Led(Rect rect, Color color, bool on) {
        if (on) {
            HudDraw.Fill(Inset(rect, -2f), new Color(color.r, color.g, color.b, 0.22f));
            HudDraw.Fill(rect, color);
        }
        else {
            HudDraw.Fill(rect, Mo2);
        }
    }

    // Square jewel LED with a dark rim (rarity, the synth's jade)
    public static void Jewel(Vector2 center, Color color) {
        HudDraw.Fill(new Rect(center.x - 6f, center.y - 6f, 12f, 12f), new Color(color.r, color.g, color.b, 0.25f));
        HudDraw.Fill(new Rect(center.x - 5f, center.y - 5f, 10f, 10f), Tw0);
        HudDraw.Fill(new Rect(center.x - 4f, center.y - 4f, 8f, 8f), color);
        HudDraw.Fill(new Rect(center.x - 4f, center.y - 4f, 3f, 3f), Color.Lerp(color, Color.white, 0.5f));
    }

    // Text with a one-pixel dark drop, like silkscreen on metal
    public static void Engraved(Rect rect, string text, GUIStyle style) {
        Color previous = GUI.contentColor;
        GUI.contentColor = new Color(0.08f, 0.06f, 0.12f, 1f);
        GUI.Label(new Rect(rect.x, rect.y + 1f, rect.width, rect.height), text, style);
        GUI.contentColor = previous;
        GUI.Label(rect, text, style);
    }

    // Brass knob with tick marks; the bright arc is the knob's window, the jade needle its value,
    // and a pale dot shows where an LFO has moved it
    public static void Knob(Vector2 c, float r, float from, float to, float value, float live, bool modulated) {
        for (int i = 0; i <= 10; i++) {
            float f = i / 10f;
            HudDraw.Line(HudDraw.KnobPoint(c, r + 3f, f), HudDraw.KnobPoint(c, r + 6f, f), i % 5 == 0 ? Tw6 : Tw4, 1.5f);
        }
        Color window = modulated ? Pa1 : Br5;
        if (to > from)
            HudDraw.KnobArc(c, r + 4.5f, from, to, window, 3f);
        else
            HudDraw.Fill(new Rect(HudDraw.KnobPoint(c, r + 4.5f, from) - Vector2.one * 2f, Vector2.one * 4f), window);

        Dot(c + new Vector2(0f, 2f), r - 1f, Br1);
        Dot(c, r - 1f, Br4);
        Dot(c, r - 4f, Tw2);
        Dot(c + new Vector2(-2f, -2f), r - 9f, Tw3);
        HudDraw.Line(HudDraw.KnobPoint(c, 4f, value), HudDraw.KnobPoint(c, r - 4f, value), modulated ? Pa2 : Le3, 3f);
        if (modulated) {
            Vector2 dot = HudDraw.KnobPoint(c, r + 9f, live);
            HudDraw.Fill(new Rect(dot.x - 3f, dot.y - 3f, 6f, 6f), Pa2);
        }
    }

    // Patch cable sagging between two jacks
    public static void Cable(Vector2 a, Vector2 b, Color color, float sag) {
        Jack(a);
        Jack(b);
        const int segments = 12;
        Vector2 c1 = a + new Vector2(6f, sag), c2 = b + new Vector2(-6f, sag);
        Vector2 Bezier(float t) {
            float u = 1f - t;
            return u * u * u * a + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * b;
        }
        Vector2 previous = a;
        for (int i = 1; i <= segments; i++) {
            Vector2 next = Bezier(i / (float)segments);
            HudDraw.Line(previous, next, Tw0, 8f);
            previous = next;
        }
        previous = a;
        for (int i = 1; i <= segments; i++) {
            Vector2 next = Bezier(i / (float)segments);
            HudDraw.Line(previous, next, color, 5f);
            HudDraw.Line(previous + new Vector2(0f, -1.5f), next + new Vector2(0f, -1.5f), Color.Lerp(color, Color.white, 0.35f), 1f);
            previous = next;
        }
        Plug(a, color);
        Plug(b, color);
    }

    public static void Jack(Vector2 c) {
        Dot(c, 7f, Br5);
        Dot(c, 3.5f, Tw0);
    }

    static void Plug(Vector2 c, Color color) {
        HudDraw.Fill(new Rect(c.x - 4f, c.y - 4f, 8f, 8f), Co2);
        HudDraw.Fill(new Rect(c.x - 3f, c.y + 1f, 6f, 3f), color);
    }

    // LED ladder: green at the top end, amber, red at the low end; "ghost" segments flash where
    // recent damage was
    public static void VuLadder(Rect rect, float fraction, float ghost, int segments) {
        Lcd(rect);
        float gap = 3f;
        float w = (rect.width - 8f - gap * (segments - 1)) / segments;
        bool blink = Mathf.FloorToInt(Time.unscaledTime * 6f) % 2 == 0;
        for (int i = 0; i < segments; i++) {
            float t = (i + 1f) / segments;
            Color col = i < segments / 5 ? Pe0 : i < segments * 2 / 5 ? Br5 : Le2;
            var seg = new Rect(rect.x + 4f + i * (w + gap), rect.y + 4f, w, rect.height - 8f);
            if (t <= fraction + 0.0001f)
                Led(seg, col, true);
            else if (t <= ghost + 0.0001f)
                HudDraw.Fill(seg, blink ? Bl3 : Bl1);
            else
                HudDraw.Fill(seg, Mo2);
        }
    }

    // Segmented meter for a 0..1 amount: lit segments in colour, the rest dark
    public static void Meter(Rect rect, float fraction, int segments, Color color) {
        float gap = 2f;
        float w = (rect.width - gap * (segments - 1)) / segments;
        for (int i = 0; i < segments; i++) {
            var seg = new Rect(rect.x + i * (w + gap), rect.y, w, rect.height);
            bool on = (i + 0.5f) / segments <= fraction;
            HudDraw.Fill(seg, on ? color : Mo2);
        }
    }

    public static Rect Inset(Rect rect, float by) {
        return new Rect(rect.x + by, rect.y + by, rect.width - by * 2f, rect.height - by * 2f);
    }

    // The shared 1600x900 reference scale every HUD lays out in
    public static float GuiScale() {
        return Mathf.Clamp(Mathf.Min(Screen.width / 1600f, Screen.height / 900f), 0.7f, 3f);
    }
}
