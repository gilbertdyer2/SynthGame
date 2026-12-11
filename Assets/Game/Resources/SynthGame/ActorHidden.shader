// The player where the world hides it: drawn after the opaques as a flat jade checker, so you can
// always see where you are behind a wall or a building (ActorOutline.cs draws it with the player's
// own renderers). Each fragment is tested at the depth of the nearest actor surface on its pixel
// (the actor depth the pixel view renders before the opaques), pulled a little toward the camera:
// it shows only where world geometry stands in front of that surface. Testing the fragment's own
// depth instead also lit up parts of the player behind its own nearer parts (the keyboard over
// the cloak), which read as stray jade dots on an unhidden player.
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

            // How far in front of the player the world must be to hide it (metres along the view)
            #define HIDDEN_MARGIN 0.02

            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return CityLeanClip(TransformObjectToWorld(positionOS.xyz)); }

            half4 frag(float4 positionCS : SV_POSITION, out float depth : SV_Depth) : SV_Target
            {
                int2 p = (int2)positionCS.xy;
                if (((p.x + p.y) & 1) != 0)
                    discard;
                depth = positionCS.z;
                if (_ActorDepthOn > 0.5)
                {
                    int2 last = (int2)_ActorDepthTex_TexelSize.zw - 1;
                    float nearest = LOAD_TEXTURE2D(_ActorDepthTex, clamp(p, 0, last)).r;
                    // Orthographic: device depth is linear in distance, so the margin is a fixed step
                    float step = HIDDEN_MARGIN / (_ProjectionParams.z - _ProjectionParams.y);
                #if UNITY_REVERSED_Z
                    if (nearest > 0.0)
                        depth = nearest + step;
                #else
                    if (nearest < 1.0)
                        depth = nearest - step;
                #endif
                }
                return half4(_Color.rgb, 1);
            }
            ENDHLSL
        }
    }
}
