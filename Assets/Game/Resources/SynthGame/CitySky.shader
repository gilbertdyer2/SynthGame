// Backdrop behind the pixel world: the tier's sky gradient (top of the screen to the bottom),
// stepped into bands with a Bayer dither so it sits on the same pixel grid as everything else.
Shader "SynthGame/CitySky"
{
    Properties
    {
        _MainTex ("Gradient (v = up)", 2D) = "black" {}
        _Bands ("Bands", Float) = 20
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Sky"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_linear_clamp);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Bands;
            CBUFFER_END

            static const float BAYER[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                int2 p = int2(i.positionCS.xy);
                float dither = (BAYER[((p.y & 3) << 2) | (p.x & 3)] + 0.5) / 16.0;
                float t = saturate(floor(i.uv.y * _Bands + dither) / _Bands);
                return half4(SAMPLE_TEXTURE2D(_MainTex, sampler_linear_clamp, float2(0.5, t)).rgb, 1);
            }
            ENDHLSL
        }
    }
}
