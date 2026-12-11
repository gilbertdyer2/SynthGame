// Upright pixel-art props of the city rooms (trees, lanterns, tables...). The texture holds
// palette indices in red, a flat flag in green and coverage in alpha; lighting is the palette-ramp model in
// CityRamp.hlsl with light wrapped round, as the lookbook does for billboards. Alpha-clipped
// and depth-written, so props sort against blocks and actors without any sorting order.
// Flat texels (green set: a dropped part's rarity strip, LED and glyph) keep their palette colour
// in any light; _Lift adds ramp steps to the rest (drops sit a step brighter than props).
Shader "SynthGame/CitySprite"
{
    Properties
    {
        _MainTex ("Indices", 2D) = "black" {}
        _Lift ("Ramp steps added", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "CityRamp.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_point_clamp);
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;
            float _Lift;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; };

        float4 SpriteSample(float2 uv) { return SAMPLE_TEXTURE2D(_MainTex, sampler_point_clamp, uv); }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = CityLeanClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float4 texel = SpriteSample(i.uv);
                clip(texel.a - 0.5);
                int index = (int)(texel.r * 255.0 + 0.5);
                if (texel.g > 0.5)
                    return half4(SRGBToLinear(LOAD_TEXTURE2D(_CityLut, int2(8, index)).rgb), 1);
                // Faces the viewer and a little upwards
                float3 normal = float3(0.56, -0.56, -0.61);
                float sun = max(0, 0.55 + 0.3 * dot(normal, _CitySunDir.xyz)) * lerp(0.35, 1.0, CitySunShadow(i.positionWS));
                float3 light = _CityAmbient.rgb + _CitySunColor.rgb * sun + CityPointLights(i.positionWS, normal, 1, 1);
                return half4(CityShade(index, light, _Lift, i.positionWS), 1);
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

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = CityShadowClip(o.positionWS, TransformObjectToWorldNormal(v.normalOS));
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(SpriteSample(i.uv).a - 0.5);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = CityLeanClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(SpriteSample(i.uv).a - 0.5);
                return 0;
            }
            ENDHLSL
        }
    }
}
