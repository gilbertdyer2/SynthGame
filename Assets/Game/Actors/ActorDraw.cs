using System;
using System.Collections.Generic;
using UnityEngine;

// What an actor part is made of: a palette entry plus how it takes light (see CityActor.shader).
// Colours follow the art direction: Brass ramp for brass, Rust for wood, Twilight for ebony,
// Concrete for steel; rose neon for eyes and charge glows. The player wears twilight cloth
// and carries the jade neon.
public enum ActorMat
{
    Brass, BrassDark, BrassShade, Steel, Iron, Dark, Void, WoodRed, WoodLight, WoodBrown, Ebony,
    Skin, String, StringDim, Eye, Glow, Ivory, BrassPatina, BrassDarkPatina, Copper, Shot, ShotRing,
    Cloth, ClothDark, Jade,
}

// Describes an actor model as rigid parts, in the style of the concept mock's engine
// (docs/enemy-rework/mock): a matrix stack (Push / Pop / T / RX / RY / RZ / S) and primitives
// (tubes, bells, rings, ellipsoids, boxes). One model function is run in two ways:
//   - building: Part() returns true and the primitives inside its block become that part's mesh;
//   - posing:   Part() returns false and only records where the part is now.
// So the same code is both the mesh generator and the rig. Every Part() call must be reached
// in the same order whatever the pose (hide parts with `show`, don't skip them).
// Model space is the mock's: +y forward, +x the model's right, +z up, metres, origin on the
// ground. Meshes and part transforms come out in Unity's convention (y up, z forward).
public sealed class ActorDraw
{
    // Tubes thinner than a pixel of the 22.6 px/m grid would drop out of the picture
    public const float MinRadius = 0.5f / 22.627417f;

    public class PartMesh
    {
        public string name;
        public bool shown;
        public bool drops;
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 scale;
        public readonly List<Vector3> vertices = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<Color32> data = new List<Color32>();
        public readonly List<int> triangles = new List<int>();
        public readonly List<int> lines = new List<int>();
        internal Matrix4x4 inverse;

