using UnityEngine;

// A warning sign on a post: an amber triangle with a "!" (drawn into a small texture here, so it
// needs no art), standing in the world like the other upright props. The tutorial puts one at the
// near end of the checkpoint bridge, where the sentry pipes' shots come down the deck; its text
// shows on the sign plate when the player stands by it (TutorialDirector).
public static class DangerSign
{
    const int Size = 16;
    static Sprite plate, post;

    public static GameObject Create(Transform parent, Vector3 world) {
        var root = new GameObject("Danger Sign");
        root.transform.SetParent(parent, false);
        root.transform.position = world;
        Transform frame = View.CreateUprightFrame(root.transform, 0f, "Sign");
        var stick = new GameObject("Post").AddComponent<SpriteRenderer>();
        stick.transform.SetParent(frame, false);
        stick.sprite = Post();
        stick.color = Faceplate.Br1;
        stick.transform.localPosition = new Vector3(0f, 0.55f, 0f);
        stick.transform.localScale = new Vector3(0.08f, 1.1f, 1f);
        var sign = new GameObject("Plate").AddComponent<SpriteRenderer>();
        sign.transform.SetParent(frame, false);
        sign.sprite = Plate();
        sign.sortingOrder = 1;
        sign.transform.localPosition = new Vector3(0f, 1.38f, 0f);
        return root;
    }

    static Sprite Post() {
        if (post != null) return post;
        var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        post = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        return post;
    }

    // 16 px across, 0.75 m in the world
    static Sprite Plate() {
        if (plate != null) return plate;
        var tex = new Texture2D(Size, Size) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color clear = new Color(0f, 0f, 0f, 0f), rim = Faceplate.Tw0, fill = Faceplate.Br5, mark = Faceplate.Tw0;
        for (int y = 0; y < Size; y++) {
            int r = Size - 1 - y;                       // rows from the apex down
            for (int x = 0; x < Size; x++) {
                float off = Mathf.Abs(x - 7.5f);
                bool inside = r >= 1 && r <= 14 && off <= (r - 1) * 0.5f + 0.6f;
                bool inner = r >= 4 && r <= 12 && off <= (r - 4) * 0.5f + 0.4f;
                bool bang = (x == 7 || x == 8) && ((r >= 6 && r <= 9) || r == 11);
                tex.SetPixel(x, y, !inside ? clear : !inner ? rim : bang ? mark : fill);
            }
        }
        tex.Apply();
        plate = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size / 0.75f);
        return plate;
    }
}
