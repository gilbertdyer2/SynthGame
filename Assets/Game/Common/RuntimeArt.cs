using UnityEngine;

// Placeholder art generated at runtime, so effects and telegraphs need no assets
public static class RuntimeArt
{
    static Sprite circle;
    static Sprite square;
    static Material spriteMaterial;
    static Material sceneryMaterial;

    // Soft-edged white disc, 1 world unit across
    public static Sprite Circle {
        get {
            if (circle == null) {
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                float center = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++) {
                    for (int x = 0; x < size; x++) {
                        float d = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center)) / center;
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 6f)));
                    }
                }
                texture.Apply();
                circle = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            }
            return circle;
        }
    }

    // White square, 1 world unit across
    public static Sprite Square {
        get {
            if (square == null) {
                var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                var pixels = new Color[16];
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = Color.white;
                texture.SetPixels(pixels);
                texture.Apply();
                square = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            }
            return square;
        }
    }

    public static Material SpriteMaterial {
        get {
            if (spriteMaterial == null)
                spriteMaterial = new Material(Shader.Find("Sprites/Default"));
            return spriteMaterial;
        }
    }

    // Like SpriteMaterial, but leans with the buildings (DepthLean): lines and meshes that hang
    // off the scenery (wires, veils). Not for SpriteRenderers.
    public static Material SceneryMaterial {
        get {
            if (sceneryMaterial == null) {
                var shader = Resources.Load<Shader>("SynthGame/LeanSprite");
                if (shader == null || !shader.isSupported)
                    return SpriteMaterial;
                sceneryMaterial = new Material(shader) { name = "Scenery (lean)", hideFlags = HideFlags.HideAndDontSave };
            }
            return sceneryMaterial;
        }
    }

    public static SpriteRenderer CreateSprite(string name, Sprite sprite, Color color, Vector2 size, int order, Transform parent = null) {
        var go = new GameObject(name);
        if (parent != null)
            go.transform.SetParent(parent, false);
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.sortingOrder = order;
        return renderer;
    }

    public static LineRenderer CreateLine(string name, Color color, float width, int order, Transform parent = null) {
        var go = new GameObject(name);
        if (parent != null)
            go.transform.SetParent(parent, false);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = SpriteMaterial;
        line.useWorldSpace = true;
        line.widthMultiplier = width;
        line.startColor = color;
        line.endColor = color;
        line.sortingOrder = order;
        line.numCapVertices = 2;
        // Lie flat on the ground plane instead of facing the tilted camera
        line.alignment = LineAlignment.TransformZ;
        return line;
    }

    static MaterialPropertyBlock colorBlock;

    // Tints a sprite, or a mesh using a lit placeholder material, without new material instances
    public static void SetColor(Renderer renderer, Color color) {
        if (renderer is SpriteRenderer sprite) {
            sprite.color = color;
            return;
        }
        colorBlock ??= new MaterialPropertyBlock();
        renderer.GetPropertyBlock(colorBlock);
        colorBlock.SetColor("_BaseColor", color);
        colorBlock.SetColor("_Color", color);
        renderer.SetPropertyBlock(colorBlock);
    }
}
