// The player where the world hides it: drawn after the opaques with ZTest Greater as a flat jade
// checker, so you can always see where you are behind a wall or a building (ActorOutline.cs draws
// it with the player's own renderers). Parts hidden only by the player's own nearer parts (or by
// another actor) are skipped, using the actor depth the pixel view renders before the opaques.
Shader "SynthGame/ActorHidden"
{
    Properties
    {
        _Color ("Colour", Color) = (0.455, 0.82, 0.741, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Hidden"
            ZTest Greater
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "CityLean.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            CBUFFER_END

            TEXTURE2D(_ActorDepthTex);
            float4 _ActorDepthTex_TexelSize;
            float _ActorDepthOn;

            float EyeDepth(float raw)
            {
            #if UNITY_REVERSED_Z
                raw = 1.0 - raw;
            #endif
                return lerp(_ProjectionParams.y, _ProjectionParams.z, raw);
            }

            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return CityLeanClip(TransformObjectToWorld(positionOS.xyz)); }

            half4 frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                int2 p = (int2)positionCS.xy;
                if (((p.x + p.y) & 1) != 0)
                    discard;
                if (_ActorDepthOn > 0.5)
                {
                    int2 last = (int2)_ActorDepthTex_TexelSize.zw - 1;
                    float nearest = EyeDepth(LOAD_TEXTURE2D(_ActorDepthTex, clamp(p, 0, last)).r);
                    if (EyeDepth(positionCS.z) > nearest + 0.05)
                        discard;
                }
                return half4(_Color.rgb, 1);
            }
            ENDHLSL
        }
    }
}