        // Vertex colour carries the material: r = palette index, g = specular, b = patina,
        // a = flags (1 unlit, 2 inside face). Submesh 1 holds one-pixel lines (strings).
        public Mesh ToMesh(Mesh mesh = null) {
            if (mesh == null)
                mesh = new Mesh();
            mesh.Clear();
            mesh.name = name;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(data);
            mesh.subMeshCount = lines.Count > 0 ? 2 : 1;
            mesh.SetTriangles(triangles, 0);
            if (lines.Count > 0)
                mesh.SetIndices(lines, MeshTopology.Lines, 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        // Same geometry as another part (valves, chain links): lets builders share one mesh
        public string GeometryKey() {
            unchecked {
                int h = vertices.Count * 31 + triangles.Count * 17 + lines.Count;
                for (int i = 0; i < vertices.Count; i++) {
                    h = h * 16777619 ^ Mathf.RoundToInt(vertices[i].x * 4096f);
                    h = h * 16777619 ^ Mathf.RoundToInt(vertices[i].y * 4096f);
                    h = h * 16777619 ^ Mathf.RoundToInt(vertices[i].z * 4096f);
                    h = h * 16777619 ^ (data[i].r | data[i].g << 8 | data[i].b << 16 | data[i].a << 24);
                }
                return vertices.Count + ":" + triangles.Count + ":" + h;
            }
        }
    }

    struct MatInfo
    {
        public byte index, spec, patina, flags;
        public MatInfo(int index, float spec, float patina = 0f, bool unlit = false) {
            this.index = (byte)index;
            this.spec = (byte)Mathf.RoundToInt(spec * 255f);
            this.patina = (byte)Mathf.RoundToInt(patina * 255f);
            flags = (byte)(unlit ? 1 : 0);
        }
    }

    // Palette indices are the lookbook's order (tw 0-7, br 8-14, mo 15-20, co 21-26, ru 27-29,
    // le 30-34, bl 35-39, pa 40-43, pe 44-47, ne 48-49) plus CityKit's warning reds (50, 51)
    static readonly MatInfo[] Mats = {
        new MatInfo(12, 1f),                  // Brass       br4
        new MatInfo(11, 0.7f),                // BrassDark   br3
        new MatInfo(10, 0.35f),               // BrassShade  br2
        new MatInfo(25, 0.9f),                // Steel       co4
        new MatInfo(23, 0.45f),               // Iron        co2
        new MatInfo(1, 0f),                   // Dark        tw1
        new MatInfo(0, 0f, 0f, true),         // Void        tw0, flat
        new MatInfo(28, 0.4f),                // WoodRed     ru1
        new MatInfo(29, 0.3f),                // WoodLight   ru2
        new MatInfo(10, 0.2f),                // WoodBrown   br2
        new MatInfo(2, 0.7f),                 // Ebony       tw2
        new MatInfo(46, 0f),                  // Skin        pe2
        new MatInfo(7, 0f, 0f, true),         // String      tw7
        new MatInfo(5, 0f, 0f, true),         // StringDim   tw5
        new MatInfo(48, 0f, 0f, true),        // Eye         ne0 (rose neon)
        new MatInfo(14, 0f, 0f, true),        // Glow        br6
        new MatInfo(47, 0.3f),                // Ivory       pe3
        new MatInfo(12, 1f, 0.5f),            // BrassPatina
        new MatInfo(11, 0.7f, 0.6f),          // BrassDarkPatina
        new MatInfo(29, 0.9f),                // Copper      ru2
        new MatInfo(43, 0f, 0f, true),        // Shot        pa3
        new MatInfo(CityKit.WarningRed, 0f, 0f, true),   // ShotRing
        new MatInfo(5, 0f),                   // Cloth       tw5
        new MatInfo(3, 0f),                   // ClothDark   tw3
        new MatInfo(49, 0f, 0f, true),        // Jade        ne1 (jade neon)
    };

    public static int PaletteIndex(ActorMat mat) => Mats[(int)mat].index;

    readonly bool building;
    Matrix4x4 m = Matrix4x4.identity;
    Matrix4x4[] stack = new Matrix4x4[16];
    int depth;

    // Build output
    public readonly List<PartMesh> Parts = new List<PartMesh>();
    PartMesh part;
    Matrix4x4 toPart;
    MatInfo mat;
    bool inner;

    // Pose output
    Matrix4x4[] poses = new Matrix4x4[64];
    bool[] shown = new bool[64];
    public int Count { get; private set; }

    public bool Building => building;

    public ActorDraw(bool building) {
        this.building = building;
    }

    // Start a new run of the model function
    public void Begin() {
        m = Matrix4x4.identity;
        depth = 0;
        Count = 0;
        part = null;
        if (building)
            Parts.Clear();
    }

    // ---------------------------------------------------------------- matrix stack

    public void Push() {
        if (depth == stack.Length)
            Array.Resize(ref stack, depth * 2);
        stack[depth++] = m;
    }

    public void Pop() => m = stack[--depth];

    public void T(float x, float y, float z) {
        m.m03 += m.m00 * x + m.m01 * y + m.m02 * z;
        m.m13 += m.m10 * x + m.m11 * y + m.m12 * z;
        m.m23 += m.m20 * x + m.m21 * y + m.m22 * z;
    }

    public void T(Vector3 p) => T(p.x, p.y, p.z);

    public void RX(float a) {
        float c = Mathf.Cos(a), s = Mathf.Sin(a);
        float p = m.m01, q = m.m02; m.m01 = p * c + q * s; m.m02 = q * c - p * s;
        p = m.m11; q = m.m12; m.m11 = p * c + q * s; m.m12 = q * c - p * s;
        p = m.m21; q = m.m22; m.m21 = p * c + q * s; m.m22 = q * c - p * s;
    }

    public void RY(float a) {
        float c = Mathf.Cos(a), s = Mathf.Sin(a);
        float p = m.m00, q = m.m02; m.m00 = p * c - q * s; m.m02 = p * s + q * c;
        p = m.m10; q = m.m12; m.m10 = p * c - q * s; m.m12 = p * s + q * c;
        p = m.m20; q = m.m22; m.m20 = p * c - q * s; m.m22 = p * s + q * c;
    }

    public void RZ(float a) {
        float c = Mathf.Cos(a), s = Mathf.Sin(a);
        float p = m.m00, q = m.m01; m.m00 = p * c + q * s; m.m01 = q * c - p * s;
        p = m.m10; q = m.m11; m.m10 = p * c + q * s; m.m11 = q * c - p * s;
        p = m.m20; q = m.m21; m.m20 = p * c + q * s; m.m21 = q * c - p * s;
    }

    public void S(float k) {
        m.m00 *= k; m.m01 *= k; m.m02 *= k;
        m.m10 *= k; m.m11 *= k; m.m12 *= k;
        m.m20 *= k; m.m21 *= k; m.m22 *= k;
    }

    // Moves to `from` and turns +z towards `to`; with `stretch`, z is also scaled so that
    // z = 1 lands on `to` (a tube built from z = 0 to 1 then telescopes with the pose).
    // +x stays as close to `xHint` as it can.
    public void Aim(Vector3 from, Vector3 to, bool stretch, Vector3 xHint) {
        Vector3 z = to - from;
        float length = z.magnitude;
        z = length > 1e-5f ? z / length : Vector3.forward;
        Vector3 y = Vector3.Cross(z, xHint);
        if (y.sqrMagnitude < 1e-6f)
            y = Vector3.Cross(z, Mathf.Abs(z.x) < 0.9f ? Vector3.right : Vector3.up);
        y.Normalize();
        Vector3 x = Vector3.Cross(y, z);
        float k = stretch ? Mathf.Max(length, 1e-3f) : 1f;
        var aim = Matrix4x4.identity;
        aim.SetColumn(0, x);
        aim.SetColumn(1, y);
        aim.SetColumn(2, z * k);
        aim.SetColumn(3, new Vector4(from.x, from.y, from.z, 1f));
        m *= aim;
    }

    public void Aim(Vector3 from, Vector3 to, bool stretch = true) => Aim(from, to, stretch, Vector3.right);

    // ---------------------------------------------------------------- parts

    // Starts the rigid part `name` (+ `n` when numbered) at the current matrix. `show` hides
    // it for this pose or damage stage; a part marked `drops` falls off as a loose piece when
    // it becomes hidden. Returns true when the part's geometry should be emitted.
    public bool Part(string name, int n = -1, bool show = true, bool drop = false) {
        if (!building) {
            if (Count == poses.Length) {
                Array.Resize(ref poses, Count * 2);
                Array.Resize(ref shown, Count * 2);
            }
            poses[Count] = m;
            shown[Count] = show;
            Count++;
            return false;
        }
        part = new PartMesh { name = n >= 0 ? name + n : name, shown = show, drops = drop, inverse = m.inverse };
        ToUnity(m, out part.position, out part.rotation, out part.scale);
        Parts.Add(part);
        Count++;
        return true;
    }

    public bool Shown(int index) => shown[index];

    // Where part `index` is, as a local transform under the model root
    public void Pose(int index, out Vector3 position, out Quaternion rotation, out Vector3 scale) =>
        ToUnity(poses[index], out position, out rotation, out scale);

    // Mock space (z up, right-handed) to Unity (y up, left-handed): swap y and z
    static Vector3 Swap(Vector3 v) => new Vector3(v.x, v.z, v.y);

    static void ToUnity(in Matrix4x4 js, out Vector3 position, out Quaternion rotation, out Vector3 scale) {
        Vector3 x = Swap(new Vector3(js.m00, js.m10, js.m20));
        Vector3 y = Swap(new Vector3(js.m02, js.m12, js.m22));
        Vector3 z = Swap(new Vector3(js.m01, js.m11, js.m21));
        position = Swap(new Vector3(js.m03, js.m13, js.m23));
        scale = new Vector3(x.magnitude, y.magnitude, z.magnitude);
        rotation = scale.y > 1e-6f && scale.z > 1e-6f ? Quaternion.LookRotation(z / scale.z, y / scale.y) : Quaternion.identity;
    }

    // ---------------------------------------------------------------- primitives (build only)

    public static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    void Use(ActorMat material, bool inside = false) {
        if (part == null)
            throw new InvalidOperationException("ActorDraw: geometry outside a Part() block");
        mat = Mats[(int)material];
        inner = inside;
        toPart = part.inverse * m;
    }

    int Vertex(Vector3 p, Vector3 n) {
        part.vertices.Add(Swap(toPart.MultiplyPoint3x4(p)));
        part.normals.Add(Swap(toPart.MultiplyVector(n).normalized));
        part.data.Add(new Color32(mat.index, mat.spec, mat.patina, (byte)(mat.flags | (inner ? 2 : 0))));
        return part.vertices.Count - 1;
    }

    // a, b, c wind counter-clockwise seen from outside in mock space; the swap of axes mirrors
    // the mesh, so the order is reversed for Unity
    void Triangle(int a, int b, int c) {
        part.triangles.Add(a);
        part.triangles.Add(c);
        part.triangles.Add(b);
    }

    static int Sides(float radius) => Mathf.Clamp(Mathf.CeilToInt(5f + radius * 26f), 6, 18);

    static Vector3 Perp(Vector3 t) {
        float fx = Mathf.Abs(t.x), fy = Mathf.Abs(t.y), fz = Mathf.Abs(t.z);
        Vector3 a = fx <= fy && fx <= fz ? Vector3.right : fy <= fz ? Vector3.up : Vector3.forward;
        return Vector3.Cross(t, a).normalized;
    }

    static readonly List<Vector3> pathBuffer = new List<Vector3>();
    static readonly List<float> radiusBuffer = new List<float>();

    // A circle swept along a path. `smooth` rounds the path (Catmull-Rom, that many steps per
    // span), `cap` closes the ends (1 start, 2 end, 3 both), `two` adds the inside (bells),
    // `closed` joins the last ring to the first (rings).
    public void Tube(Vector3[] path, float[] radii, ActorMat material, int smooth = 0, int cap = 0, bool two = false, bool closed = false) {
        pathBuffer.Clear();
        radiusBuffer.Clear();
        int count = path.Length;
        if (smooth > 1) {
            smooth = Mathf.Min(smooth, 4);
            for (int i = 0; i < count - 1; i++) {
                Vector3 p0 = path[Mathf.Max(0, i - 1)], p1 = path[i], p2 = path[i + 1], p3 = path[Mathf.Min(count - 1, i + 2)];
                for (int k = 0; k < smooth; k++) {
                    float t = k / (float)smooth, t2 = t * t, t3 = t2 * t;
                    pathBuffer.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3));
                    radiusBuffer.Add(Mathf.Lerp(radii[i], radii[i + 1], t));
                }
            }
            pathBuffer.Add(path[count - 1]);
            radiusBuffer.Add(radii[count - 1]);
        }
        else {
            pathBuffer.AddRange(path);
            radiusBuffer.AddRange(radii);
        }
        Sweep(pathBuffer, radiusBuffer, material, cap, two, closed);
    }

