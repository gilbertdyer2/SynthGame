using System.Collections.Generic;
using UnityEngine;

// The settings page, opened from the title screen and from the pause menu (MenuDraw look):
// music, synth and ambience volume, depth lean, fullscreen or windowed, resolution. GameSettings keeps the
// volumes and the lean; Unity keeps the display mode and resolution itself.
public static class SettingsScreen
{
    static readonly string[] DisplayNames = { "FULLSCREEN", "WINDOWED" };
    static List<Vector2Int> sizes;

    // Draws the panel and the bar; returns true when BACK is clicked
    public static bool Draw(Vector2 size) {
        MenuDraw.Heading("SETTINGS");
        Rect area = MenuDraw.Panel(new Rect(MenuDraw.Margin, MenuDraw.PanelTop, 775f, 448f));
        float y = area.y;

        MenuDraw.Section(ref y, area, "AUDIO");
        GameSettings.MusicVolume = MenuDraw.Slider01(MenuDraw.Row(ref y, area), "MUSIC", GameSettings.MusicVolume);
        GameSettings.SynthVolume = MenuDraw.Slider01(MenuDraw.Row(ref y, area), "SYNTH", GameSettings.SynthVolume);
        GameSettings.AmbienceVolume = MenuDraw.Slider01(MenuDraw.Row(ref y, area), "AMBIENCE", GameSettings.AmbienceVolume);

        y += 8f;
        MenuDraw.Section(ref y, area, "VIEW");
        string[] depths = System.Array.ConvertAll(GameSettings.DepthNames, n => n.ToUpperInvariant());
        GameSettings.Depth = (GameSettings.DepthLevel)MenuDraw.Options(ref y, area, "DEPTH LEAN", depths, (int)GameSettings.Depth);

        bool windowed = Screen.fullScreenMode == FullScreenMode.Windowed;
        int display = MenuDraw.Options(ref y, area, "DISPLAY", DisplayNames, windowed ? 1 : 0);
        if (display != (windowed ? 1 : 0))
            Screen.fullScreenMode = display == 1 ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;

        List<Vector2Int> list = Sizes();
        var current = new Vector2Int(Screen.width, Screen.height);
        int step = MenuDraw.Stepper(MenuDraw.Row(ref y, area), "RESOLUTION", current.x + " × " + current.y);
        if (step != 0 && list.Count > 0) {
            int i = list.IndexOf(current);
            if (i < 0) i = Nearest(list, current);
            else i = Mathf.Clamp(i + step, 0, list.Count - 1);
            Screen.SetResolution(list[i].x, list[i].y, Screen.fullScreenMode);
        }

        return MenuDraw.Bar(size, new[] { MenuDraw.Item.Word("BACK") }) == 0;
    }

    // The screen sizes the display offers, smallest first, without refresh-rate duplicates
    static List<Vector2Int> Sizes() {
        if (sizes != null)
            return sizes;
        sizes = new List<Vector2Int>();
        foreach (Resolution r in Screen.resolutions) {
            var s = new Vector2Int(r.width, r.height);
            if (!sizes.Contains(s))
                sizes.Add(s);
        }
        sizes.Sort((a, b) => (a.x * a.y).CompareTo(b.x * b.y));
        return sizes;
    }

    static int Nearest(List<Vector2Int> list, Vector2Int size) {
        int best = 0;
        for (int i = 1; i < list.Count; i++) {
            if (Mathf.Abs(list[i].x - size.x) < Mathf.Abs(list[best].x - size.x))
                best = i;
        }
        return best;
    }
}
