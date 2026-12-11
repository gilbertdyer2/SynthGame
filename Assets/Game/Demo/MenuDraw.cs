using UnityEngine;

// The menus' look (title screen, settings, pause): the camp lookout behind the title screen, a
// heading top left, a dark bar of words along the bottom, plain dark panels of rows. A word lights
// up under the mouse; a jade underline marks the hovered word and each row's current choice.
// IMGUI in the 1600x900 reference space (Faceplate.GuiScale), Faceplate's palette and fonts.
public static class MenuDraw
{
    public const float Margin = 80f, PanelTop = 175f, BarHeight = 115f, RowHeight = 38f, LabelWidth = 170f;
    const float WordGap = 52f;

    // One entry of the bottom bar: a word, or an icon (the cog)
    public struct Item
    {
        public string text;
        public Texture icon;
        public string tooltip;
        public bool dim;
        public bool lit;

        public static Item Word(string text, bool dim = false) => new Item { text = text, dim = dim };
        public static Item Icon(Texture icon, string tooltip) => new Item { icon = icon, tooltip = tooltip };
    }

    static GUIStyle heading, word, option, label, value, section, invisible, sliderThumb;
    static Texture2D gear;

    // The reference-space size of the screen; sets GUI.matrix for this OnGUI pass
    public static Vector2 Begin(int depth) {
        Styles();
        GUI.depth = depth;
        float scale = Faceplate.GuiScale();
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        return new Vector2(Screen.width / scale, Screen.height / scale);
    }

    // ---------------------------------------------------------------- backgrounds

    // The camp lookout behind the title screen, slowly moving (TitleBackdrop)
    public static void Backdrop(Vector2 size) => TitleBackdrop.Draw(size);

    public static void Dim(Vector2 size, float alpha) {
        HudDraw.Fill(new Rect(0f, 0f, size.x, size.y), new Color(Faceplate.Tw0.r, Faceplate.Tw0.g, Faceplate.Tw0.b, alpha));
    }

    public static void Heading(string text) {
        var rect = new Rect(Margin, 58f, 1200f, 80f);
        Color c = heading.normal.textColor;
        heading.normal.textColor = Faceplate.Tw0;
        GUI.Label(new Rect(rect.x, rect.y + 4f, rect.width, rect.height), text, heading);
        heading.normal.textColor = c;
        GUI.Label(rect, text, heading);
    }

    public static Rect Panel(Rect rect) {
        HudDraw.Fill(rect, new Color(Faceplate.Tw0.r, Faceplate.Tw0.g, Faceplate.Tw0.b, 0.86f));
        HudDraw.Outline(rect, Faceplate.Tw4, 1f);
        return new Rect(rect.x + 40f, rect.y + 30f, rect.width - 80f, rect.height - 60f);
    }

    // ---------------------------------------------------------------- the bottom bar

    // Draws the bar with its words centred (after an optional plain caption); returns the index clicked, or -1
    public static int Bar(Vector2 size, Item[] items, string caption = null) {
        var bar = new Rect(0f, size.y - BarHeight, size.x, BarHeight);
        HudDraw.Fill(bar, new Color(Faceplate.Tw0.r, Faceplate.Tw0.g, Faceplate.Tw0.b, 0.82f));
        HudDraw.Fill(new Rect(0f, bar.y, size.x, 1f), Faceplate.Tw4);

        var widths = new float[items.Length];
        float total = 0f;
        float captionWidth = caption != null ? HudDraw.TextWidth(word, caption) + 24f : 0f;
        for (int i = 0; i < items.Length; i++) {
            widths[i] = items[i].icon != null ? 34f : HudDraw.TextWidth(word, items[i].text) + 12f;
            total += widths[i] + (i > 0 ? Gap(items, i) : 0f);
        }
        float x = Mathf.Round((size.x - total - captionWidth) * 0.5f);
        float y = bar.center.y - 28f;
        if (caption != null) {
            Color c = word.normal.textColor;
            word.normal.textColor = Faceplate.Tw6;
            GUI.Label(new Rect(x, y, captionWidth, 56f), caption, word);
            word.normal.textColor = c;
            x += captionWidth;
        }
        int clicked = -1;
        for (int i = 0; i < items.Length; i++) {
            if (i > 0)
                x += Gap(items, i);
            var r = new Rect(x, y, widths[i], 56f);
            if (WordButton(r, items[i]))
                clicked = i;
            x += widths[i];
        }
        return clicked;
    }

