// Oscilloscope trace for played notes. Draws the patch's actual waveform as a thin
// phosphor line: _Mode 0 is a ribbon along the note's path (uv.x = metres travelled,
// uv.y = metres across), _Mode 1 is the same wave wrapped around a ring (impacts; uv in
// metres from the centre). Screen-blended so overlapping traces glow instead of piling up.
Shader "SynthGame/WaveTrace"
{
    Properties
    {
        _Color ("Color", Color) = (0.4, 0.85, 1, 1)
        _Intensity ("Intensity", Float) = 0.5
        _Mode ("Mode (0 trail, 1 ring)", Float) = 0
        _Wave1 ("Osc 1 (0 sine 1 tri 2 square 3 saw)", Float) = 0
        _Wave2 ("Osc 2", Float) = 0
        _PulseWidth ("Pulse width", Float) = 0.5
        _Cycles ("Cycles per metre (ring: per turn)", Float) = 2
        _Beat ("Osc 2 drift (cycles per metre)", Float) = 0
        _Sharpness ("Sharpness", Float) = 0.85
        _Drive ("Drive", Float) = 1
        _Jitter ("Jitter", Float) = 0
        _Amp ("Amplitude (m)", Float) = 0.2
        _Radius ("Ring radius (m)", Float) = 0.5
        _Edge ("Half-height of the drawable band (m)", Float) = 0.5
        _Dash ("Dash (echoes)", Float) = 0
        _Seed ("Seed", Float) = 0
        _LinePx ("Line width (px)", Float) = 1.4
        _GlowPx ("Glow falloff (px)", Float) = 5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcColor
        ZWrite Off
        Cull Off

        Pass
        {
            Name "WaveTrace"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity, _Mode, _Wave1, _Wave2, _PulseWidth, _Cycles, _Beat;
                float _Sharpness, _Drive, _Jitter, _Amp, _Radius, _Edge, _Dash, _Seed, _LinePx, _GlowPx;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            static const float TAU = 6.2831853;

            Varyings vert(Attributes v) {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            // Band-limited-looking oscillators: sharpness plays the role of the harmonic count,
            // so a closed filter visibly rounds a square toward a sine
            float Osc(float wave, float p) {
                float x = TAU * p;
                if (wave < 0.5)
                    return sin(x);
                if (wave < 1.5) {
                    float s = lerp(0.8, 0.999, _Sharpness);
                    return asin(s * sin(x)) / asin(s);
                }
                if (wave < 2.5) {
                    float k = lerp(1.5, 16.0, _Sharpness);
                    float c = cos(PI * _PulseWidth);
                    float y = tanh(k * (sin(x) - c));
                    // Normalise each half so thin pulses still reach full height (needles)
                    return y >= 0 ? y / tanh(k * (1 - c)) : y / tanh(k * (1 + c));
                }
                float s = lerp(0.5, 0.95, _Sharpness);
                return atan2(s * sin(x), 1 - s * cos(x)) / asin(s);
            }

            float Hash(float n) { return frac(sin(n * 127.1 + _Seed * 311.7) * 43758.5453); }

            float Noise(float x) {
                float i = floor(x);
                float f = frac(x);
                return lerp(Hash(i), Hash(i + 1), f * f * (3 - 2 * f)) * 2 - 1;
            }

            // The summed, driven wave at phase p; d is distance along the trace (for the beat)
            float Wave(float p, float d) {
                float y = 0.5 * (Osc(_Wave1, p) + Osc(_Wave2, p + _Beat * d));
                if (_Drive > 1.01)
                    y = tanh(y * _Drive) / tanh(_Drive);
                return y;
            }

            half4 frag(Varyings i) : SV_Target {
                float along, across, target, metresPerCycle;
                if (_Mode < 0.5) {
                    along = i.uv.x;
                    across = i.uv.y;
                    metresPerCycle = 1.0 / max(_Cycles, 0.01);
                } else {
                    // Ring: angle becomes phase, radius becomes the trace height
                    float r = length(i.uv);
                    float turn = atan2(i.uv.y, i.uv.x) / TAU + 0.5;
                    along = turn * TAU * _Radius;   // metres around the ring
                    across = r - _Radius;
                    metresPerCycle = TAU * _Radius / max(_Cycles, 0.01);
                }

                float p = along / metresPerCycle;
                float y = Wave(p, along);
                float jitter = _Jitter * 0.18 * Noise(along * 18 + _Time.y * 24);
                float g = across - _Amp * (y + jitter);

                // Screen-space distance to the curve: crisp 1-2 px line at any zoom
                float px = abs(g) / max(fwidth(g), 1e-5);
                float core = saturate(1 - px / _LinePx);
                // Glow fades out before the mesh edge so the band never shows as a box
                float glow = exp(-px / _GlowPx) * 0.35 * smoothstep(_Edge, _Edge * 0.55, abs(across));

                // Real scopes: the beam is dimmer where it moves fast (steep edges)
                float e = 0.01;
                float slope = (Wave(p + e, along) - Wave(p - e, along)) / (2 * e) * _Amp / metresPerCycle;
                float beam = lerp(0.3, 1.0, rsqrt(1 + slope * slope * 0.6));

                float dash = lerp(1, smoothstep(0.3, 0.45, abs(frac(along * 3.5) - 0.5) * 2), _Dash);
                float intensity = (core + glow) * beam * dash * _Intensity * i.color.a;

                // Hot, slightly whiter core over a tinted glow (premultiplied for the screen blend)
                half3 rgb = _Color.rgb * i.color.rgb * intensity + core * intensity * 0.3;
                return half4(saturate(rgb), 1);
            }
            ENDHLSL
        }
    }
}
