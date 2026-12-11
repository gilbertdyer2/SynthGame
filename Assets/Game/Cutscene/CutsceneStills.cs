using System;
using UnityEngine;
using K = CutsceneCanvas;

// The intro cutscene's thirteen stills, painted in code as rough eye-level silhouette
// compositions in one tone (CutsceneCanvas). They are placeholders for drawn art: each still is a
// list of states (the same picture with something changed, shown with a quick re-fade), in order:
// the city alive (the city lit, a street of players, the amphitheater full), the leaving (the seats
// emptying, people hurrying out over the viaduct, an instrument dropped in the street), the grief
// (the instrument changed, the instruments gathering, the city dark but for one window), and the
// player (the synth against the wall at home, picking it up again, travelling, and what he sees
// where the game begins: the meadow, the old door, the music box in the grass).
public static class CutsceneStills
{
    public class Still
    {
        public string name;
        public Action<K>[] states;
    }

    static Still S(string name, params Action<K>[] states) => new Still { name = name, states = states };

    public static Still[] All() => new[] {
        S("The city, lit", City(0, true), City(1, true)),
        S("A street of players", Players(0), Players(1)),
        S("The amphitheater, full", c => { Amphi(c, 1f, true); c.Vignette(); }),
        S("The seats emptying", c => { Amphi(c, .5f, false); c.Vignette(); }, c => { Amphi(c, .15f, false); c.Vignette(); }, c => { Amphi(c, 0f, false); c.Vignette(); }),
        S("Leaving over the viaduct", Leaving(0), Leaving(1)),
        S("An instrument dropped", c => {
            Street(c, true, 0f); Person(c, 226, 150, 1.4f, K.C(1), 1, "run", 0); Person(c, 250, 147, 1.1f, K.C(1), 1, "run", 1);
            Case(c, 250, 236, 4); Cornet(c, 150, 238, 3.4f, false, false, 0f); Sheets(c, 60, 214, 14, 210, 250, 16, 330, 198, 10, 398, 246, 15, 120, 190, 8); c.Vignette();
        }, c => { Street(c, false, 0f); Case(c, 250, 236, 4); Cornet(c, 150, 238, 3.4f, false, false, 0f); Sheets(c, 60, 214, 14, 398, 246, 15); c.Tint(K.C(0), .35f); c.Vignette(); }),
        S("The instrument, changed", c => { Street(c, false, 0f); Case(c, 250, 236, 4); Cornet(c, 170, 238, 3.4f, false, false, -.5f); c.Vignette(); },
            c => { Street(c, false, 0f); Case(c, 250, 236, 4); Cornet(c, 170, 240, 3.4f, true, true, 0f); c.Vignette(); }),
        S("They gather", c => {
            Street(c, false, 0f);
            for (int i = 0; i < 9; i++) { float u = K.Hash(i, 13), d = i % 2 == 1 ? 1 : -1; Cornet(c, 240 + d * (16 + u * 170), 152 + u * 100, .5f + u * 1.6f, true, true, 0f); }
            c.Rect(232, 104, 5, 44, K.C(0)); c.Rect(233, 108, 2, 2, K.Rose);
            c.Disc(300, 128, 14, K.C(0)); c.Rect(292, 130, 16, 22, K.C(0)); c.Rect(297, 136, 2, 2, K.Rose); c.Rect(302, 136, 2, 2, K.Rose);
            c.Vignette();
        }),
        S("The city, dark", City(0, false)),
        S("The synth at home", c => { Room(c); Synth(c, 250, 160, -1.2f, false); c.Vignette(); }),
        S("He picks it up again", c => { Room(c); Synth(c, 250, 160, -1.2f, false); Figure(c, 190, 232, 7, 1, 0); c.Vignette(); }, c => { Room(c); Figure(c, 210, 232, 7, 1, 2); c.Vignette(); }),
        S("Travelling", Travel(0), Travel(1), Travel(2)),
        S("What he sees", Meadow(false), Meadow(true)),
    };

    // ---------------------------------------------------------------- scenes

    static Action<K> City(int k, bool lit) => c => {
        if (lit) c.Wash(2, 5); else c.Wash(0, 2);
        Hills(c, 150, 30, K.C(lit ? 3 : 1), 1);
        Mound(c, 250, 200, 300, 130, K.C(lit ? 1 : 0), lit ? .5f : 0f, 3 + k, !lit);
        if (lit) c.Rect(140 + k * 60, 176, 6, 2, K.Warm);
        Hills(c, 232, 26, K.C(0), 4);
        if (lit) c.Glow(250, 150, 200, .25f);
        c.Vignette();
    };

