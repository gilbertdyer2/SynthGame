using UnityEngine;

// A touch of perspective for the orthographic view: everything is pushed sideways on screen, away
// from the middle, in proportion to how high it stands above the floor the camera follows.
// Tall facades lean outward as they slide past and drops below the floor pull inward, so the
// city reads as having depth, while the floor you stand on (and so colliders, decals and aim)
// stays exactly where it is. It is drawn only: the city shaders (CityLean.hlsl) move vertices,
// lighting, shadows and gameplay keep the true positions. PixelView sets it every frame from
// the player's setting (GameSettings.Depth); Remove maps a point seen on screen back (mouse aim).
public static class DepthLean
{
    // Where the lean is measured from: the view's centre, the screen's right axis and the floor
    // height that doesn't move; strength = sideways metres per metre of height per metre from
    // the centre (0 = off)
    public struct State
    {
        public Vector3 centre;
        public Vector3 right;
        public float referenceHeight;
        public float strength;

        public bool Active => strength != 0f;
    }

    public static State Current { get; private set; }

    static readonly int LeanId = Shader.PropertyToID("_CityLean");
    static readonly int LeanAxisId = Shader.PropertyToID("_CityLeanAxis");

    public static void Set(State state) {
        Current = state;
        Shader.SetGlobalVector(LeanId, new Vector4(state.centre.x, state.centre.y, state.centre.z, state.strength));
        Shader.SetGlobalVector(LeanAxisId, new Vector4(state.right.x, state.right.y, state.right.z, state.referenceHeight));
    }

    public static void Off() => Set(default);

    // Where a world point is drawn (same formula as CityLean in CityLean.hlsl)
    public static Vector3 Apply(Vector3 world, State s) {
        if (!s.Active)
            return world;
        float height = -world.z - s.referenceHeight;
        float along = Vector3.Dot(world - s.centre, s.right);
        return world + s.right * (s.strength * height * along);
    }

    // The world point drawn at `drawn`, given the height it stands at (the inverse of Apply for
    // points of one height: along the screen's right axis the lean is a scale about the centre)
    public static Vector3 Remove(Vector3 drawn, State s) {
        if (!s.Active)
            return drawn;
        float k = s.strength * (-drawn.z - s.referenceHeight);
        float along = Vector3.Dot(drawn - s.centre, s.right);
        float scale = Mathf.Max(0.05f, 1f + k);
        return drawn - s.right * (along - along / scale);
    }

    public static Vector3 Apply(Vector3 world) => Apply(world, Current);
    public static Vector3 Remove(Vector3 drawn) => Remove(drawn, Current);
}