    public void Tube(Vector3[] path, float radius, ActorMat material, int smooth = 0, int cap = 0, bool closed = false) {
        var radii = new float[path.Length];
        for (int i = 0; i < radii.Length; i++)
            radii[i] = radius;
        Tube(path, radii, material, smooth, cap, false, closed);
    }

    public void Tube(Vector3 a, Vector3 b, float radius, ActorMat material, int cap = 0) =>
        Tube(new[] { a, b }, new[] { radius, radius }, material, 0, cap);

    public void Tube(Vector3 a, Vector3 b, float radiusA, float radiusB, ActorMat material, int cap = 0, bool two = false) =>
        Tube(new[] { a, b }, new[] { radiusA, radiusB }, material, 0, cap, two);

    void Sweep(List<Vector3> pts, List<float> rad, ActorMat material, int cap, bool two, bool closed) {
        Use(material);
        int n = pts.Count;
        float widest = 0f;
        for (int i = 0; i < n; i++) {
            rad[i] = Mathf.Max(rad[i], MinRadius);
            widest = Mathf.Max(widest, rad[i]);
        }
        int sides = Sides(widest);
        var tangents = new Vector3[n];
        for (int i = 0; i < n; i++) {
            Vector3 a = pts[Mathf.Max(0, i - 1)], b = pts[Mathf.Min(n - 1, i + 1)];
            if (closed && (i == 0 || i == n - 1)) {
                a = pts[n - 2];
                b = pts[1];
            }
            Vector3 t = b - a;
            tangents[i] = t.sqrMagnitude > 1e-12f ? t.normalized : Vector3.forward;
        }

        for (int pass = 0; pass < (two ? 2 : 1); pass++) {
            inner = pass == 1;
            float sign = inner ? -1f : 1f;
            int first = part.vertices.Count;
            Vector3 u = Perp(tangents[0]), uStart = u;
            for (int i = 0; i < n; i++) {
                Vector3 t = tangents[i];
                Vector3 flat = u - t * Vector3.Dot(u, t);
                u = flat.sqrMagnitude < 1e-10f ? Perp(t) : flat.normalized;
                if (i == 0)
                    uStart = u;
                Vector3 v = Vector3.Cross(t, u);
                // How fast the radius grows along the path tilts the normal back
                int before = Mathf.Max(0, i - 1), after = Mathf.Min(n - 1, i + 1);
                float span = (pts[after] - pts[before]).magnitude;
                float slope = span > 1e-6f ? (rad[after] - rad[before]) / span : 0f;
                for (int j = 0; j < sides; j++) {
                    float angle = j * Mathf.PI * 2f / sides;
                    Vector3 d = u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                    Vertex(pts[i] + d * rad[i], (d - t * slope) * sign);
                }
            }
            for (int i = 0; i < n - 1; i++) {
                for (int j = 0; j < sides; j++) {
                    int a = first + i * sides + j, b = first + i * sides + (j + 1) % sides;
                    int c = a + sides, d = b + sides;
                    if (inner) {
                        Triangle(a, c, b);
                        Triangle(b, c, d);
                    }
                    else {
                        Triangle(a, b, c);
                        Triangle(b, d, c);
                    }
                }
            }
            if (inner)
                continue;
            if ((cap & 1) != 0)
                Cap(pts[0], tangents[0], uStart, rad[0], sides, -1f);
            if ((cap & 2) != 0)
                Cap(pts[n - 1], tangents[n - 1], u, rad[n - 1], sides, 1f);
        }
        inner = false;
    }