    // An icon sits close to the word before it
    static float Gap(Item[] items, int i) => items[i].icon != null || items[i - 1].icon != null ? 10f : WordGap;

    static bool WordButton(Rect r, Item item) {
        bool hover = r.Contains(Event.current.mousePosition);
        Color color = hover ? Faceplate.Br6 : item.dim ? Faceplate.Tw6 : Faceplate.Tw7;
        if (item.icon != null) {
            GUI.color = color;
            GUI.DrawTexture(new Rect(r.center.x - 12f, r.center.y - 12f, 24f, 24f), item.icon);
            GUI.color = Color.white;
        }
        else {
            Color c = word.normal.textColor;
            word.normal.textColor = color;
            GUI.Label(r, item.text, word);
            word.normal.textColor = c;
        }
        if (hover || item.lit)
            HudDraw.Fill(new Rect(r.x + 4f, r.yMax - 6f, r.width - 8f, 2f), Faceplate.Jade);
        return GUI.Button(r, new GUIContent("", item.tooltip), invisible);
    }

    // ---------------------------------------------------------------- rows

    public static void Section(ref float y, Rect area, string text) {
        GUI.Label(new Rect(area.x, y, area.width, 22f), text, section);
        y += 28f;
    }

    public static void RowLabel(Rect row, string text) {
        GUI.Label(new Rect(row.x, row.y, LabelWidth, row.height), text, label);
    }

    public static Rect Row(ref float y, Rect area, float height = RowHeight) {
        var row = new Rect(area.x, y, area.width, height);
        y += height + 10f;
        return row;
    }

    // A slider 0..1 with its value shown on the right; returns the new value
    public static float Slider(Rect row, string name, float t, string shown) {
        RowLabel(row, name);
        var track = new Rect(row.x + LabelWidth, row.center.y - 1f, row.width - LabelWidth - 80f, 2f);
        HudDraw.Fill(track, Faceplate.Tw4);
        HudDraw.Fill(new Rect(track.x, track.y, track.width * Mathf.Clamp01(t), 2f), Faceplate.Jade);
        float next = GUI.HorizontalSlider(new Rect(track.x - 6f, row.y, track.width + 12f, row.height), t, 0f, 1f, invisible, sliderThumb);
        float cx = Mathf.Lerp(track.x, track.xMax, next);
        HudDraw.Fill(new Rect(cx - 6f, row.center.y - 8f, 12f, 16f), Faceplate.Br6);
        GUI.Label(new Rect(track.xMax + 14f, row.y, 66f, row.height), shown, value);
        return next;
    }

    public static float Slider01(Rect row, string name, float t) {
        return Slider(row, name, t, Mathf.RoundToInt(t * 100f) + "%");
    }

    // Words in a row (wrapping onto more lines past the row's width); the current one is underlined.
    // Returns the index clicked (current when none) and moves y past the lines used.
    public static int Options(ref float y, Rect area, string name, string[] names, int current) {
        float x0 = area.x + LabelWidth, x = x0;
        float line = y;
        GUI.Label(new Rect(area.x, y, LabelWidth, RowHeight), name, label);
        int result = current;
        for (int i = 0; i < names.Length; i++) {
            float w = HudDraw.TextWidth(option, names[i]) + 20f;
            if (x > x0 && x + w > area.xMax) {
                x = x0;
                line += RowHeight + 2f;
            }
            if (OptionButton(new Rect(x, line, w, RowHeight), names[i], i == current, false))
                result = i;
            x += w + 6f;
        }
        y = line + RowHeight + 10f;
        return result;
    }