    static Action<K> Players(int k) => c => {
        Street(c, true, .5f);
        for (int i = 0; i < 14; i++) {
            float u = K.Hash(i, 3), s = 1 + u * 2.6f; int d = i % 2 == 1 ? 1 : -1;
            Person(c, 240 + d * (20 + u * 170), 150 + u * 100 - (k == 1 && i % 2 == 0 ? s : 0), s, K.C(0), -d, (i + k) % 3 != 0 ? "play" : "stand", i + k);
        }
        c.Glow(240, 130, 180, .3f);
        c.Vignette();
    };

    static Action<K> Leaving(int k) => c => {
        c.Wash(3, 5);
        Hills(c, 210, 30, K.C(3), 2);
        Mound(c, 70, 190, 220, 120, K.C(2), 0f, 5, false);
        c.Rect(0, 150, K.Width, 7, K.C(1));
        for (int x = 20; x < K.Width; x += 46) {
            c.Rect(x, 157, 7, 113, K.C(1));
            for (float a = Mathf.PI; a < Mathf.PI * 2f; a += .04f) c.Disc(x + 26.5f + Mathf.Cos(a) * 20f, 178 + Mathf.Sin(a) * 20f, 1.5f, K.C(1));
        }
        int n = k == 1 ? 5 : 15;
        for (int i = 0; i < n; i++) Person(c, (k == 1 ? 300 : 110) + i * (k == 1 ? 34 : 24) + K.Hash(i, 8) * 8, 150, 1.5f, K.C(0), 1, "run", i);
        if (k == 1) Sheets(c, 120, 143, 6, 190, 144, 6);
        Hills(c, 262, 20, K.C(0), 6);
        c.Vignette();
    };

    static Action<K> Travel(int k) => c => {
        c.Wash(1 + k, 4 + (k > 0 ? 1 : 0));
        Hills(c, 170, 34, K.C(2), 7 + k);
        Mound(c, 380 - k * 30, 196, 90 + k * 60, 40 + k * 26, K.C(1), 0f, 3, true);
        Hills(c, 226, 22, K.C(0), 9 + k);
        Figure(c, 120 + k * 60, 205, 2.2f, 1, 2);
        c.Vignette();
    };

    // Through his eyes, the hood framing the view; `lifted` is the tone warming toward the game's colours
    static Action<K> Meadow(bool lifted) => c => {
        c.Wash(lifted ? 4 : 2, 5);
        Hills(c, 140, 26, K.C(3), 1);
        Mound(c, 330, 150, 180, 84, K.C(lifted ? 2 : 1), 0f, 3, true);
        // the old wall and its stone door
        c.Rect(0, 150, 190, 34, K.C(2));
        for (int x = 0; x < 190; x += 12) c.Rect(x, 146 - K.Hash(x, 4) * 8, 11, 12, K.C(2));
        c.Rect(96, 156, 22, 28, K.C(0)); c.Rect(99, 159, 16, 25, K.C(3));
        c.Wash(3, 2, 184, K.Height);
        for (int i = 0; i < 260; i++) { float y = 186 + K.Hash(i, 1) * 84, x = K.Hash(i, 2) * K.Width; c.Rect(x, y, 1, 2 + (y - 180) / 22f, K.C(K.Hash(i, 3) < .5f ? 1 : 4)); }
        // the music box, lying in the grass ahead
        c.Rect(268, 206, 12, 6, K.C(4)); c.Rect(266, 211, 16, 2, K.C(1)); c.Rect(280, 207, 5, 2, K.C(5)); c.Rect(271, 207, 2, 2, K.C(0)); c.Rect(275, 207, 2, 2, K.C(0));
        if (lifted) c.Tint(new Color32(96, 150, 96, 255), .28f, 184);
        // the hood round the view, the synth's keys at the bottom of it
        var top = new System.Collections.Generic.List<float> { 0, 0, K.Width, 0, K.Width, 60 };
        for (int i = 20; i >= 0; i--) { float t = i / 20f; top.Add(t * K.Width); top.Add(60 - 4 * 47 * t * (1 - t)); }
        c.Poly(K.C(0), top.ToArray());
        foreach (int side in new[] { 0, 1 }) {
            var edge = new System.Collections.Generic.List<float> { side * K.Width, 0 };
            for (int i = 0; i <= 20; i++) { float t = i / 20f, bulge = 2 * 40 * t * (1 - t); edge.Add(side == 0 ? bulge : K.Width - bulge); edge.Add(t * K.Height); }
            c.Poly(K.C(0), edge.ToArray());
        }
        c.Rect(150, 258, 180, 12, K.C(3)); c.Rect(156, 261, 168, 4, K.Jade);
        if (!lifted) c.Vignette();
    };

