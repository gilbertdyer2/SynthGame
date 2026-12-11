using System.Collections.Generic;
using UnityEngine;

// A small pixel canvas the intro cutscene's stills are painted on in code: one tone ramp of six
// steps (dark to pale) plus three accents (the warm of a lit window, the rose of an instrument's
// eyes, the jade of the synth), filled shapes, a dithered wash, a glow and a vignette. y runs down.
public class CutsceneCanvas
{
    public const int Width = 480, Height = 270;

    public static readonly Color32[] Ramp = {
        new Color32(20, 14, 26, 255), new Color32(48, 32, 48, 255), new Color32(92, 62, 72, 255),
        new Color32(150, 108, 98, 255), new Color32(206, 170, 134, 255), new Color32(238, 216, 176, 255),
    };
    public static readonly Color32 Warm = new Color32(255, 207, 117, 255), Rose = new Color32(226, 80, 76, 255), Jade = new Color32(143, 237, 199, 255);
    static readonly int[] Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

    public readonly Color32[] px = new Color32[Width * Height];

    public static Color32 C(int i) => Ramp[Mathf.Clamp(i, 0, Ramp.Length - 1)];
    public static float Hash(float a, float b) { float n = Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.5453f; return n - Mathf.Floor(n); }

    void Put(int x, int y, Color32 c, float a = 1f) {
        if (x < 0 || y < 0 || x >= Width || y >= Height) return;
        int i = y * Width + x;
        px[i] = a >= 1f ? c : Color32.Lerp(px[i], c, a);
    }

    public void Rect(float x, float y, float w, float h, Color32 c, float a = 1f) {
        int x0 = Mathf.RoundToInt(x), y0 = Mathf.RoundToInt(y), x1 = x0 + Mathf.Max(1, Mathf.RoundToInt(w)), y1 = y0 + Mathf.Max(1, Mathf.RoundToInt(h));
        for (int j = Mathf.Max(0, y0); j < Mathf.Min(Height, y1); j++)
            for (int i = Mathf.Max(0, x0); i < Mathf.Min(Width, x1); i++) Put(i, j, c, a);
    }

    // A disc; `upper` keeps only the half above its centre (a dome, an arch)
    public void Disc(float cx, float cy, float r, Color32 c, bool upper = false) {
        for (int j = Mathf.FloorToInt(cy - r); j <= (upper ? Mathf.FloorToInt(cy) : Mathf.CeilToInt(cy + r)); j++)
            for (int i = Mathf.FloorToInt(cx - r); i <= Mathf.CeilToInt(cx + r); i++)
                if ((i - cx) * (i - cx) + (j - cy) * (j - cy) <= r * r) Put(i, j, c);
    }

    public void Line(float x0, float y0, float x1, float y1, float width, Color32 c) {
        float len = Mathf.Max(1f, Vector2.Distance(new Vector2(x0, y0), new Vector2(x1, y1)));
        for (float t = 0f; t <= len; t += 0.5f) {
            float x = Mathf.Lerp(x0, x1, t / len), y = Mathf.Lerp(y0, y1, t / len);
            if (width <= 1.2f) Put(Mathf.RoundToInt(x), Mathf.RoundToInt(y), c);
            else Disc(x, y, width * 0.5f, c);
        }
    }

    public void EllipseLine(float cx, float cy, float rx, float ry, float width, Color32 c) {
        for (float a = 0f; a < Mathf.PI * 2f; a += 0.05f) Disc(cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry, width * 0.5f, c);
    }

    // A filled polygon (even-odd scanlines)
    public void PolyAlpha(Color32 c, float a, params float[] xy) {
        int n = xy.Length / 2;
        float minY = float.MaxValue, maxY = float.MinValue;
        for (int k = 0; k < n; k++) { minY = Mathf.Min(minY, xy[k * 2 + 1]); maxY = Mathf.Max(maxY, xy[k * 2 + 1]); }
        var xs = new List<float>();
        for (int j = Mathf.Max(0, Mathf.CeilToInt(minY)); j <= Mathf.Min(Height - 1, Mathf.FloorToInt(maxY)); j++) {
            xs.Clear();
            for (int k = 0; k < n; k++) {
                float ax = xy[k * 2], ay = xy[k * 2 + 1], bx = xy[(k + 1) % n * 2], by = xy[(k + 1) % n * 2 + 1];
                if ((ay <= j && by > j) || (by <= j && ay > j)) xs.Add(ax + (j - ay) / (by - ay) * (bx - ax));
            }
            xs.Sort();
            for (int k = 0; k + 1 < xs.Count; k += 2)
                for (int i = Mathf.Max(0, Mathf.RoundToInt(xs[k])); i < Mathf.Min(Width, Mathf.RoundToInt(xs[k + 1])); i++) Put(i, j, c, a);
        }
    }

    public void Poly(Color32 c, params float[] xy) => PolyAlpha(c, 1f, xy);

    // A rectangle turned about its centre
    public void Turned(float cx, float cy, float w, float h, float angle, Color32 c, float ox = 0f, float oy = 0f) {
        float cs = Mathf.Cos(angle), sn = Mathf.Sin(angle);
        var p = new float[8];
        float[] xs = { ox - w / 2f, ox + w / 2f, ox + w / 2f, ox - w / 2f }, ys = { oy - h / 2f, oy - h / 2f, oy + h / 2f, oy + h / 2f };
        for (int k = 0; k < 4; k++) { p[k * 2] = cx + xs[k] * cs - ys[k] * sn; p[k * 2 + 1] = cy + xs[k] * sn + ys[k] * cs; }
        Poly(c, p);
    }

    // A dithered wash from one tone to another, top to bottom
    public void Wash(float from, float to, int y0 = 0, int y1 = Height) {
        for (int y = Mathf.Max(0, y0); y < Mathf.Min(Height, y1); y++)
            for (int x = 0; x < Width; x++) {
                float v = from + (to - from) * (y - y0) / (float)(y1 - y0);
                px[y * Width + x] = C(Mathf.FloorToInt(v + (Bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f));
            }
    }

    public void Glow(float cx, float cy, float r, float strength) {
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++) {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                if (d < r) Put(x, y, Warm, strength * (1f - d / r));
            }
    }

    public void Vignette(float strength = 0.8f) {
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++) {
                float d = Mathf.Sqrt((x - Width / 2f) * (x - Width / 2f) + (y - Height / 2f) * (y - Height / 2f));
                Put(x, y, Ramp[0], strength * Mathf.Clamp01((d - 90f) / 200f));
            }
    }

    public void Tint(Color32 c, float a, int y0 = 0) {
        for (int y = y0; y < Height; y++) for (int x = 0; x < Width; x++) Put(x, y, c, a);
    }

    public Texture2D ToTexture() {
        var t = new Texture2D(Width, Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        var flipped = new Color32[px.Length];
        for (int y = 0; y < Height; y++) System.Array.Copy(px, y * Width, flipped, (Height - 1 - y) * Width, Width);
        t.SetPixels32(flipped);
        t.Apply();
        return t;
    }
}