    // Words that each switch on and off (underlined while on); returns the index clicked or -1
    public static int Toggles(ref float y, Rect area, string name, string[] names, bool[] on) {
        float x = area.x + LabelWidth;
        GUI.Label(new Rect(area.x, y, LabelWidth, RowHeight), name, label);
        int clicked = -1;
        for (int i = 0; i < names.Length; i++) {
            float w = HudDraw.TextWidth(option, names[i]) + 20f;
            if (OptionButton(new Rect(x, y, w, RowHeight), names[i], on[i], !on[i]))
                clicked = i;
            x += w + 6f;
        }
        y += RowHeight + 10f;
        return clicked;
    }

    // < shown >: returns -1 or +1 when an arrow is clicked
    public static int Stepper(Rect row, string name, string shown) {
        RowLabel(row, name);
        var left = new Rect(row.x + LabelWidth, row.y, 34f, row.height);
        var right = new Rect(row.xMax - 34f, row.y, 34f, row.height);
        GUI.Label(new Rect(left.xMax, row.y, right.x - left.xMax, row.height), shown, value);
        if (OptionButton(left, "<", false, false)) return -1;
        if (OptionButton(right, ">", false, false)) return 1;
        return 0;
    }

    // A small word button at a fixed place (row extras such as NEW)
    public static bool Small(Rect r, string text) => OptionButton(r, text, false, false);

    // A word that switches on and off (underlined while on, dim while off); true when clicked
    public static bool Switch(Rect r, string text, bool on) => OptionButton(r, text, on, !on);

    public static float SmallWidth(string text) => HudDraw.TextWidth(option, text) + 20f;

    public static GUIStyle ValueStyle { get { Styles(); return value; } }
    public static GUIStyle LabelStyle { get { Styles(); return label; } }

    static bool OptionButton(Rect r, string text, bool on, bool off) {
        bool hover = r.Contains(Event.current.mousePosition);
        Color c = option.normal.textColor;
        option.normal.textColor = hover || on ? Faceplate.Br6 : off ? Faceplate.Tw5 : Faceplate.Tw7;
        GUI.Label(r, text, option);
        option.normal.textColor = c;
        if (on)
            HudDraw.Fill(new Rect(r.x + 6f, r.yMax - 5f, r.width - 12f, 2f), Faceplate.Jade);
        return GUI.Button(r, "", invisible);
    }

    // ---------------------------------------------------------------- textures and styles

    // A small cog, drawn tinted (the city run's generation settings)
    public static Texture2D Gear {
        get {
            if (gear != null) return gear;
            const int size = 48;
            gear = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    float dx = x - c, dy = y - c, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                    float tooth = Mathf.Repeat(a / (Mathf.PI * 2f) * 8f, 1f);
                    float outer = tooth < 0.5f ? 22f : 17f;
                    gear.SetPixel(x, y, r < outer && r > 7.5f ? Color.white : new Color(1f, 1f, 1f, 0f));
                }
            }
            gear.Apply();
            return gear;
        }
    }

    static void Styles() {
        if (heading != null)
            return;
        heading = Faceplate.Label(58, Faceplate.Br6);
        word = Faceplate.Label(21, Faceplate.Tw7, TextAnchor.MiddleCenter);
        option = Faceplate.Label(16, Faceplate.Tw7, TextAnchor.MiddleCenter);
        label = Faceplate.Label(16, Faceplate.Tw6);
        value = Faceplate.Readout(18, Faceplate.Br6, TextAnchor.MiddleCenter);
        section = Faceplate.Readout(15, Faceplate.Tw6);
        invisible = new GUIStyle();
        sliderThumb = new GUIStyle { fixedWidth = 14f, fixedHeight = RowHeight };
    }
}
