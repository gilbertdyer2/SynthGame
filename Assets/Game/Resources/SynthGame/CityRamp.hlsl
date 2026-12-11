// Shared by CityBlock and CitySprite: the lookbook's palette-ramp lighting.
// Textures hold palette indices, not colours. Lighting (ambient x occlusion + sun x shadow +
// point lights) is reduced to a brightness, the brightness to a number of steps along the
// texel's palette ramp (with a Bayer dither between steps), and the light's colour only
// tints the result. Fog is quantised the same way. All tier values are shader globals set by
// CityLighting; they are the lookbook's numbers and work in palette (sRGB) space.
#ifndef CITY_RAMP_INCLUDED
#define CITY_RAMP_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "CityLean.hlsl"

#define CITY_MAX_LIGHTS 32
// Palette indices used by overlays (moss ramp)
#define CITY_MO1 16
#define CITY_MO2 17
#define CITY_MO3 18
#define CITY_MO4 19
// Snow on the ground (co5 / tw7)
#define CITY_CO5 26
#define CITY_TW7 7

TEXTURE2D(_CityAtlas);
TEXTURE2D(_CityLut);

float4 _CityRamp;        // k, bias, tint, aoMin
float4 _CityAmbient;
float4 _CitySunColor;
float4 _CitySunDir;      // towards the sun, world space
float4 _CityFogColor;
float4 _CityFogA;        // base, height, heightScale, max
float4 _CityFogB;        // depth, depthScale, floodHeight, unused
float4 _CityOrigin;      // room origin, world space (vines, flood line)
float4 _CityFogOrigin;   // where fog is measured from: the room's origin, or the room you are in (generated city)
float4 _CityCamRight;
float4 _CityCamUp;
float _CityPixelsPerMetre;
float4 _CityLightPos[CITY_MAX_LIGHTS];   // xyz world, w radius
float4 _CityLightCol[CITY_MAX_LIGHTS];   // rgb x intensity
float _CityLightCount;
float4 _CityInteriorRect;     // world xy min / max of the interior the player is in
float4 _CityInteriorParams;   // height min, height max, steps darker outside it (0 = off), unused
float4 _CityWeather;          // snow amount, wet (1), unused, unused

static const float CITY_BAYER[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

// Dither threshold for the pixel this fragment falls on. The pixel grid is anchored to the
// world (the camera only moves in whole pixels), so the pattern doesn't crawl when scrolling.
// Measured where the point is drawn (depth lean), so it stays on the screen's pixel grid.
float CityBayer(float3 positionWS)
{
    positionWS = CityLean(positionWS);
    float scale = _CityPixelsPerMetre > 0.0 ? _CityPixelsPerMetre : 22.627417;
    float3 right = dot(_CityCamRight.xyz, _CityCamRight.xyz) > 0.5 ? _CityCamRight.xyz : float3(0.7071, 0.7071, 0);
    float3 up = dot(_CityCamUp.xyz, _CityCamUp.xyz) > 0.5 ? _CityCamUp.xyz : float3(-0.4243, 0.4243, -0.8);
    int2 p = int2(floor(float2(dot(positionWS, right), dot(positionWS, up)) * scale));
    return (CITY_BAYER[((p.y & 3) << 2) | (p.x & 3)] + 0.5) / 16.0;
}

// The lookbook's integer hash and value noise (same bits as the JavaScript)
float CityHash(int a, int b, int c)
{
    uint h = ((uint)a * 374761393u) ^ ((uint)b * 668265263u) ^ ((uint)(c + 1) * 1274126177u);
    h = (h ^ (h >> 13)) * 1103515245u;
    h ^= h >> 16;
    return h / 4294967296.0;
}

float CityNoise(float x, float y, int s)
{
    float xi = floor(x), yi = floor(y), xf = x - xi, yf = y - yi;
    float a = CityHash((int)xi, (int)yi, s), b = CityHash((int)xi + 1, (int)yi, s);
    float c = CityHash((int)xi, (int)yi + 1, s), d = CityHash((int)xi + 1, (int)yi + 1, s);
    float u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
    return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
}

float CitySunShadow(float3 positionWS)
{
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    return MainLightRealtimeShadow(TransformWorldToShadowCoord(positionWS));
#else
    return 1.0;
#endif
}

// Sum of the room's point lights. wrap = 0 for hard surfaces; sprites wrap the light round.
float3 CityPointLights(float3 positionWS, float3 normalWS, float wrap, float occlusion)
{
    float3 sum = 0;
    int count = (int)min(_CityLightCount, CITY_MAX_LIGHTS);
    for (int i = 0; i < count; i++)
    {
        float3 v = _CityLightPos[i].xyz - positionWS;
        float radius = _CityLightPos[i].w;
        float d2 = dot(v, v), d = sqrt(d2) + 1e-6;
        if (d > radius * 2.6)
            continue;
        float facing = dot(v, normalWS) / d;
        facing = lerp(facing, 0.6 + 0.4 * facing, wrap);
        if (facing <= 0)
            continue;
        float f = facing / (1 + d2 / (radius * radius) * 3) * (1 - d / (radius * 2.6)) * occlusion;
        sum += _CityLightCol[i].rgb * f;
    }
    return sum;
}

// Light -> ramp steps -> palette colour -> tint -> fog. `index` is the texel's palette index,
// `bonus` extra steps for this face (lifted tops, lit edges, grime). Returns a linear colour.
half3 CityShade(int index, float3 light, float bonus, float3 positionWS)
{
    float bayer = CityBayer(positionWS);
    if (_CityInteriorParams.z > 0.001)
    {
        // Inside a building: the world outside it sinks into shadow
        float h = -positionWS.z;
        bool inside = positionWS.x >= _CityInteriorRect.x && positionWS.x <= _CityInteriorRect.z
                   && positionWS.y >= _CityInteriorRect.y && positionWS.y <= _CityInteriorRect.w
                   && h >= _CityInteriorParams.x && h <= _CityInteriorParams.y;
        if (!inside)
            bonus -= floor(_CityInteriorParams.z + bayer);
    }
    float lum = max(0.04, dot(light, float3(0.3, 0.5, 0.2)));
    float steps = clamp(floor(log2(lum) * _CityRamp.x + _CityRamp.y + bayer), -5, 2) + bonus;
    float4 ramp = LOAD_TEXTURE2D(_CityLut, int2((int)clamp(steps + 8, 0, 15), index));
    float3 colour;
    if (ramp.a > 0.5)
    {
        // Emissive palette entries (neon, lamp glass) ignore lighting and fog
        colour = ramp.rgb * 1.12;
    }
    else
    {
        float tint = _CityRamp.z;
        colour = ramp.rgb * (1 - tint + tint * light / lum);
        float3 local = positionWS - _CityFogOrigin.xyz;
        float height = -local.z, depth = local.x - local.y;
        float fog = clamp(_CityFogA.x + (_CityFogA.y - height) * _CityFogA.z + (_CityFogB.x - depth) * _CityFogB.y, 0, _CityFogA.w);
        fog = floor(fog * 4 + bayer) / 4;
        colour = lerp(colour, _CityFogColor.rgb, fog);
    }
    return SRGBToLinear(saturate(colour));
}

// ---------------------------------------------------------------- shadow caster / depth

float3 _LightDirection;

float4 CityShadowClip(float3 positionWS, float3 normalWS)
{
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
#if UNITY_REVERSED_Z
    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
#else
    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
#endif
    return positionCS;
}

#endif
