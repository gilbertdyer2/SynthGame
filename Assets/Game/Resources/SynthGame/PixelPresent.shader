// Upscales the low-resolution pixel view to the screen. _Window is the part of the source
// to show (x, y, width, height in source pixels; x and y carry the sub-pixel scroll).
// "Sharp bilinear": identical to point sampling at whole-number scales, and at other
// scales each pixel edge is blended over one screen pixel instead of wobbling.
Shader "SynthGame/PixelPresent"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
        _Window ("Window (px)", Vector) = (0, 0, 480, 270)
        _SourceSize ("Source size (px)", Vector) = (482, 272, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "Present"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_linear_clamp);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Window;
                float4 _SourceSize;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v) {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target {
                float2 source = _Window.xy + i.uv * _Window.zw;
                float2 scale = max(1.0, _ScreenParams.xy / _Window.zw);
                float2 texel = floor(source);
                float2 offset = source - texel - 0.5;
                float2 flat = 0.5 - 0.5 / scale;
                float2 blend = (offset - clamp(offset, -flat, flat)) * scale + 0.5;
                float2 uv = (texel + blend) / _SourceSize.xy;
                return half4(SAMPLE_TEXTURE2D(_MainTex, sampler_linear_clamp, uv).rgb, 1);
            }
            ENDHLSL
        }
    }
}
