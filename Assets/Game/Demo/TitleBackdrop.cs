using UnityEngine;

// The title screen's moving backdrop, built on one still of the camp lookout
// (Resources/SynthGame/Menu/TitleBackdrop.bytes):
// - the still is baked once, darker and a little desaturated, into a copy blown up by whole pixels
//   and drawn bilinear, so it can drift smoothly without its pixels crawling
// - a slow pan back and forth, a little zoomed in
// - cloud shadows crossing the valley, the tent's warm glow flickering, motes drifting up
// - shade behind the heading and the bar
// Everything runs on unscaled time (the title screen freezes the game).
public static class TitleBackdrop
{
    const int SourceW = 960, SourceH = 540;
    const float Zoom = 1.1f, Darken = 0.72f, Desaturate = 0.15f;
    // Where the tent glows in the still, in source pixels (y down)
    static readonly Vector2 Tent = new Vector2(522f, 476f);
    const int MoteCount = 40;

    static Texture2D image, soft, fade;
    static int imageScale;
    static bool missing;
    static Vector3[] motes;   // x, y in source pixels, z = phase

    public static void Draw(Vector2 size) {
        HudDraw.Fill(new Rect(0f, 0f, size.x, size.y), Faceplate.Tw0);
        if (!Ensure())
            return;
        float t = Time.unscaledTime;

        // The window of the still in view: cropped to fill, zoomed, panning slowly
        float s = Mathf.Max(size.x / SourceW, size.y / SourceH) * Zoom;
        float viewW = size.x / s, viewH = size.y / s;
        float spareX = (SourceW - viewW) * 0.5f, spareY = (SourceH - viewH) * 0.5f;
        float cx = SourceW * 0.5f + spareX * 0.9f * Mathf.Sin(t * Mathf.PI * 2f / 75f);
        float cy = SourceH * 0.5f + spareY * 0.8f * Mathf.Sin(t * Mathf.PI * 2f / 110f + 1.3f);
        var origin = new Vector2(cx - viewW * 0.5f, cy - viewH * 0.5f);
        Rect ToScreen(float x, float y, float w, float h) => new Rect((x - origin.x) * s, (y - origin.y) * s, w * s, h * s);

        GUI.DrawTextureWithTexCoords(new Rect(0f, 0f, size.x, size.y), image,
            new Rect(origin.x / SourceW, 1f - (origin.y + viewH) / SourceH, viewW / SourceW, viewH / SourceH));

        // Cloud shadows drifting across, wrapping round
        for (int i = 0; i < 3; i++) {
            float w = 300f + 90f * i, h = 120f + 30f * i;
            float x = Mathf.Repeat(t * (5f + 1.5f * i) + i * 410f, SourceW + w) - w;
            float y = 60f + 150f * i + 18f * Mathf.Sin(t * 0.05f + i);
            Tint(ToScreen(x, y, w, h), soft, Faceplate.Tw0, 0.2f);
        }

        // The tent's glow, flickering like the fire inside
        float flicker = 0.13f + 0.05f * Mathf.Sin(t * 7.3f) + 0.03f * Mathf.Sin(t * 13.1f + 1f) + 0.02f * Mathf.Sin(t * 23.7f);
        Tint(ToScreen(Tent.x - 70f, Tent.y - 60f, 140f, 120f), soft, Faceplate.Pe1, flicker);
        Tint(ToScreen(Tent.x - 30f, Tent.y - 24f, 60f, 48f), soft, Faceplate.Pe2, flicker * 1.2f);

        // Motes: dust and a few warm sparks, drifting up and sideways, twinkling
        for (int i = 0; i < motes.Length; i++) {
            Vector3 m = motes[i];
            float x = Mathf.Repeat(m.x + t * (2f + (i % 5)) + 6f * Mathf.Sin(t * 0.4f + m.z), SourceW);
            float y = Mathf.Repeat(m.y - t * (3f + (i % 3) * 1.5f), SourceH);
            float alpha = 0.25f + 0.45f * Mathf.Max(0f, Mathf.Sin(t * (0.8f + (i % 4) * 0.3f) + m.z));
            float px = i % 6 == 0 ? 2f : 1f;
            Color c = i % 6 == 0 ? Faceplate.Pe2 : i % 2 == 0 ? Faceplate.Le4 : Faceplate.Tw7;
            HudDraw.Fill(ToScreen(Mathf.Floor(x), Mathf.Floor(y), px, px), new Color(c.r, c.g, c.b, alpha));
        }

        // Shade behind the heading and over the bar's edge
        Tint(new Rect(0f, 0f, size.x, 300f), fade, Faceplate.Tw0, 0.6f);
        GUI.color = new Color(Faceplate.Tw0.r, Faceplate.Tw0.g, Faceplate.Tw0.b, 0.55f);
        GUI.DrawTextureWithTexCoords(new Rect(0f, size.y - 260f, size.x, 260f), fade, new Rect(0f, 1f, 1f, -1f));
        GUI.color = Color.white;
    }

