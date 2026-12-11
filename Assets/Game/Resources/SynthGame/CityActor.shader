// Actor models (enemies, enemy shots): rigid part meshes built by ActorDraw, lit with the
// palette-ramp model in CityRamp.hlsl like the rooms they stand in. The vertex colour is the
// material: r = palette index, g = specular, b = patina amount, a = flags (1 unlit, 2 inside
// face of a bell). On top of the room lighting actors get a key light from the camera's side
// (so they read whatever the room's sun does), a specular step for polished metal, a soft
// rim, darker bell interiors, green patina in blocky cells fixed to each part,
// and two steps of darkening where a nearer part overlaps (from _ActorDepthTex, which the
// pixel view renders before the opaques; see ActorOutline.cs, which also draws the outline).
Shader "SynthGame/CityActor"
{
    Properties
    {
        _Flash ("Hit flash", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "CityRamp.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _Flash;
        CBUFFER_END

        TEXTURE2D(_ActorDepthTex);
        float4 _ActorDepthTex_TexelSize;
        float _ActorDepthOn;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
        };

        // Device depth to metres along the (orthographic) view
        float ActorEyeDepth(float raw)
        {
        #if UNITY_REVERSED_Z
            raw = 1.0 - raw;
        #endif
            return lerp(_ProjectionParams.y, _ProjectionParams.z, raw);
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                nointerpolation half4 data : COLOR;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = CityLeanClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.data = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                int index = (int)(i.data.r * 255.0 + 0.5);
                float spec = i.data.g;
                float patina = i.data.b;
                int flags = (int)(i.data.a * 255.0 + 0.5);
                bool unlit = (flags & 1) != 0, inner = (flags & 2) != 0;
                // The hit flash: the whole silhouette goes pale for a moment
                float3 flash = SRGBToLinear(float3(0.886, 0.894, 0.925));

                if (unlit)
                {
                    float3 flat = SRGBToLinear(LOAD_TEXTURE2D(_CityLut, int2(8, index)).rgb);
                    return half4(lerp(flat, flash, _Flash), 1);
                }

                float3 normal = normalize(i.normalWS);
                float up = -normal.z;
                float height = -i.positionWS.z;
                float bonus = 0;

                if (patina > 0.01)
                {
                    // Verdigris in cells fixed to the part; more of it low down and underneath
                    float3 q = i.positionOS;
                    float a = CityHash((int)floor(q.x * 6 + 64), (int)floor(q.y * 6 + 64), (int)floor(q.z * 6 + 64));
                    float b = CityHash((int)floor(q.x * 12 + 64), (int)floor(q.y * 12 + 64), (int)floor(q.z * 12 + 95));
                    float n = a * 0.6 + b * 0.4;
                    if (n > 1.06 - patina * 0.5 - (height < 0.7 ? 0.1 : 0.0) - (up < -0.2 ? 0.1 : 0.0))
                    {
                        index = CITY_MO3;
                        spec = 0.1;
                        bonus += 1;
                    }
                    else if (b > 0.86)
                        bonus -= 1;
                }

                if (_ActorDepthOn > 0.5)
                {
                    // A nearer part of an actor right next to this pixel: sit two steps darker
                    int2 p = (int2)i.positionCS.xy;
                    int2 last = (int2)_ActorDepthTex_TexelSize.zw - 1;
                    float here = ActorEyeDepth(i.positionCS.z) - 0.2;
                    float nearest = min(
                        min(ActorEyeDepth(LOAD_TEXTURE2D(_ActorDepthTex, clamp(p + int2(1, 0), 0, last)).r),
                            ActorEyeDepth(LOAD_TEXTURE2D(_ActorDepthTex, clamp(p - int2(1, 0), 0, last)).r)),
                        min(ActorEyeDepth(LOAD_TEXTURE2D(_ActorDepthTex, clamp(p + int2(0, 1), 0, last)).r),
                            ActorEyeDepth(LOAD_TEXTURE2D(_ActorDepthTex, clamp(p - int2(0, 1), 0, last)).r)));
                    if (nearest < here)
                        bonus -= 2;
                }

                // Rooms are lit from the side or from behind (low evening and dawn suns), which
                // would leave the camera's side of an actor in ambient. As on the concept sheet,
                // actors also take the tier's sun colour from a key light over the camera's left
                // shoulder; the real sun still rims them, and its shadow map still dims them.
                float3 right = dot(_CityCamRight.xyz, _CityCamRight.xyz) > 0.5 ? _CityCamRight.xyz : float3(0.7071, 0.7071, 0);
                float3 camUp = dot(_CityCamUp.xyz, _CityCamUp.xyz) > 0.5 ? _CityCamUp.xyz : float3(-0.4243, 0.4243, -0.8);
                float3 toCamera = -cross(right, camUp);
                float3 away = cross(right, float3(0, 0, -1));
                float3 key = normalize(-0.5 * right - 0.45 * away + float3(0, 0, -0.74));
                float3 sunDir = _CitySunDir.xyz;
                float shadow = CitySunShadow(i.positionWS + normal * 0.05);
                float sun = max(saturate(dot(normal, key)) * lerp(0.5, 1.0, shadow), saturate(dot(normal, sunDir)) * shadow);
                float hemi = 0.62 + 0.38 * up;
                float3 light = _CityAmbient.rgb * hemi + _CitySunColor.rgb * sun * (inner ? 0.35 : 1.0) * (spec > 0.5 ? 0.9 : 1.0)
                    + CityPointLights(i.positionWS, normal, 0, 1);
                if (inner)
                    light *= 0.5;
                else
                {
                    if (spec > 0)
                    {
                        float nh = dot(normal, normalize(key + toCamera));
                        if (nh > 0)
                            light += (_CitySunColor.rgb + _CityAmbient.rgb * 0.6) * (pow(nh, 26) * spec * 2.3 * (0.2 + 0.8 * shadow));
                    }
                    float fresnel = 1 - max(0, dot(normal, toCamera));
                    light += _CityAmbient.rgb * (fresnel * fresnel * fresnel * 0.5 * (0.35 + 0.65 * max(0, up)));
                }

                float3 colour = CityShade(index, light, bonus, i.positionWS);
                return half4(lerp(colour, flash, _Flash), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float4 vert(Attributes v) : SV_POSITION
            {
                return CityShadowClip(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS));
            }

            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float4 vert(Attributes v) : SV_POSITION { return CityLeanClip(TransformObjectToWorld(v.positionOS.xyz)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        // Depth of actors only, into _ActorDepthTex: the source of the outline and of the
        // darkening where parts overlap
        Pass
        {
            Name "ActorDepth"
            Tags { "LightMode" = "ActorDepth" }
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float4 vert(Attributes v) : SV_POSITION { return CityLeanClip(TransformObjectToWorld(v.positionOS.xyz)); }
            float4 frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }
    }
}