    void Cap(Vector3 centre, Vector3 t, Vector3 u, float radius, int sides, float sign) {
        Vector3 v = Vector3.Cross(t, u);
        int c = Vertex(centre, t * sign);
        int first = part.vertices.Count;
        for (int j = 0; j < sides; j++) {
            float angle = j * Mathf.PI * 2f / sides;
            Vertex(centre + (u * Mathf.Cos(angle) + v * Mathf.Sin(angle)) * radius, t * sign);
        }
        for (int j = 0; j < sides; j++) {
            int a = first + j, b = first + (j + 1) % sides;
            if (sign > 0f)
                Triangle(c, a, b);
            else
                Triangle(c, b, a);
        }
    }

    public void Ellip(float rx, float ry, float rz, ActorMat material) {
        Use(material);
        float widest = Mathf.Max(rx, Mathf.Max(ry, rz));
        int around = Sides(widest), down = Mathf.Max(4, around / 2 + 1);
        int first = part.vertices.Count;
        for (int i = 0; i <= down; i++) {
            float theta = Mathf.PI * i / down, st = Mathf.Sin(theta), ct = Mathf.Cos(theta);
            for (int j = 0; j < around; j++) {
                float phi = j * Mathf.PI * 2f / around;
                float x = st * Mathf.Cos(phi), y = st * Mathf.Sin(phi);
                Vertex(new Vector3(x * rx, y * ry, ct * rz), new Vector3(x / rx, y / ry, ct / rz));
            }
        }
        for (int i = 0; i < down; i++) {
            for (int j = 0; j < around; j++) {
                int a = first + i * around + j, b = first + i * around + (j + 1) % around;
                int c = a + around, d = b + around;
                Triangle(a, c, b);
                Triangle(b, c, d);
            }
        }
    }

