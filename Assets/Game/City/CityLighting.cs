using System.Collections.Generic;
using UnityEngine;

// Pushes one room's look (tier lighting, fog, point lights) to the shader globals the city
// shaders read, and aims the scene's directional light so its shadow map matches the tier's
// sun. Only one room is lit at a time: the one the player is in.
public static class CityLighting
{
    const int MaxLights = 32;
    static readonly Vector4[] positions = new Vector4[MaxLights];
    static readonly Vector4[] colours = new Vector4[MaxLights];
    static readonly Vector4[] baseColours = new Vector4[MaxLights];
    static readonly bool[] flickers = new bool[MaxLights];
    static int count;
    static Light sun;

    // Set while something other than a voxel room owns the look (the generated city)
    public static bool External;

    public static void Apply(CityKit kit, TierLook look, Transform room, IList<RoomLayout.PointLight> lights) {
        Shader.SetGlobalTexture("_CityAtlas", kit.Atlas);
        Shader.SetGlobalTexture("_CityLut", kit.LutFor(look.palette));
        Shader.SetGlobalVector("_CityRamp", new Vector4(look.rampK, look.rampBias, look.tint, look.aoMin));
        Shader.SetGlobalVector("_CityAmbient", look.ambient);
        Shader.SetGlobalVector("_CitySunColor", look.sunColor);
        Vector3 toSun = room.TransformDirection(RoomLayout.ToLocal(look.sunDirection)).normalized;
        Shader.SetGlobalVector("_CitySunDir", toSun);
        // Palette-space values: pass the raw numbers, not Unity's linearised colours
        Shader.SetGlobalVector("_CityFogColor", new Vector4(look.fogColor.r, look.fogColor.g, look.fogColor.b, 1f));
        Shader.SetGlobalVector("_CityFogA", new Vector4(look.fogBase, look.fogHeight, look.fogHeightScale, look.fogMax));
        Shader.SetGlobalVector("_CityFogB", new Vector4(look.fogDepth, look.fogDepthScale, look.floodHeight, 0f));
        Shader.SetGlobalVector("_CityOrigin", room.position);
        Shader.SetGlobalVector("_CityFogOrigin", room.position);
        if (PixelView.For(Camera.main) == null) {
            // No pixel camera (scene view, tests): anchor the dither to the game's view axes
            Shader.SetGlobalVector("_CityCamRight", View.CameraRotation * Vector3.right);
            Shader.SetGlobalVector("_CityCamUp", View.CameraRotation * Vector3.up);
            Shader.SetGlobalFloat("_CityPixelsPerMetre", PixelView.PixelsPerMetre);
        }

        count = Mathf.Min(MaxLights, lights != null ? lights.Count : 0);
        for (int i = 0; i < count; i++) {
            RoomLayout.PointLight light = lights[i];
            Vector3 world = room.TransformPoint(RoomLayout.ToLocal(light.position));
            positions[i] = new Vector4(world.x, world.y, world.z, Mathf.Max(0.1f, light.radius));
            baseColours[i] = light.color * light.intensity;
            colours[i] = baseColours[i];
            flickers[i] = light.flicker;
        }
        Push();

        if (sun == null) {
            foreach (Light candidate in Object.FindObjectsOfType<Light>()) {
                if (candidate.type == LightType.Directional) {
                    sun = candidate;
                    break;
                }
            }
        }
        if (sun != null) {
            // Never quite level, so the shadow map stays usable for low dawn suns
            Vector3 direction = -toSun;
            sun.transform.rotation = Quaternion.LookRotation(direction, Mathf.Abs(direction.y) > 0.99f ? Vector3.right : Vector3.up);
        }
        PixelView.SetSky(look.sky);
    }

    // Scenes without a voxel room (the lit-cube demo scenes) still have actor models in them:
    // give the city shaders a neutral look, lit from the scene's own key light
    public static void ApplyFallback() {
        if (VoxelRoom.Active != null || External)
            return;
        CityKit kit = CityKit.Default;
        if (kit == null)
            return;
        var look = new TierLook();
        Shader.SetGlobalTexture("_CityAtlas", kit.Atlas);
        Shader.SetGlobalTexture("_CityLut", kit.LutFor(look.palette));
        Shader.SetGlobalVector("_CityRamp", new Vector4(look.rampK, look.rampBias, look.tint, look.aoMin));
        Shader.SetGlobalVector("_CityAmbient", look.ambient);
        Shader.SetGlobalVector("_CitySunColor", look.sunColor);
        Vector3 toSun = RoomLayout.ToLocal(look.sunDirection).normalized;
        foreach (Light candidate in Object.FindObjectsOfType<Light>()) {
            if (candidate.type == LightType.Directional) {
                toSun = -candidate.transform.forward;
                break;
            }
        }
        Shader.SetGlobalVector("_CitySunDir", toSun);
        Shader.SetGlobalVector("_CityFogColor", Vector4.zero);
        Shader.SetGlobalVector("_CityFogA", Vector4.zero);
        Shader.SetGlobalVector("_CityFogB", new Vector4(0f, 0f, -100f, 0f));
        Shader.SetGlobalVector("_CityOrigin", Vector4.zero);
        Shader.SetGlobalVector("_CityFogOrigin", Vector4.zero);
        if (PixelView.For(Camera.main) == null) {
            Shader.SetGlobalVector("_CityCamRight", View.CameraRotation * Vector3.right);
            Shader.SetGlobalVector("_CityCamUp", View.CameraRotation * Vector3.up);
            Shader.SetGlobalFloat("_CityPixelsPerMetre", PixelView.PixelsPerMetre);
        }
        count = 0;
        Push();
    }

    static void Push() {
        Shader.SetGlobalVectorArray("_CityLightPos", positions);
        Shader.SetGlobalVectorArray("_CityLightCol", colours);
        Shader.SetGlobalFloat("_CityLightCount", count);
    }

    // Lamps marked as flickering waver a little; `light01(i)` lets callers match their glows
    public static void Flicker(float time) {
        bool any = false;
        for (int i = 0; i < count; i++) {
            if (!flickers[i])
                continue;
            colours[i] = baseColours[i] * FlickerAmount(i, time);
            any = true;
        }
        if (any)
            Shader.SetGlobalVectorArray("_CityLightCol", colours);
    }

    public static float FlickerAmount(int index, float time) =>
        0.78f + 0.22f * Mathf.PerlinNoise(time * 7f + index * 13.7f, index * 3.1f);
}
