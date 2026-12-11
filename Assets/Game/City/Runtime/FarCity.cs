using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The city seen from outside it: a painted backdrop behind the cliffs of a stretch's open-country
// rooms (the tutorial's meadow and camp). It is drawn in the game's own projection (the fixed
// three-quarter view: a ground metre across is a metre, depth draws at 0.6, height at 0.8), so the
// valley floor and the city on it read as the same world seen from the same camera, far off: a
// mound of block buildings stepping up in terraces, each tier in the colours of the area it stands
// for, bottom to top: the low city's grey and dark plaster and brick, the market terraces' warm
// plaster, the civic gardens' green, the concert district's marble, the amphitheater's shell on
// the summit. Two transit rings circle it on pylons, a little above the ground they run over, and
// Line 2's viaduct crosses the valley into its foot. Nobody lives there: no window is lit, at any
// hour, except one, in a house by the summit. The colours are the kit's own (the average of each
// area's wall and roof tiles), lit by the time of day and hazed toward the sky. It is drawn just
// in front of the sky gradient, one texel to a pixel of the pixel view, and slides a little
// against the world as the camera moves (parallax), anchored at the nearest cliff.
public class FarCity : MonoBehaviour
{
    public const int Width = 960, Height = 420;
    const float Parallax = 0.1f;

    struct Anchor
    {
        public Vector3 world;
        // Where the mountain's middle sits on screen (pixels from the centre) when the camera is at the anchor
        public Vector2 offset;
    }

    readonly List<Anchor> anchors = new List<Anchor>();
    CityKit kit;
    Texture2D texture;
    Material material;
    Transform quad;
    string painted = "";

    public Texture2D Texture => texture;

    public static FarCity Create(Transform parent, CityKit kit) {
        var go = new GameObject("Far City");
        go.transform.SetParent(parent, false);
        var far = go.AddComponent<FarCity>();
        far.kit = kit;
        return far;
    }

    // A place the city is seen from: a world point at the cliff's edge
    public void AddAnchor(Vector3 world, Vector2 screenOffset) => anchors.Add(new Anchor { world = world, offset = screenOffset });

    void LateUpdate() {
        PlayerController player = PlayerController.Instance;
        Place(player != null ? (Vector3)player.transform.position : transform.position);
    }

    void OnDestroy() {
        Kill(quad != null ? quad.gameObject : null);
        Kill(material);
        Kill(texture);
    }

    static void Kill(Object o) {
        if (o == null) return;
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }

    // Puts the backdrop behind the pixel view for someone standing at `focus` (and repaints it
    // when the time of day has changed)
    public void Place(Vector3 focus) {
        PixelView view = PixelView.Current;
        if (view == null || anchors.Count == 0 || kit == null)
            return;
        string time = TimeShown();
        if (texture == null || painted != time) {
            Paint(time);
            painted = time;
        }
        if (quad == null) {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Far City Backdrop";
            go.hideFlags = HideFlags.HideAndDontSave;
            Kill(go.GetComponent<Collider>());
            quad = go.transform;
            var shader = Resources.Load<Shader>("SynthGame/CityFar");
            material = new Material(shader != null ? shader : Shader.Find("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave };
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        material.mainTexture = texture;
        Transform cam = view.transform;
        if (quad.parent != cam) quad.SetParent(cam, false);
        Anchor nearest = anchors[0];
        foreach (Anchor a in anchors) {
            if (((Vector2)(a.world - focus)).sqrMagnitude < ((Vector2)(nearest.world - focus)).sqrMagnitude) nearest = a;
        }
        Camera camera = view.GetComponent<Camera>();
        float ppm = PixelView.PixelsPerMetre, far = camera != null ? camera.farClipPlane : 100f;
        Vector3 local = cam.InverseTransformPoint(nearest.world);
        float x = Mathf.Round(local.x * Parallax * ppm + nearest.offset.x) / ppm, y = Mathf.Round(local.y * Parallax * ppm + nearest.offset.y) / ppm;
        quad.localPosition = new Vector3(x, y, far * 0.97f);
        quad.localRotation = Quaternion.identity;
        quad.localScale = new Vector3(Width / ppm, Height / ppm, 1f);
    }

    string TimeShown() {
        Atmosphere a = Atmosphere.Instance;
        if (a != null && !string.IsNullOrEmpty(a.ShownTime)) return a.ShownTime;
        StretchWorld world = StretchWorld.Active;
        if (world != null && !string.IsNullOrEmpty(world.Stretch?.settings.time)) return world.Stretch.settings.time;
        return "morning";
    }

    // ---------------------------------------------------------------- painting

    // The backdrop's own little world, in units (about a storey and a half): the mound's radius,
    // the rise of one terrace, and how many pixels a unit is across
    const float Scale = 4.3f, Radius = 16f, TierRise = 1.9f;
    const int Tiers = 9;
    // Where each terrace ends, as a share of the radius (the last is the summit's plateau)
    static readonly float[] TierEdge = { 1f, 0.9f, 0.8f, 0.69f, 0.58f, 0.47f, 0.37f, 0.28f, 0.19f };
    const float InnerRing = 10f, OuterRing = 18.6f;
    // The painted horizon: well above the city, so all of it stands on the valley floor
    const float Horizon = 300f;

    Color32[] px;
    float[] near;
    Color[] sky;
    Color light, lightLit, lightShade, mist;
    bool sunLeft;
    float ox, oy;

    static readonly float[] Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

    // What one tier of the mound is made of
    class Band
    {
        public Color[] walls;
        public Color roof, roofGreen, retain, tree, treeLit;
        public float build, tall;
    }

    public void Paint(string time) {
        if (texture == null) {
            texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false) {
                name = "Far City", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
        }
        px = new Color32[Width * Height];
        near = new float[Width * Height];
        for (int i = 0; i < near.Length; i++) near[i] = float.NegativeInfinity;
        CityKit.TimeOfDay t = kit.TimeNamed(time) ?? kit.TimeNamed("morning");
        const string palette = Atmosphere.SoftStone;
        int n = t != null ? t.sky.Length : 0;
        sky = new Color[Mathf.Max(2, n)];
        for (int i = 0; i < sky.Length; i++)
            sky[i] = n > 0 ? (Color)kit.ColorOf(t.sky[Mathf.Min(i, n - 1)], palette) : new Color(0.5f, 0.55f, 0.7f);
        Vector3 amb = t != null ? t.ambient : Vector3.one * 0.5f, sun = t != null ? t.sunColor : Vector3.one * 0.5f;
        // tops catch the most light, the side toward the sun a little less, the other side only the sky's
        light = new Color(Mathf.Min(1.1f, amb.x + sun.x * 0.6f), Mathf.Min(1.1f, amb.y + sun.y * 0.6f), Mathf.Min(1.1f, amb.z + sun.z * 0.6f));
        lightLit = new Color(amb.x + sun.x * 0.4f, amb.y + sun.y * 0.4f, amb.z + sun.z * 0.4f);
        lightShade = new Color(amb.x * 1.05f + sun.x * 0.14f, amb.y * 1.05f + sun.y * 0.14f, amb.z * 1.05f + sun.z * 0.14f);
        sunLeft = t == null || t.sun.x < 0f;
        mist = sky[sky.Length - 1];
        ox = Width * 0.5f;
        oy = Height * 0.5f - 10f;

        Color Tile(string name) => TileColour(name, palette);
        Color green = Tile("lawn"), greenDark = Tile("hedge"), garden = Tile("roofGarden"), tar = Tile("roofTar"), retain = Tile("retain");
        Color leaf = Color.Lerp(green * 1.2f, new Color(0.48f, 0.8f, 0.42f), 0.5f), leafDark = Color.Lerp(greenDark, new Color(0.2f, 0.46f, 0.3f), 0.4f);
        Color warm = Color.Lerp(Tile("plasterWarm"), new Color(0.95f, 0.66f, 0.42f), 0.4f);
        Color marble = Color.Lerp(Tile("marble"), Color.white, 0.4f);
        var low = new Band { walls = new[] { Tile("plaster"), Tile("plasterDark"), Tile("brick"), Tile("brick") }, roof = tar, roofGreen = garden, retain = retain, tree = leafDark, treeLit = leaf, build = 0.9f, tall = 1.15f };
        var terraces = new Band { walls = new[] { warm, warm, Tile("brick"), Tile("plaster") }, roof = Tile("boards"), roofGreen = garden, retain = retain, tree = leafDark, treeLit = leaf, build = 0.84f, tall = 1f };
        var gardens = new Band { walls = new[] { Tile("plaster"), warm, marble }, roof = garden, roofGreen = leaf, retain = greenDark, tree = leafDark, treeLit = leaf, build = 0.5f, tall = 0.75f };
        var concert = new Band { walls = new[] { marble, marble, Tile("plaster") }, roof = Tile("stoneTop"), roofGreen = garden, retain = Tile("marble"), tree = leafDark, treeLit = leaf, build = 0.8f, tall = 1.05f };

        // the low city is grey, not dark: it still has to read against the valley from here
        for (int i = 0; i < low.walls.Length; i++) low.walls[i] = Color.Lerp(low.walls[i], new Color(0.82f, 0.74f, 0.72f), 0.3f);

        FarRidges();
        Valley(green, leafDark);

        // the mound: one block to a cell, standing on its terrace
        int cells = Mathf.CeilToInt(Radius) + 1;
        for (int i = -cells; i < cells; i++) {
            for (int j = -cells; j < cells; j++) {
                float cx = i + 0.5f, cy = j + 0.5f, r = Mathf.Sqrt(cx * cx + cy * cy);
                int tier = Tier(r);
                if (tier < 0 || (tier == 0 && H(i, j, 3) < 0.3f))
                    continue;
                float f = tier / (Tiers - 1f), ground = Ground(tier);
                Band band = f < 0.3f ? low : f < 0.56f ? terraces : f < 0.8f ? gardens : concert;
                bool keeper = i == 2 && j == 3;
                bool street = Mathf.Abs(r - InnerRing) < 0.8f, plaza = tier == Tiers - 1;
                bool built = keeper || (!street && !plaza && H(i, j, 5) < band.build);
                // the terrace itself: retaining wall below, paving or grass on top
                Color top = plaza ? marble : street ? Tile("paving") : band.roofGreen;
                Block(i, j, i + 1, j + 1, 0f, ground, top, band.retain, false, true, i * 31 + j);
                if (!built) {
                    if (!street && !plaza) {
                        for (int k = 0; k < 2; k++) {
                            if (H(i, j, 7 + k) < 0.75f)
                                Tree(i + 0.25f + H(i, j, 9 + k) * 0.5f, j + 0.25f + H(i, j, 11 + k) * 0.5f, ground, 0.3f + H(i, j, 13 + k) * 0.22f, band.tree, band.treeLit);
                        }
                    }
                    continue;
                }
                float h = keeper ? 1.9f : (0.6f + H(i, j, 15) * 2f) * band.tall;
                float inset = H(i, j, 17) < 0.4f ? 0.14f : 0.04f;
                Color wall = keeper ? marble : band.walls[(int)(H(i, j, 19) * band.walls.Length) % band.walls.Length];
                bool greenRoof = H(i, j, 21) < 0.5f;
                Block(i + inset, j + inset, i + 1 - inset, j + 1 - inset, ground, ground + h, greenRoof ? band.roofGreen : band.roof, wall, true, false, i * 17 + j * 5);
                if (greenRoof && H(i, j, 23) < 0.5f)
                    Tree(i + 0.5f, j + 0.5f, ground + h, 0.26f + H(i, j, 25) * 0.16f, band.tree, band.treeLit);
                if (keeper) keeperWindow = (i + 1 - inset - 0.3f, j + 1 - inset, ground + h - 0.5f);
            }
        }
        Shell(Ground(Tiers - 1), 2.5f, Color.Lerp(marble, Color.white, 0.3f));

        // the transit rings, on pylons a little above the ground they run over, and a tram left on one
        Color deck = new Color(0.8f, 0.78f, 0.82f), pylon = new Color(0.56f, 0.54f, 0.6f);
        Ring(InnerRing, Ground(Tier(InnerRing)) + 1.25f, 18f, deck, pylon);
        Ring(OuterRing, 1.35f, 12f, deck, pylon);
        float ta = 1.5f;
        Block(Mathf.Cos(ta) * OuterRing - 0.55f, Mathf.Sin(ta) * OuterRing - 0.22f, Mathf.Cos(ta) * OuterRing + 0.55f, Mathf.Sin(ta) * OuterRing + 0.22f, 1.4f, 1.85f, new Color(0.42f, 0.56f, 0.54f), new Color(0.34f, 0.46f, 0.46f), false, false, 3);

        // Line 2's viaduct, straight across the valley and into the city's foot
        const float vy = 5.6f;
        Color stone = new Color(0.66f, 0.63f, 0.68f);
        Block(-90f, vy - 0.28f, 90f, vy + 0.28f, 2.6f, 2.95f, Color.Lerp(stone, Color.white, 0.25f), stone, false, false, 1);
        for (float x = -88.5f; x < 90f; x += 2.6f)
            Block(x, vy - 0.16f, x + 0.34f, vy + 0.16f, 0f, 2.6f, stone, stone, false, false, 2);

        // trees crowding the foot of the mound
        for (int k = 0; k < 150; k++) {
            float a = H(k, 1, 41) * Mathf.PI * 2f, r = Radius * (0.98f + H(k, 2, 42) * H(k, 3, 43) * 0.7f);
            Tree(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f, 0.32f + H(k, 4, 44) * 0.3f, leafDark, leaf);
        }

        // the one lit window in the whole city: someone lives up there
        Vector2 w = Project(keeperWindow.x, keeperWindow.y, keeperWindow.z);
        int wx = Mathf.RoundToInt(w.x), wy = Mathf.RoundToInt(w.y);
        if (wx >= 0 && wy >= 0 && wx < Width && wy < Height && near[wy * Width + wx] <= Near(keeperWindow.x, keeperWindow.y, keeperWindow.z) + 0.3f)
            px[wy * Width + wx] = new Color(1f, 0.8f, 0.46f);

        texture.SetPixels32(px);
        texture.Apply();
    }

    (float x, float y, float z) keeperWindow;

    // The pixel of the backdrop the keeper's lit window is painted at (tests)
    public Vector2Int KeeperWindowPixel {
        get {
            Vector2 w = Project(keeperWindow.x, keeperWindow.y, keeperWindow.z);
            return new Vector2Int(Mathf.RoundToInt(w.x), Mathf.RoundToInt(w.y));
        }
    }

    static int Tier(float r) {
        float u = r / Radius;
        for (int t = Tiers - 1; t >= 0; t--) {
            if (u <= TierEdge[t]) return t;
        }
        return -1;
    }

    static float Ground(int tier) => tier < 0 ? 0f : (tier + 0.5f) * TierRise;

    // ---------------------------------------------------------------- the projection

    // The game's view of a point of the backdrop's world (x, y on the ground, z up; the camera
    // looks from +x +y): texture pixels, y up
    Vector2 Project(float x, float y, float z) =>
        new Vector2(ox + (x - y) * 0.70711f * Scale, oy - (x + y) * 0.70711f * Scale * 0.6f + z * Scale * 0.8f);

    // How near the camera a point is (greater is nearer)
    static float Near(float x, float y, float z) => (x + y) * 0.56569f + z * 0.6f;

    Color TileColour(string name, string palette) {
        int tile = kit.TileIndex("rk/" + name);
        if (tile < 0) tile = kit.TileIndex(name);
        if (tile < 0 || kit.tiles[tile].pixels == null || kit.tiles[tile].pixels.Length < 256)
            return new Color(0.6f, 0.6f, 0.62f);
        float r = 0f, g = 0f, b = 0f;
        byte[] p = kit.tiles[tile].pixels;
        for (int i = 0; i < 256; i++) {
            Color32 c = kit.ColorOf(p[i], palette);
            r += c.r; g += c.g; b += c.b;
        }
        // lifted: seen from far off a surface reads by its lit colour, not its grime
        var average = new Color(r / 256f / 255f, g / 256f / 255f, b / 256f / 255f);
        return Color.Lerp(average * 1.45f, Color.white, 0.06f);
    }

    Color SkyAt(float y) {
        float v = (1f - Mathf.Clamp01(y / Height)) * (sky.Length - 1);
        int i = Mathf.Min(sky.Length - 2, Mathf.FloorToInt(v));
        return Color.Lerp(sky[i], sky[i + 1], v - i);
    }

    // A surface colour as seen from here: lit (face 0 top, 1 the side toward the sun, 2 the other
    // side), then dithered toward the sky by `haze`
    Color32 Seen(int x, int y, Color c, int face, float haze) {
        Color l = face == 0 ? light : face == 1 ? lightLit : lightShade;
        var lit = new Color(c.r * l.r, c.g * l.g, c.b * l.b);
        float steps = Mathf.Floor(Mathf.Clamp01(haze) * 5f + (Bayer[((y & 3) << 2) | (x & 3)] + 0.5f) / 16f) / 5f;
        Color o = Color.Lerp(lit, SkyAt(y), Mathf.Clamp01(steps));
        return new Color32((byte)(Mathf.Clamp01(o.r) * 255f), (byte)(Mathf.Clamp01(o.g) * 255f), (byte)(Mathf.Clamp01(o.b) * 255f), 255);
    }

    // A point of a surface, if nothing nearer has been painted at its pixel
    void Plot(float x, float y, float z, Color c, int face, float bias = 0f) {
        Vector2 p = Project(x, y, z);
        int ix = Mathf.RoundToInt(p.x), iy = Mathf.RoundToInt(p.y);
        if (ix < 0 || iy < 0 || ix >= Width || iy >= Height)
            return;
        // what runs off across the valley away from the camera fades with distance, and is gone
        // well before the horizon
        float away = Mathf.Sqrt(x * x + y * y) > Radius * 1.3f ? Mathf.Max(0f, -(x + y) - Radius * 0.6f) : 0f;
        if (away > 20f)
            return;
        float d = Near(x, y, z) + bias;
        int at = iy * Width + ix;
        if (d < near[at])
            return;
        near[at] = d;
        // the valley's mist lies over whatever stands low in it
        px[at] = Seen(ix, iy, c, face, 0.05f + away * 0.05f);
    }

    static float H(int a, int b, int c) => CityKit.Hash(a, b, c);

    // A block from z0 to z1: its top and the two sides the camera sees. `windows` dots its walls
    // (dark: nobody is home); `overgrown` hangs green down a retaining wall.
    void Block(float x0, float y0, float x1, float y1, float z0, float z1, Color top, Color wall, bool windows, bool overgrown, int seed) {
        if (z1 - z0 < 0.01f)
            z1 = z0 + 0.01f;
        const float step = 0.45f / Scale;
        int left = sunLeft ? 1 : 2, right = sunLeft ? 2 : 1;
        Color edge = Color.Lerp(top, Color.white, 0.3f);
        for (float x = x0; x <= x1; x += step) {
            for (float y = y0; y <= y1; y += step)
                Plot(x, y, z1, x > x1 - 0.2f || y > y1 - 0.2f ? edge : top, 0);
        }
        for (float z = z0; z < z1; z += step) {
            int row = Mathf.FloorToInt((z1 - z) * 2.4f);
            for (float x = x0; x <= x1; x += step)
                Plot(x, y1, z, Wall(wall, Mathf.FloorToInt((x - x0) * 3.3f), row, z1 - z, windows, overgrown, seed), left);
            for (float y = y0; y <= y1; y += step)
                Plot(x1, y, z, Wall(wall, Mathf.FloorToInt((y1 - y) * 3.3f) + 40, row, z1 - z, windows, overgrown, seed), right);
        }
    }

    Color Wall(Color wall, int column, int row, float below, bool windows, bool overgrown, int seed) {
        if (overgrown && below < 0.25f + H(column, seed, 51) * 0.9f && H(column, seed, 52) < 0.45f)
            return new Color(0.3f, 0.5f, 0.32f);
        if (windows && (column & 1) == 1 && (row & 1) == 1 && H(column, row, seed) < 0.7f)
            return wall * 0.66f;
        return wall;
    }

    // A tree: a ball of leaves standing on the ground
    void Tree(float x, float y, float z, float r, Color dark, Color bright) {
        Vector2 c = Project(x, y, z + r);
        float rp = r * Scale, d = Near(x, y, z + r) + r;
        for (int iy = Mathf.FloorToInt(c.y - rp); iy <= Mathf.CeilToInt(c.y + rp); iy++) {
            for (int ix = Mathf.FloorToInt(c.x - rp); ix <= Mathf.CeilToInt(c.x + rp); ix++) {
                float dx = ix - c.x, dy = iy - c.y;
                if (dx * dx + dy * dy > rp * rp || ix < 0 || iy < 0 || ix >= Width || iy >= Height) continue;
                int at = iy * Width + ix;
                if (d < near[at]) continue;
                near[at] = d;
                bool lit = (sunLeft ? -dx : dx) + dy > rp * 0.1f;
                px[at] = Seen(ix, iy, lit ? bright : dark, lit ? 0 : 2, 0.05f);
            }
        }
    }

    // The amphitheater's shell on the summit: a half dome, its mouth open toward the valley
    void Shell(float z, float r, Color marble) {
        Vector2 c = Project(0f, 0f, z);
        float rp = r * Scale, d = Near(0f, 0f, z) + r * 0.9f;
        Color shade = marble * 0.72f;
        for (int iy = Mathf.FloorToInt(c.y - rp * 0.6f); iy <= Mathf.CeilToInt(c.y + rp); iy++) {
            for (int ix = Mathf.FloorToInt(c.x - rp); ix <= Mathf.CeilToInt(c.x + rp); ix++) {
                float dx = (ix - c.x) / rp, dy = (iy - c.y) / rp;
                bool inside = dy >= 0f ? dx * dx + dy * dy <= 1f : dx * dx + dy * dy / 0.36f <= 1f;
                if (!inside || ix < 0 || iy < 0 || ix >= Width || iy >= Height) continue;
                int at = iy * Width + ix;
                if (d < near[at]) continue;
                near[at] = d;
                bool mouth = Mathf.Abs(dx) < 0.34f && dy < 0.16f - dx * dx && dy > -0.42f;
                bool rib = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - 0.62f) < 0.05f && dy > -0.1f;
                bool sunny = sunLeft ? dx < 0.2f : dx > -0.2f;
                Color col = mouth ? new Color(0.17f, 0.14f, 0.27f) : rib ? shade : marble;
                px[at] = Seen(ix, iy, col, mouth ? 2 : sunny ? (dy > 0.55f ? 0 : 1) : 2, 0.05f);
            }
        }
    }

    // A transit ring round the mound at height z, held up by a pylon every `every` degrees
    void Ring(float radius, float z, float every, Color deck, Color pylon) {
        float da = 0.4f / (radius * Scale);
        for (float a = 0f; a < Mathf.PI * 2f; a += da) {
            float x = Mathf.Cos(a) * radius, y = Mathf.Sin(a) * radius;
            Plot(x, y, z, deck, 0, 0.05f);
            Plot(x, y, z - 0.2f, pylon, 2, 0.05f);
        }
        for (float deg = 4f; deg < 360f; deg += every) {
            float a = deg * Mathf.Deg2Rad, x = Mathf.Cos(a) * radius, y = Mathf.Sin(a) * radius;
            float foot = Ground(Tier(radius));
            for (float h = foot; h < z; h += 0.08f) {
                Plot(x, y, h, pylon, 2, 0.05f);
                Plot(x + 0.13f, y - 0.13f, h, pylon, 1, 0.05f);
            }
            // a cap where the pylon meets the deck
            Plot(x + 0.13f, y - 0.13f, z, deck, 0, 0.05f);
            Plot(x - 0.13f, y + 0.13f, z, deck, 0, 0.05f);
        }
    }

    // ---------------------------------------------------------------- the land round it

    // Pale ridges at the horizon
    void FarRidges() {
        for (int ridge = 0; ridge < 2; ridge++) {
            float baseY = Horizon + (ridge == 0 ? 34f : 8f), amp = ridge == 0 ? 30f : 20f;
            Color c = Color.Lerp(SkyAt(baseY), new Color(0.22f, 0.25f, 0.4f), ridge == 0 ? 0.16f : 0.3f);
            for (int x = 0; x < Width; x++) {
                float h = baseY + amp * (0.5f + 0.5f * Mathf.Sin(x * 0.011f + ridge * 2.1f)) * (0.6f + 0.4f * Mathf.Sin(x * 0.027f + ridge))
                          + 5f * Mathf.Sin(x * 0.09f + ridge * 5f) + 3f * H(x / 7, ridge, 3);
                for (int y = (int)Horizon - 4; y < Mathf.Min(Height, (int)h); y++) {
                    float steps = (Bayer[((y & 3) << 2) | (x & 3)] + 0.5f) / 16f;
                    px[y * Width + x] = Color.Lerp(c, SkyAt(y), Mathf.Floor(Mathf.Clamp01((h - y) / 70f) * 4f + steps) / 4f * 0.5f);
                }
            }
        }
    }

    static float Smooth(float x, float y, int seed) {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        return Mathf.Lerp(Mathf.Lerp(H(ix, iy, seed), H(ix + 1, iy, seed), fx), Mathf.Lerp(H(ix, iy + 1, seed), H(ix + 1, iy + 1, seed), fx), fy);
    }

    // The valley floor, seen from above like everything else. Round the city the ground is clear
    // and worked (field plots, roads running in, the mound's own shadow lying on it), so the city
    // plainly stands on it; further out woods lie in patches and it fades into haze and mist
    void Valley(Color grass, Color wood) {
        Color ground = Color.Lerp(new Color(0.46f, 0.4f, 0.34f), grass, 0.45f), woodLit = Color.Lerp(wood, grass, 0.6f) * 1.15f;
        Color field = Color.Lerp(grass * 1.25f, new Color(0.62f, 0.6f, 0.4f), 0.3f), fieldB = Color.Lerp(field, new Color(0.7f, 0.6f, 0.42f), 0.45f);
        Color road = new Color(0.74f, 0.7f, 0.66f);
        float k = 0.70711f * Scale;
        // the shadow falls away from the sun, across the screen
        Vector2 fall = (sunLeft ? 1f : -1f) * new Vector2(0.70711f, -0.70711f);
        for (int y = 0; y < (int)Horizon; y++) {
            for (int x = 0; x < Width; x++) {
                // the ground point under this pixel
                float a = (x - ox) / k, b = (oy - y) / (k * 0.6f), wx = (a + b) * 0.5f, wy = (b - a) * 0.5f;
                float r = Mathf.Sqrt(wx * wx + wy * wy);
                float out_ = Mathf.Clamp01((r - Radius * 1.5f) / (Radius * 1.4f));
                float far = Mathf.Clamp01((y - (oy - 90f)) / (Horizon - (oy - 90f)));
                float woods = Smooth(wx * 0.16f, wy * 0.16f, 71) * 0.65f + Smooth(wx * 0.45f, wy * 0.45f, 72) * 0.35f;
                float bank = Smooth(wx * 0.07f + 9f, wy * 0.1f, 73);
                float haze = Mathf.Lerp(0.06f, 0.3f + 0.42f * far + Mathf.Clamp01((bank - 0.56f) * 4f) * 0.3f, out_);
                Color c = ground;
                int face = 0;
                bool nearCity = r < Radius * 2.3f;
                if (nearCity && (Mathf.Abs(wx) < 0.45f || Mathf.Abs(wy) < 0.45f || Mathf.Abs(r - (OuterRing + 2.2f)) < 0.4f)) {
                    // roads in from the four quarters, and one round the foot
                    c = road;
                } else if (r < Radius * (1.45f + woods * 1.3f) && H(Mathf.FloorToInt(wx / 3.2f), Mathf.FloorToInt(wy / 3.2f), 77) < 1.25f - r / (Radius * 2.2f)) {
                    // field plots, hedged: whole plots, fewer further out, the woods taking over between them
                    int fx = Mathf.FloorToInt(wx / 3.2f), fy = Mathf.FloorToInt(wy / 3.2f);
                    float ux = wx / 3.2f - fx, uy = wy / 3.2f - fy;
                    bool hedge = ux < 0.09f || uy < 0.09f;
                    Color plot = H(fx, fy, 76) < 0.5f ? field : fieldB;
                    c = hedge ? Color.Lerp(plot, wood, 0.55f) : plot;
                } else if (woods > 0.56f) {
                    bool lit = H(x, y, 74) < 0.42f;
                    c = lit ? woodLit : wood;
                    face = lit ? 0 : 2;
                } else if (H(x, y, 75) < 0.035f) {
                    c = wood;
                }
                // the mound's shadow on the ground, and the dark where it meets it
                bool shadow = r < Radius + 0.7f;
                for (int t = 0; t < Tiers && !shadow; t++) {
                    Vector2 q = new Vector2(wx, wy) - fall * (Ground(t) + 1.2f) * 1.1f;
                    shadow = q.magnitude < TierEdge[t] * Radius;
                }
                if (shadow) {
                    c *= r < Radius + 0.7f ? 0.62f : 0.76f;
                    face = 2;
                }
                px[y * Width + x] = Seen(x, y, c, face, haze);
            }
        }
    }
}