    // ---------------------------------------------------------------- pieces

    static void Hills(K c, float y, float amp, Color32 col, float seed) {
        for (int x = 0; x < K.Width; x++) {
            float h = y - amp * (.5f + .5f * Mathf.Sin(x * .013f + seed)) * (.6f + .4f * Mathf.Sin(x * .031f + seed * 2)) - 2 * K.Hash(Mathf.Floor(x / 5f), seed);
            c.Rect(x, h, 1, K.Height - h, col);
        }
    }

    // The city from the ground: a stepped mound of buildings with the shell on top. `one` keeps
    // the single lit window near the summit.
    static void Mound(K c, float cx, float bottom, float w, float h, Color32 col, float lit, int seed, bool one) {
        const int tiers = 8;
        for (int t = 0; t < tiers; t++) {
            float tw = w * Mathf.Pow(1 - t / (float)tiers, .85f), y = bottom - h * t / tiers, x = cx - tw / 2;
            while (x < cx + tw / 2) {
                float bw = 4 + K.Hash(x, seed + t) * w * .05f, bh = h / tiers + K.Hash(x, seed + t + 5) * h * .12f;
                c.Rect(x, y - bh, Mathf.Ceil(bw), Mathf.Ceil(bh + h / tiers), col);
                if (lit > 0f) for (int k = 0; k < 3; k++) if (K.Hash(x + k, seed + 9) < lit) c.Rect(x + 1 + K.Hash(x, k) * (bw - 2), y - bh + 2 + K.Hash(y, k) * (bh - 2), 1, 1, K.Warm);
                x += bw;
            }
        }
        c.Disc(cx, bottom - h, w * .045f, col, true);
        if (one) c.Rect(cx + w * .03f, bottom - h * .9f, 1, 1, K.Warm);
    }

    // A person in profile
    static void Person(K c, float x, float y, float s, Color32 col, int dir, string pose, int k) {
        float lean = pose == "run" ? 2 * s * dir : 0, stride = pose == "run" ? 3 * s : pose == "walk" ? 2 * s : s * .6f, sw = k % 2 == 1 ? stride : -stride;
        float lw = Mathf.Max(1f, 1.2f * s);
        c.Disc(x + lean, y - 11 * s, 1.8f * s, col);
        c.Rect(x - 1.5f * s + lean * .5f, y - 9.5f * s, 3 * s, 5.5f * s, col);
        c.Line(x, y - 4.5f * s, x + sw, y, lw, col); c.Line(x, y - 4.5f * s, x - sw, y, lw, col);
        if (pose == "play") {
            c.Line(x, y - 8 * s, x + 4 * s * dir, y - 9 * s, lw, col);
            c.Rect(x + (dir > 0 ? 3 : -8) * s, y - 10 * s, 5 * s, 1.4f * s, K.C(5)); c.Rect(x + (dir > 0 ? 7 : -9) * s, y - 11 * s, 2 * s, 3.4f * s, K.C(5));
        } else {
            c.Line(x + lean * .5f, y - 8.5f * s, x + lean * .5f - sw * .8f, y - 5 * s, lw, col);
        }
        if (pose == "run") c.Rect(x - 3 * s * dir - (dir > 0 ? 0 : 3 * s), y - 9 * s, 3 * s, 3 * s, col);
    }

    // The hooded figure: a bell of cloth and a bowed hood. side 0 = from behind, 1 / -1 = profile;
    // synth 0 = none, 1 = carried dark, 2 = carried, its key strip lit
    static void Figure(K c, float x, float y, float s, int side, int synth) {
        Color32 col = K.C(0);
        c.Poly(col, x - 5 * s, y, x - 4.2f * s, y - 7 * s, x - 2.5f * s, y - 12 * s, x + 2.5f * s, y - 12 * s, x + 4.2f * s, y - 7 * s, x + 5 * s, y);
        c.Disc(x + side * s, y - 12.5f * s, 3.6f * s, col, true); c.Rect(x - 3.6f * s + side * s, y - 12.6f * s, 7.2f * s, 2.6f * s, col);
        if (side != 0) c.Rect(x + (side > 0 ? 1.2f : -3.4f) * s, y - 13.2f * s, 2.2f * s, 2.6f * s, K.C(1));
        if (synth > 0) {
            float sx = x + side * 1.5f * s, a = side != 0 ? 0f : -.5f;
            c.Turned(sx, y - 6.5f * s, 12 * s, 2.4f * s, a, K.C(3)); c.Turned(sx, y - 6.5f * s, 10.8f * s, .8f * s, a, synth == 2 ? K.Jade : K.C(4));
        }
    }

