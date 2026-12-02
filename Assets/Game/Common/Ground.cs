using UnityEngine;

// Walkable height. Gameplay stays on the XY plane (2D physics, nav, aim); the floor under a ground
// point can be raised, and this is where everything that is drawn asks how high: actors stand on it,
// shots fly above it, decals lie on it. Flat (height 0) unless a level registers a provider (the
// generated city stretch does, with its WalkMap). Height is metres up; the world's Z is -height.
public static class Ground
{
    static System.Func<Vector2, float> provider;
    static Object owner;

    public static bool Flat => provider == null;

    // Registers the height function of a level; `who` clears it again with Clear(who)
    public static void SetProvider(Object who, System.Func<Vector2, float> heightAt) {
        owner = who;
        provider = heightAt;
    }

    public static void Clear(Object who) {
        if (owner == who) {
            owner = null;
            provider = null;
        }
    }

    public static float HeightAt(Vector2 ground) => provider != null ? provider(ground) : 0f;

    // Where something that ignores collisions (noclip) stands: off the walkable floor it settles on
    // the level's surfaces the way gravity would. `current` is the height it is at now.
    static System.Func<Vector2, float, float> surface;
    static Object surfaceOwner;

    public static void SetSurfaceProvider(Object who, System.Func<Vector2, float, float> surfaceAt) {
        surfaceOwner = who;
        surface = surfaceAt;
    }

    public static void ClearSurface(Object who) {
        if (surfaceOwner == who) {
            surfaceOwner = null;
            surface = null;
        }
    }

    public static float SurfaceAt(Vector2 ground, float current) => surface != null ? surface(ground, current) : HeightAt(ground);

    // World Z of the floor under a ground point
    public static float ZAt(Vector2 ground) => -HeightAt(ground);

    // A point on the floor (optionally lifted)
    public static Vector3 On(Vector2 ground, float lift = 0f) => new Vector3(ground.x, ground.y, -(HeightAt(ground) + lift));
}
