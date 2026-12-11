using UnityEngine;
using UnityEngine.Rendering;

// A kit sprite stood in the world by code (the tutorial's props: bookcases, bells, targets, cards):
// the same upright quad StretchWorld uses for a stretch's own sprites, but one whose sprite can be
// swapped (damage states) and that can hang from a point instead of standing on one.
public static class KitProp
{
    // Stands (or hangs) `sprite` at a world point; the returned renderer's transform is the quad
    public static MeshRenderer Create(CityKit kit, string sprite, Transform parent, Vector3 world, bool hanging = false) {
        var go = new GameObject(sprite);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = StretchWorld.SpriteQuad;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.On;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        go.transform.rotation = View.UprightRotation;
        go.transform.position = world;
        Show(renderer, kit, sprite);
        if (hanging)
            go.transform.position = world - View.Up * go.transform.localScale.y;
        return renderer;
    }

    // Swaps the sprite (its foot stays where it is)
    public static void Show(MeshRenderer renderer, CityKit kit, string sprite) {
        int index = kit.SpriteIndex(sprite);
        if (index < 0) index = kit.SpriteIndex("rk/crate");
        if (index < 0) return;
        Vector2 size = VoxelRoom.SpriteSize(kit.sprites[index]);
        renderer.sharedMaterial = kit.SpriteMaterial(index);
        renderer.transform.localScale = new Vector3(size.x, size.y, 1f);
    }

    public static Vector2 Size(CityKit kit, string sprite) {
        int index = kit.SpriteIndex(sprite);
        return index >= 0 ? VoxelRoom.SpriteSize(kit.sprites[index]) : Vector2.one;
    }
}