    // A cornet, large: lying where it fell (turned by `angle`), or up on its two bells
    static void Cornet(K c, float x, float y, float s, bool up, bool eyes, float angle) {
        if (!up) {
            float cs = Mathf.Cos(angle), sn = Mathf.Sin(angle);
            Vector2 P(float px, float py) => new Vector2(x + px * s * cs - py * s * sn, y + px * s * sn + py * s * cs);
            Vector2 a = P(-14, -3), b = P(8, -3);
            c.Line(a.x, a.y, b.x, b.y, 2.4f * s, K.C(4));
            for (float t = 0; t < 6.3f; t += .08f) { Vector2 e = P(-2 + Mathf.Cos(t) * 6, -5 + Mathf.Sin(t) * 3); c.Disc(e.x, e.y, 1.2f * s, K.C(4)); }
            Vector2 p0 = P(7, -4.6f), p1 = P(17, -9), p2 = P(17, 1), p3 = P(7, -1.6f);
            c.Poly(K.C(5), p0.x, p0.y, p1.x, p1.y, p2.x, p2.y, p3.x, p3.y);
            for (int v = 0; v < 3; v++) { Vector2 q = P(-5 + v * 3 + .8f, -7); c.Turned(q.x, q.y, 1.6f * s, 4 * s, angle, K.C(3)); }
            return;
        }
        foreach (int d in new[] { -1, 1 }) {
            for (float t = 0; t <= 1f; t += .04f) {
                float u = 1 - t, qx = u * u * (x + d * 2 * s) + 2 * u * t * (x + d * 8 * s) + t * t * (x + d * 7 * s), qy = u * u * (y - 16 * s) + 2 * u * t * (y - 15 * s) + t * t * (y - 4 * s);
                c.Disc(qx, qy, 1.2f * s, K.C(4));
            }
            c.Poly(K.C(5), x + d * 5.6f * s, y - 5 * s, x + d * 8.4f * s, y - 5 * s, x + d * 11 * s, y, x + d * 3 * s, y);
        }
        c.Rect(x - 4 * s, y - 15 * s, 8 * s, 6 * s, K.C(3));
        for (int v = -1; v <= 1; v++) c.Rect(x + v * 2.6f * s - .8f * s, y - 18 * s, 1.6f * s, 3 * s, K.C(4));
        if (eyes) { c.Rect(x - 2.6f * s, y - 13 * s, 1.6f * s, 1.6f * s, K.Rose); c.Rect(x + 1 * s, y - 13 * s, 1.6f * s, 1.6f * s, K.Rose); }
    }

    static void Case(K c, float x, float y, float s) {
        c.Rect(x, y - 4 * s, 26 * s, 4 * s, K.C(1));
        c.Poly(K.C(2), x, y - 4 * s, x + 3 * s, y - 14 * s, x + 29 * s, y - 14 * s, x + 26 * s, y - 4 * s);
        c.Rect(x + 2 * s, y - 3 * s, 22 * s, 1.5f * s, K.C(3));
    }

    static void Sheets(K c, params float[] xyw) {
        for (int k = 0; k + 2 < xyw.Length; k += 3) {
            float x = xyw[k], y = xyw[k + 1], w = xyw[k + 2];
            c.Poly(K.C(5), x, y, x + w, y - 1, x + w + 3, y + 4, x + 2, y + 5);
            c.Rect(x + 3, y + 1, w - 3, 1, K.C(3)); c.Rect(x + 3, y + 3, w - 4, 1, K.C(3));
        }
    }

