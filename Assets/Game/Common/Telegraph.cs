using UnityEngine;

// Attack warnings. Progress 0..1 ramps the warning up so the player can read the timing:
// a disc fills in toward its edge, wedges and lines brighten, a row of dots lights up along
// its path.
public class Telegraph : MonoBehaviour
{
    LineRenderer outline;
    SpriteRenderer fill;
    // Wedges get a translucent fan so the danger zone reads at a glance
    Mesh fan;
    MeshRenderer fanRenderer;
    float fanAlpha;
    Color color;
    float radius;
    float baseWidth;
    SpriteRenderer[] dots;

    public static Telegraph Disc(Vector2 position, float radius, Color color) {
        var telegraph = Create("Telegraph Disc", color, 0.06f);
        telegraph.radius = radius;
        telegraph.transform.position = Ground.On(position);
        telegraph.outline.useWorldSpace = false;
        telegraph.outline.loop = true;
        Shapes.Circle(telegraph.outline, radius, 48);
        telegraph.fill = RuntimeArt.CreateSprite("Fill", RuntimeArt.Circle, color, Vector2.zero, 3, telegraph.transform);
        telegraph.SetProgress(0f);
        return telegraph;
    }

    public static Telegraph Wedge(Vector2 center, Vector2 direction, float radius, float angleDegrees, Color color) {
        var telegraph = Create("Telegraph Wedge", color, 0.07f);
        telegraph.radius = radius;
        var fanObject = new GameObject("Fill");
        fanObject.transform.SetParent(telegraph.transform, false);
        telegraph.fan = new Mesh { name = "Telegraph Fan" };
        fanObject.AddComponent<MeshFilter>().sharedMesh = telegraph.fan;
        telegraph.fanRenderer = fanObject.AddComponent<MeshRenderer>();
        telegraph.fanRenderer.sharedMaterial = RuntimeArt.SpriteMaterial;
        telegraph.fanRenderer.sortingOrder = 3;
        telegraph.SetWedge(center, direction, angleDegrees);
        telegraph.SetProgress(0f);
        return telegraph;
    }

    public static Telegraph Line(Vector2 from, Vector2 to, Color color, float width) {
        var telegraph = Create("Telegraph Line", color, width);
        telegraph.SetLine(from, to);
        telegraph.SetProgress(0f);
        return telegraph;
    }

    // Dots along a path (a curved swoop); place them with SetDots
    public static Telegraph Dots(int count, float dotRadius, Color color) {
        var telegraph = Create("Telegraph Dots", color, 0.01f);
        telegraph.outline.positionCount = 0;
        telegraph.dots = new SpriteRenderer[count];
        for (int i = 0; i < count; i++)
            telegraph.dots[i] = RuntimeArt.CreateSprite("Dot", RuntimeArt.Circle, color, Vector2.one * dotRadius * 2f, 4, telegraph.transform);
        telegraph.SetProgress(0f);
        return telegraph;
    }

    public void SetDots(Vector2[] points) {
        for (int i = 0; i < dots.Length && i < points.Length; i++)
            dots[i].transform.position = Ground.On(points[i]);
    }

    static Telegraph Create(string name, Color color, float width) {
        var go = new GameObject(name);
        var telegraph = go.AddComponent<Telegraph>();
        telegraph.color = color;
        telegraph.baseWidth = width;
        telegraph.outline = go.AddComponent<LineRenderer>();
        telegraph.outline.sharedMaterial = RuntimeArt.SpriteMaterial;
        telegraph.outline.alignment = LineAlignment.TransformZ;
        telegraph.outline.widthMultiplier = width;
        telegraph.outline.sortingOrder = 4;
        telegraph.outline.numCapVertices = 2;
        return telegraph;
    }

    public void SetWedge(Vector2 center, Vector2 direction, float angleDegrees) {
        const int segments = 16;
        // Points are world XY; the telegraph object carries the floor's height
        outline.useWorldSpace = false;
        transform.position = new Vector3(0f, 0f, Ground.ZAt(center));
        Shapes.Wedge(outline, center, direction, radius, angleDegrees, segments);
        if (fan == null)
            return;
        // Same points as the outline (world space; the telegraph object sits at the origin)
        var vertices = new Vector3[segments + 2];
        var colors = new Color[vertices.Length];
        var triangles = new int[segments * 3];
        for (int i = 0; i < vertices.Length; i++)
            vertices[i] = outline.GetPosition(i);
        for (int i = 0; i < segments; i++) {
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = i + 2;
            triangles[i * 3 + 2] = i + 1;
        }
        Color inside = color;
        inside.a = fanAlpha;
        for (int i = 0; i < colors.Length; i++)
            colors[i] = inside;
        fan.Clear();
        fan.vertices = vertices;
        fan.colors = colors;
        fan.triangles = triangles;
    }

    public void SetLine(Vector2 from, Vector2 to) {
        outline.useWorldSpace = false;
        transform.position = new Vector3(0f, 0f, Ground.ZAt(from));
        outline.positionCount = 2;
        outline.SetPosition(0, from);
        outline.SetPosition(1, to);
    }

    public void SetProgress(float t) {
        t = Mathf.Clamp01(t);
        Color edge = color;
        edge.a = color.a * Mathf.Lerp(0.35f, 1f, t);
        outline.startColor = edge;
        outline.endColor = edge;
        outline.widthMultiplier = baseWidth * Mathf.Lerp(0.6f, 1.3f, t);
        if (fan != null) {
            fanAlpha = color.a * Mathf.Lerp(0.14f, 0.42f, t);
            var colors = fan.colors;
            Color inside = color;
            inside.a = fanAlpha;
            for (int i = 0; i < colors.Length; i++)
                colors[i] = inside;
            fan.colors = colors;
        }
        if (dots != null) {
            // The path lights up from its start
            for (int i = 0; i < dots.Length; i++) {
                Color dot = color;
                dot.a = color.a * ((i + 0.5f) / dots.Length < t ? 1f : 0.4f);
                dots[i].color = dot;
            }
        }
        if (fill != null) {
            Color inside = color;
            inside.a = color.a * Mathf.Lerp(0.16f, 0.45f, t);
            fill.color = inside;
            fill.transform.localScale = Vector3.one * radius * 2f * t;
        }
    }

    public void Remove() {
        if (this != null)
            Destroy(gameObject);
    }

    void OnDestroy() {
        if (fan != null)
            Destroy(fan);
    }
}