    static void Tint(Rect rect, Texture texture, Color color, float alpha) {
        GUI.color = new Color(color.r, color.g, color.b, alpha);
        GUI.DrawTexture(rect, texture);
        GUI.color = Color.white;
    }

    static bool Ensure() {
        if (missing)
            return false;
        int wanted = Mathf.Clamp(Mathf.CeilToInt(Screen.height / (float)SourceH), 2, 4);
        if (image != null && imageScale == wanted)
            return true;
        var bytes = Resources.Load<TextAsset>("SynthGame/Menu/TitleBackdrop");
        if (bytes == null) {
            missing = true;
            return false;
        }
        var still = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        still.LoadImage(bytes.bytes);
        Color32[] src = still.GetPixels32();
        int w = still.width, h = still.height;
        Object.Destroy(still);

        // Graded and blown up by whole pixels
        if (image != null) Object.Destroy(image);
        imageScale = wanted;
        int f = wanted;
        var dst = new Color32[w * f * h * f];
        for (int y = 0; y < h; y++) {
            for (int x = 0; x < w; x++) {
                Color32 c = src[y * w + x];
                float lum = (c.r * 0.299f + c.g * 0.587f + c.b * 0.114f);
                var g = new Color32(
                    (byte)Mathf.Clamp(Mathf.Lerp(c.r, lum, Desaturate) * Darken, 0f, 255f),
                    (byte)Mathf.Clamp(Mathf.Lerp(c.g, lum, Desaturate) * Darken, 0f, 255f),
                    (byte)Mathf.Clamp(Mathf.Lerp(c.b, lum, Desaturate) * Darken, 0f, 255f), 255);
                for (int dy = 0; dy < f; dy++) {
                    int row = (y * f + dy) * w * f + x * f;
                    for (int dx = 0; dx < f; dx++)
                        dst[row + dx] = g;
                }
            }
        }
        image = new Texture2D(w * f, h * f, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        image.SetPixels32(dst);
        image.Apply(false, true);

        soft ??= Radial();
        fade ??= Ramp();
        if (motes == null) {
            var random = new System.Random(7);
            motes = new Vector3[MoteCount];
            for (int i = 0; i < MoteCount; i++)
                motes[i] = new Vector3((float)random.NextDouble() * SourceW, (float)random.NextDouble() * SourceH, (float)random.NextDouble() * 6.28f);
        }
        return true;
    }

    // A soft round blob, white with alpha falling off to the edge
    static Texture2D Radial() {
        const int n = 64;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        float c = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++) {
            for (int x = 0; x < n; x++) {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float a = Mathf.Clamp01(1f - d);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
            }
        }
        t.Apply(false, true);
        return t;
    }

    // Opaque at the top edge, fading out downwards (flipped for the bottom)
    static Texture2D Ramp() {
        const int n = 64;
        var t = new Texture2D(1, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < n; y++) {
            float a = y / (n - 1f);   // texture row 0 is the bottom
            t.SetPixel(0, y, new Color(1f, 1f, 1f, a * a));
        }
        t.Apply(false, true);
        return t;
    }
}