    // Small balls are kept at least a pixel and a bit across so eyes and rivets don't blink out
    public void Ball(float radius, ActorMat material) {
        radius = Mathf.Max(radius, MinRadius * 1.15f);
        Ellip(radius, radius, radius, material);
    }

    public void Box(float sx, float sy, float sz, ActorMat material) {
        Use(material);
        Vector3 x = Vector3.right * sx * 0.5f, y = Vector3.up * sy * 0.5f, z = Vector3.forward * sz * 0.5f;
        Face(x, y, z);
        Face(-x, z, y);
        Face(y, z, x);
        Face(-y, x, z);
        Face(z, x, y);
        Face(-z, y, x);
    }

    // A rectangle centred on `normal` (also its outward direction), spanned by a and b (a x b = normal)
    void Face(Vector3 normal, Vector3 a, Vector3 b) {
        int i = Vertex(normal - a - b, normal);
        Vertex(normal + a - b, normal);
        Vertex(normal + a + b, normal);
        Vertex(normal - a + b, normal);
        Triangle(i, i + 1, i + 2);
        Triangle(i, i + 2, i + 3);
    }

    // A flat disc in the local xy plane, seen from both sides (dark bell throats, glows)
    public void Disc(float radius, ActorMat material) {
        Use(material);
        int sides = Sides(radius);
        for (int side = 0; side < 2; side++) {
            Vector3 normal = side == 0 ? Vector3.forward : Vector3.back;
            int c = Vertex(Vector3.zero, normal);
            for (int j = 0; j < sides; j++) {
                float angle = j * Mathf.PI * 2f / sides;
                Vertex(new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius, normal);
            }
            for (int j = 0; j < sides; j++) {
                int a = c + 1 + j, b = c + 1 + (j + 1) % sides;
                if (side == 0)
                    Triangle(c, a, b);
                else
                    Triangle(c, b, a);
            }
        }
    }

