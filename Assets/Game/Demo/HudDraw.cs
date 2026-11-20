using UnityEngine;

// Small IMGUI drawing helpers shared by the demo HUDs (lines, fills, arcs, wrapped text)
public static class HudDraw
{
    static readonly GUIContent TempContent = new GUIContent();

    public static void Fill(Rect rect, Color color) {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    public static void Outline(Rect rect, Color color, float thickness = 1f) {
        Fill(new Rect(rect.x, rect.y, rect.width, thickness), color);
        Fill(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
        Fill(new Rect(rect.x, rect.y, thickness, rect.height), color);
        Fill(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
    }

    public static void Line(Vector2 from, Vector2 to, Color color, float thickness) {
        Vector2 delta = to - from;
        float length = delta.magnitude;
        if (length < 0.01f)
            return;
        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

        Matrix4x4 matrix = GUI.matrix;
        Color previous = GUI.color;
        GUI.color = color;
        // Rotate about the line's start in the (already scaled) GUI space
        Vector3 pivot = from;
        GUI.matrix = matrix * Matrix4x4.TRS(pivot, Quaternion.Euler(0f, 0f, angle), Vector3.one)
                            * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
        GUI.DrawTexture(new Rect(from.x, from.y - thickness * 0.5f, length, thickness), Texture2D.whiteTexture);
        GUI.matrix = matrix;
        GUI.color = previous;
    }

    // Arc between two fractions of a knob's sweep (0 = 7 o'clock, 1 = 5 o'clock)
    public static void KnobArc(Vector2 center, float radius, float from, float to, Color color, float thickness) {
        if (to < from)
            (from, to) = (to, from);
        int segments = Mathf.Max(1, Mathf.CeilToInt((to - from) * 24f));
        Vector2 previous = KnobPoint(center, radius, from);
        for (int i = 1; i <= segments; i++) {
            Vector2 next = KnobPoint(center, radius, Mathf.Lerp(from, to, i / (float)segments));
            Line(previous, next, color, thickness);
            previous = next;
        }
    }

    // Point on a knob's 270° sweep, GUI space (y down)
    public static Vector2 KnobPoint(Vector2 center, float radius, float fraction) {
        float degrees = 225f - 270f * Mathf.Clamp01(fraction);
        float r = degrees * Mathf.Deg2Rad;
        return center + new Vector2(Mathf.Cos(r), -Mathf.Sin(r)) * radius;
    }

    public static float TextHeight(GUIStyle style, string text, float width) {
        TempContent.text = text;
        return style.CalcHeight(TempContent, width);
    }

    public static float TextWidth(GUIStyle style, string text) {
        TempContent.text = text;
        return style.CalcSize(TempContent).x;
    }

    // Draws a wrapped label at its natural height; returns the y below it
    public static float Text(float x, float y, float width, string text, GUIStyle style) {
        float h = TextHeight(style, text, width);
        GUI.Label(new Rect(x, y, width, h), text, style);
        return y + h;
    }
}
