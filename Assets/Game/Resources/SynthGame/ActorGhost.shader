// Afterimages of actor models (ActorGhost.cs): one flat colour, with alpha as coverage through
// the same world-anchored Bayer pattern the ramp lighting dithers with. Opaque where it draws,
// so overlapping parts don't add up, and no outline or shadow (it has no ActorDepth pass).
Shader "SynthGame/ActorGhost"
{
    Properties
    {
        _Color ("Colour (alpha = coverage)", Color) = (0.42, 0.65, 0.61, 0.6)
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "CityRamp.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(_Color.a - CityBayer(i.positionWS));
                return half4(_Color.rgb, 1);
            }
            ENDHLSL
        }
    }
}