    // A torus in the local xy plane: major radius R, tube radius r
    public void Ring(float R, float r, ActorMat material) => Arc(R, r, 0f, Mathf.PI * 2f, material, 0, true);

    public void Arc(float R, float r, float from, float to, ActorMat material, int cap = 0, bool closed = false) {
        int n = Mathf.Clamp(Mathf.CeilToInt((R * 26f + 8f) * Mathf.Abs(to - from) / (Mathf.PI * 2f)), 5, 28);
        pathBuffer.Clear();
        radiusBuffer.Clear();
        for (int i = 0; i <= n; i++) {
            float a = Mathf.Lerp(from, to, i / (float)n);
            pathBuffer.Add(new Vector3(Mathf.Cos(a) * R, Mathf.Sin(a) * R, 0f));
            radiusBuffer.Add(r);
        }
        Sweep(pathBuffer, radiusBuffer, material, cap, false, closed);
    }

    // A horn bell along +z: throat r0 at z = 0 flaring to r1 at z = length, with a rolled rim,
    // drawn inside and out. `warp(cos, sin, s)` returns (radius scale, shift along the axis)
    // to bend the wall, s = 0 at the throat .. 1 at the mouth.
    public void Bell(float length, float r0, float r1, ActorMat material, float p = 2.5f, float rim = 0f, Func<float, float, float, Vector2> warp = null) {
        Use(material);
        const int rings = 12;
        int sides = Mathf.Min(20, Sides(r1) + 2);
        for (int pass = 0; pass < 2; pass++) {
            inner = pass == 1;
            float sign = inner ? -1f : 1f;
            int first = part.vertices.Count;
            for (int k = 0; k <= rings; k++) {
                float s = k / (float)rings;
                float r = r0 + (r1 - r0) * Mathf.Pow(s, p);
                float slope = (r1 - r0) * p * Mathf.Pow(Mathf.Max(s, 0.02f), p - 1f) / length;
                for (int j = 0; j < sides; j++) {
                    float angle = j * Mathf.PI * 2f / sides, c = Mathf.Cos(angle), sn = Mathf.Sin(angle);
                    Vector2 w = warp != null ? warp(c, sn, s) : new Vector2(1f, 0f);
                    Vertex(new Vector3(c * r * w.x, sn * r * w.x, length * s + w.y), new Vector3(c, sn, -slope) * sign);
                }
            }
            for (int k = 0; k < rings; k++) {
                for (int j = 0; j < sides; j++) {
                    int a = first + k * sides + j, b = first + k * sides + (j + 1) % sides;
                    int c = a + sides, d = b + sides;
                    if (inner) {
                        Triangle(a, c, b);
                        Triangle(b, c, d);
                    }
                    else {
                        Triangle(a, b, c);
                        Triangle(b, d, c);
                    }
                }
            }
        }
        inner = false;

        float rimRadius = rim > 0f ? rim : Mathf.Max(0.012f, r1 * 0.065f);
        const int around = 24;
        pathBuffer.Clear();
        radiusBuffer.Clear();
        for (int j = 0; j <= around; j++) {
            float angle = j * Mathf.PI * 2f / around, c = Mathf.Cos(angle), sn = Mathf.Sin(angle);
            Vector2 w = warp != null ? warp(c, sn, 1f) : new Vector2(1f, 0f);
            pathBuffer.Add(new Vector3(c * r1 * w.x, sn * r1 * w.x, length + w.y));
            radiusBuffer.Add(rimRadius);
        }
        Sweep(pathBuffer, radiusBuffer, material, 0, false, true);
    }

    // A one-pixel line (strings, bow hair)
    public void Wire(Vector3 a, Vector3 b, ActorMat material) {
        Use(material);
        Vector3 normal = new Vector3(-0.2f, -0.5f, 0.84f);
        part.lines.Add(Vertex(a, normal));
        part.lines.Add(Vertex(b, normal));
    }

    // ---------------------------------------------------------------- helpers for model code

    // Two-bone leg: hip `h`, foot target `f`, bone lengths, and which way the knee bends.
    // Returns the knee; `foot` is the target pulled in to what the leg can reach.
    public static Vector3 Ik2(Vector3 h, Vector3 f, float l1, float l2, Vector3 bend, out Vector3 foot) {
        Vector3 d = f - h;
        float length = d.magnitude, reach = l1 + l2 - 1e-3f;
        if (length > reach) {
            d *= reach / length;
            length = reach;
        }
        float a = (l1 * l1 - l2 * l2 + length * length) / (2f * length);
        float height = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - a * a));
        Vector3 u = d / length;
        Vector3 b = bend - u * Vector3.Dot(bend, u);
        b = b.sqrMagnitude > 1e-10f ? b.normalized : Perp(u);
        foot = h + d;
        return h + u * a + b * height;
    }
}