    // A street looked down from standing height: two rows of fronts running to a vanishing point
    static void Street(K c, bool bright, float lit) {
        c.Wash(bright ? 4 : 2, bright ? 5 : 1, 0, 150);
        const float vx = 240, vy = 132;
        foreach (int d in new[] { -1, 1 }) {
            for (int k = 0; k < 6; k++) {
                float u0 = k / 6f, u1 = (k + 1) / 6f, x0 = vx + d * (240 - 200 * u0), x1 = vx + d * (240 - 200 * u1), rise = K.Hash(k, d + 3) * 30 * (1 - u0);
                float t0 = vy - (150 - 128 * u0) - rise, b0 = vy + (150 - 140 * u0), b1 = vy + (150 - 140 * u1), t1 = vy - (150 - 128 * u1) - rise;
                c.Poly(K.C((bright ? 2 : 1) + (k % 2)), x0, t0, x1, t1, x1, b1, x0, b0);
                for (int wy = 0; wy < 3; wy++) {
                    float wx = (x0 + x1) / 2f, yy = t0 + (b0 - t0) * (.18f + wy * .2f);
                    c.Rect(wx - 4 * (1 - u0), yy, Mathf.Max(2, 9 * (1 - u0)), Mathf.Max(2, (b0 - t0) * .1f), lit > 0f && K.Hash(k * 7 + wy, d) < lit ? K.Warm : K.C(0));
                }
            }
        }
        c.Poly(K.C(bright ? 3 : 1), 0, K.Height, vx - 40, vy + 10, vx + 40, vy + 10, K.Width, K.Height);
        // lines across the road only (it widens from 80 px at the far end to the full width at the bottom)
        for (int k = 1; k < 9; k++) {
            float y = vy + 10 + k * k * 1.9f, half = 40 + (vx - 40) * (y - vy - 10) / (K.Height - vy - 10);
            c.Rect(vx - half, y, half * 2, 1, K.C(bright ? 2 : 0));
        }
    }

    // The amphitheater from a seat near the back: heads in front, the shell and its stage beyond
    static void Amphi(K c, float share, bool lit) {
        c.Wash(lit ? 2 : 1, lit ? 3 : 1, 0, 120);
        c.Rect(0, 120, K.Width, 150, K.C(lit ? 2 : 1));
        c.Disc(240, 128, 104, K.C(lit ? 5 : 2), true); c.Disc(240, 128, 84, K.C(lit ? 4 : 1), true); c.Disc(240, 128, 60, K.C(lit ? 3 : 1), true);
        c.Rect(110, 128, 260, 8, K.C(lit ? 5 : 2));
        if (lit) {
            c.Glow(240, 110, 190, .6f);
            for (int k = 0; k < 9; k++) Person(c, 180 + k * 15, 128, 1.3f, K.C(0), k < 4 ? 1 : -1, "play", k);
        }
        c.Rect(0, 136, K.Width, 134, K.C(lit ? 2 : 1));
        // the rows' edges first, so no edge is drawn over the people seated behind it
        for (int row = 0; row < 6; row++) {
            float s = 1 + row * .9f, y = 150 + row * row * 4.6f;
            c.Rect(0, y + 3 * s, K.Width, 2, K.C(lit ? 1 : 0));
        }
        for (int row = 0; row < 6; row++) {
            float s = 1 + row * .9f, y = 150 + row * row * 4.6f; int n = Mathf.RoundToInt(30 / s) + 4;
            for (int k = 0; k < n; k++) {
                if (K.Hash(k, row + 40) > share) continue;
                float x = (k + .5f + (row % 2) * .5f) * K.Width / n;
                c.Disc(x, y - 3 * s, 2.6f * s, K.C(0)); c.Rect(x - 4 * s, y - 1 * s, 8 * s, 8 * s, K.C(0));
            }
        }
    }

    // A room at home: floorboards, a window and its light, a shelf
    static void Room(K c) {
        c.Rect(0, 0, K.Width, K.Height, K.C(1)); c.Rect(0, 196, K.Width, 74, K.C(0));
        for (int k = 0; k < 8; k++) c.Rect(0, 204 + k * k * 1.4f, K.Width, 1, K.C(1));
        c.Rect(60, 40, 96, 110, K.C(0)); c.Rect(66, 46, 84, 98, K.C(2)); c.Rect(106, 46, 4, 98, K.C(0)); c.Rect(66, 92, 84, 4, K.C(0));
        c.PolyAlpha(K.C(5), .16f, 66, 144, 150, 144, 330, 270, 120, 270);
        c.Rect(330, 70, 110, 5, K.C(0));
        for (int k = 0; k < 9; k++) { float h = 14 + K.Hash(k, 2) * 10; c.Rect(336 + k * 11, 70 - h, 8, h, K.C(k % 2 == 1 ? 0 : 3)); }
    }

    static void Synth(K c, float x, float y, float a, bool lit) {
        c.Turned(x, y, 92, 16, a, K.C(3)); c.Turned(x, y, 92, 3, a, K.C(4), 0f, -6.5f); c.Turned(x, y, 84, 7, a, lit ? K.Jade : K.C(5), 0f, 1.5f);
        for (int k = 1; k < 14; k++) c.Turned(x, y, 1, 7, a, K.C(1), -42 + k * 6, 1.5f);
    }
}
