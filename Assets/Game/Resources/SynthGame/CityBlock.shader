// Voxel and detail-box faces of the city rooms (see VoxelMesher for the vertex layout):
//   uv0     position inside the face's 16 x 16 tile, in texels
//   uv1     atlas slot, vine amount (0..1), metres below the wall's top, wall height
//   colour  r = occlusion, g = contact grime (1 at the foot of a wall), b / a = lit roof edges
// Lighting is the palette-ramp model in CityRamp.hlsl. _Dissolve (per renderer, a
// MaterialPropertyBlock) dithers geometry away: the generated city fades the roof and front walls
// of the building you are in, and the camera-side block of an alley, this way.
Shader "SynthGame/CityBlock"
{
    Properties
    {
        _Dissolve ("Dissolve", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "CityRamp.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float _Dissolve;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            float4 data : TEXCOORD1;
            half4 color : COLOR;
        };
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
                float2 uv : TEXCOORD2;
                float4 data : TEXCOORD3;
                half4 color : COLOR;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = CityLeanClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.data = v.data;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (_Dissolve > 0.001)
                    clip(CityBayer(i.positionWS) - _Dissolve);
                float3 normal = normalize(i.normalWS);
                bool top = normal.z < -0.5;
                float3 local = i.positionWS - _CityOrigin.xyz;
                float height = -local.z;

                int2 texel = (int2)clamp(floor(i.uv), 0, 15);
                int slot = (int)(i.data.x + 0.5);
                int index = (int)(LOAD_TEXTURE2D(_CityAtlas, int2((slot & 31) * 16, (slot >> 5) * 16) + texel).r * 255.0 + 0.5);
                float bonus = 0;

                if (top)
                {
                    // Tops sit one step up the ramp, their near edges one more
                    bonus = 1 + (max(i.color.b, i.color.a) > 0.76 ? 1 : 0);
                    // Weather on the ground: settled snow, wet sheen
                    if (_CityWeather.x > 0.001)
                    {
                        float2 p = i.positionWS.xy;
                        float n = CityNoise(p.x * 2.4, p.y * 2.4, 77) * 0.7 + CityNoise(p.x * 0.5, p.y * 0.5, 78) * 0.3 + (CityBayer(i.positionWS) - 0.5) * 0.5;
                        if (n > 0.62 - _CityWeather.x * 0.22)
                            index = CityHash((int)floor(p.x * 8), (int)floor(p.y * 8), 5) < 0.85 ? CITY_CO5 : CITY_TW7;
                    }
                    if (_CityWeather.y > 0.5 && CityNoise(i.positionWS.x * 1.4, i.positionWS.y * 1.4, 31) > 0.7)
                        bonus += 1;
                }
                else
                {
                    // Texel column along the wall and row below its top, in world texels
                    int wallColumn = (int)floor((abs(normal.x) > 0.5 ? -local.y : local.x) * 8 + 0.001);
                    float below = i.data.z;
                    int wallRow = (int)floor(below * 8 + 0.001);
                    float vines = i.data.y;
                    if (vines > 0.01)
                    {
                        int seed = abs(normal.x) > 0.5 ? 3 : 14;
                        float c = CityNoise(wallColumn / 3.0, seed, 9);
                        if (c < vines)
                        {
                            float reach = (CityHash(wallColumn, seed, 6) * 0.6 + 0.4) * i.data.w * (1 - c / vines) * 0.95;
                            if (below < reach)
                                index = below >= reach - 0.125 ? CITY_MO4 : (CityHash(wallColumn, wallRow, 7) < 0.3 ? CITY_MO4 : (((wallColumn + wallRow) % 3 + 3) % 3 != 0 ? CITY_MO2 : CITY_MO3));
                        }
                    }
                    float flood = height - _CityFogB.z;
                    if (_CityFogB.z > -50)
                    {
                        if (abs(flood) < 0.06)
                            index = CITY_MO1;
                        else if (flood < 0)
                        {
                            bonus -= 1;
                            if (CityHash(wallColumn, (int)floor(height * 8), 4) < 0.08)
                                index = CITY_MO3;
                        }
                    }
                    if (i.color.g > 0.5)
                        bonus -= 1;
                }

                float occlusion = max(_CityRamp.w, i.color.r);
                float3 sunDir = _CitySunDir.xyz;
                float sun = saturate(dot(normal, sunDir));
                if (sun > 0)
                    sun *= CitySunShadow(i.positionWS);
                float3 light = _CityAmbient.rgb * occlusion + _CitySunColor.rgb * sun
                    + CityPointLights(i.positionWS, normal, 0, sqrt(occlusion));
                return half4(CityShade(index, light, bonus, i.positionWS), 1);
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

            half4 frag() : SV_Target { clip(0.5 - _Dissolve); return 0; }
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
            half4 frag() : SV_Target { clip(0.5 - _Dissolve); return 0; }
            ENDHLSL
        }
    }
}
