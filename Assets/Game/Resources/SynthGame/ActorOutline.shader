// The one-pixel dark outline round every actor, drawn over the pixel view after the opaques.
// A pixel with no actor on it that touches a pixel with one becomes outline; it is written at
// the actor's depth (a little nearer, so the ground under its feet doesn't win), which keeps
// walls in front of the actor in front of its outline, and ground decals off it.
Shader "Hidden/SynthGame/ActorOutline"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Outline"
            ZTest LEqual
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_ActorDepthTex);
            float4 _ActorDepthTex_TexelSize;
            float4 _ActorOutlineColor;

            float4 vert(uint id : SV_VertexID) : SV_POSITION
            {
                return GetFullScreenTriangleVertexPosition(id);
            }

            float Sample(int2 p)
            {
                return LOAD_TEXTURE2D(_ActorDepthTex, clamp(p, 0, (int2)_ActorDepthTex_TexelSize.zw - 1)).r;
            }

            half4 frag(float4 positionCS : SV_POSITION, out float depth : SV_Depth) : SV_Target
            {
                int2 p = (int2)positionCS.xy;
                float a = Sample(p + int2(1, 0)), b = Sample(p - int2(1, 0));
                float c = Sample(p + int2(0, 1)), d = Sample(p - int2(0, 1));
                float bias = 0.3 / (_ProjectionParams.z - _ProjectionParams.y);
            #if UNITY_REVERSED_Z
                // Cleared to 0 (far); nearer is larger
                if (Sample(p) > 0.0)
                    discard;
                float nearest = max(max(a, b), max(c, d));
                if (nearest <= 0.0)
                    discard;
                depth = min(1.0, nearest + bias);
            #else
                if (Sample(p) < 1.0)
                    discard;
                float nearest = min(min(a, b), min(c, d));
                if (nearest >= 1.0)
                    discard;
                depth = max(0.0, nearest - bias);
            #endif
                return half4(SRGBToLinear(_ActorOutlineColor.rgb), 1);
            }
            ENDHLSL
        }
    }
}
