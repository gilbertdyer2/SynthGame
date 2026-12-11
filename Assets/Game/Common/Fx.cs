using UnityEngine;

// Fire-and-forget placeholder effects: particle bursts, expanding rings, afterimages
public static class Fx
{
    // Burst particles pop at about chest height, standing up to face the camera
    const float BurstHeight = 0.5f;

    public static void Burst(Vector2 position, Color color, int count, float speed, float size, float lifetime) {
        for (int i = 0; i < count; i++) {
            float angle = (i + Random.value * 0.6f) / count * Mathf.PI * 2f;
            Vector2 velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed * Random.Range(0.6f, 1.2f);
            var sprite = RuntimeArt.CreateSprite("Fx Particle", RuntimeArt.Circle, color, Vector2.one * size * Random.Range(0.7f, 1.3f), 40);
            sprite.transform.position = View.Lift(position, BurstHeight);
            View.Stand(sprite.transform);
            var fade = sprite.gameObject.AddComponent<FxFade>();
            fade.Init(lifetime * Random.Range(0.8f, 1.2f), velocity, 0.2f, shrink: true);
        }
    }

    // A blast of air: pale puffs thrown down a cone
    public static void Gust(Vector2 origin, Vector2 direction, float range, float halfAngleDegrees, Color color, float speed = 11f) {
        const int count = 22;
        for (int i = 0; i < count; i++) {
            float angle = Random.Range(-halfAngleDegrees, halfAngleDegrees) * Mathf.Deg2Rad;
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            Vector2 heading = new Vector2(direction.x * c - direction.y * s, direction.x * s + direction.y * c);
            float pace = speed * Random.Range(0.55f, 1.05f);
            var sprite = RuntimeArt.CreateSprite("Fx Puff", RuntimeArt.Circle, color, Vector2.one * Random.Range(0.3f, 0.6f), 40);
            sprite.transform.position = View.Lift(origin + heading * Random.Range(0f, 0.8f), Random.Range(0.8f, 1.4f));
            View.Stand(sprite.transform);
            sprite.gameObject.AddComponent<FxFade>().Init(range / speed * Random.Range(0.7f, 1f), heading * pace, 1f, shrink: true);
        }
    }

    // Steam venting: pale puffs that drift up the screen and thin out
    public static void Steam(Vector2 position, float height, int count, float spread = 0.4f) {
        for (int i = 0; i < count; i++) {
            var sprite = RuntimeArt.CreateSprite("Fx Steam", RuntimeArt.Circle, new Color(0.9f, 0.9f, 0.94f, 0.5f), Vector2.one * Random.Range(0.22f, 0.42f), 40);
            sprite.transform.position = View.Lift(position + Random.insideUnitCircle * spread, height + Random.Range(-0.25f, 0.25f));
            View.Stand(sprite.transform);
            Vector2 drift = View.ScreenUp2D * Random.Range(0.7f, 1.3f) + Random.insideUnitCircle * 0.25f;
            sprite.gameObject.AddComponent<FxFade>().Init(Random.Range(0.6f, 1f), drift, 0.5f);
        }
    }

    // A ring that grows from 0 to radius and fades out (shockwaves, spawn pops)
    public static void Ring(Vector2 position, float radius, Color color, float lifetime, float width = 0.12f) {
        var line = RuntimeArt.CreateLine("Fx Ring", color, width, 35);
        line.loop = true;
        line.useWorldSpace = false;
        line.transform.position = Ground.On(position);
        Shapes.Circle(line, 1f, 40);
        var fade = line.gameObject.AddComponent<FxFade>();
        fade.Init(lifetime, Vector2.zero, 1f);
        fade.GrowTo(radius);
    }

    // Fading copy of a sprite at its current pose (dash afterimages)
    public static void Ghost(SpriteRenderer source, Color tint, float lifetime) {
        if (source == null)
            return;
        var ghost = RuntimeArt.CreateSprite("Fx Ghost", source.sprite, tint, Vector2.one, source.sortingOrder - 1);
        ghost.flipX = source.flipX;
        ghost.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        ghost.transform.localScale = source.transform.lossyScale;
        ghost.gameObject.AddComponent<FxFade>().Init(lifetime, Vector2.zero, 1f);
    }
}

public static class Shapes
{
    public static void Circle(LineRenderer line, float radius, int segments) {
        line.positionCount = segments;
        for (int i = 0; i < segments; i++) {
            float angle = i * Mathf.PI * 2f / segments;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
        }
    }

    // Pie-slice outline: center -> arc -> center
    public static void Wedge(LineRenderer line, Vector2 center, Vector2 direction, float radius, float angleDegrees, int segments) {
        line.loop = true;
        line.positionCount = segments + 2;
        float baseAngle = Mathf.Atan2(direction.y, direction.x);
        float half = angleDegrees * 0.5f * Mathf.Deg2Rad;
        line.SetPosition(0, center);
        for (int i = 0; i <= segments; i++) {
            float angle = baseAngle - half + 2f * half * i / segments;
            line.SetPosition(i + 1, center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
        }
    }
}

// Drifts, fades (and optionally grows) a sprite or line, then destroys it
public class FxFade : MonoBehaviour
{
    float lifetime;
    float age;
    Vector2 velocity;
    float drag;
    float growTo = -1f;
    bool shrink;
    SpriteRenderer sprite;
    LineRenderer line;
    Color startColor;
    Vector3 startScale;

    public void Init(float life, Vector2 startVelocity, float velocityDrag, bool shrink = false) {
        this.shrink = shrink;
        lifetime = Mathf.Max(0.01f, life);
        velocity = startVelocity;
        drag = velocityDrag;
        sprite = GetComponent<SpriteRenderer>();
        line = GetComponent<LineRenderer>();
        startColor = sprite != null ? sprite.color : line != null ? line.startColor : Color.white;
        startScale = transform.localScale;
    }

    public void GrowTo(float scale) {
        growTo = scale;
        transform.localScale = Vector3.one * 0.05f;
    }

    void Update() {
        age += Time.deltaTime;
        float t = age / lifetime;
        if (t >= 1f) {
            Destroy(gameObject);
            return;
        }

        transform.position += (Vector3)(velocity * Time.deltaTime);
        velocity *= Mathf.Pow(drag, Time.deltaTime);

        if (growTo > 0f)
            transform.localScale = Vector3.one * Mathf.Lerp(0.05f, growTo, 1f - (1f - t) * (1f - t));
        else if (shrink)
            transform.localScale = startScale * (1f - t * 0.6f);

        Color color = startColor;
        color.a *= 1f - t * t;
        if (sprite != null)
            sprite.color = color;
        if (line != null) {
            line.startColor = color;
            line.endColor = color;
        }
    }
}
