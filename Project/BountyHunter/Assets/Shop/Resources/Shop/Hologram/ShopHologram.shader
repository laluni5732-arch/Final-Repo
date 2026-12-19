// Shopkeeper hologram: see-through cyan light with bright edges, scanlines, flicker and the odd glitch, beamed in
// from the top down (_Reveal 0 = not there yet, 1 = all there; a bright line marks where it's being drawn in).
// Drawn in two passes: depth first (so you don't see the back of the head through the face), then the light.
// _FloorY / _TopY are the world heights of the feet and the top of the head (set per shopkeeper).
Shader "Shop/Hologram"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.22, 0.85, 1.6, 1)
        _Fill ("Fill", Range(0, 1)) = 0.2
        _Rim ("Edge Glow", Float) = 1.8
        _Lines ("Scanlines Per Metre", Float) = 70
        _Reveal ("Reveal", Range(0, 1)) = 1
        _FloorY ("Floor Height (world)", Float) = 0
        _TopY ("Top Height (world)", Float) = 2
        _Edge ("Reveal Edge Width", Float) = 0.07
        _Glitch ("Glitch", Range(0, 1)) = 0.35
        _Alpha ("Alpha", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half _Fill, _Rim, _Lines, _Reveal, _Edge, _Glitch, _Alpha;
            float _FloorY, _TopY;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        float Hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

        float CutHeight() { return lerp(_TopY + _Edge, _FloorY - _Edge * 2.0, saturate(_Reveal)); }

        Varyings Vert(Attributes v)
        {
            Varyings o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 ws = TransformObjectToWorld(v.positionOS.xyz);
            // Now and then a thin slice of the figure jumps sideways for a moment.
            float slot = floor(_Time.y * 9.0);
            float on = step(1.0 - _Glitch * 0.3, Hash(slot + 0.37));
            float bandY = lerp(_FloorY, _TopY, Hash(slot + 4.1));
            float band = step(abs(ws.y - bandY), 0.03 + 0.07 * Hash(slot + 9.7));
            ws.xz += on * band * (float2(Hash(slot + 2.3), Hash(slot + 7.9)) - 0.5) * 0.14;
            o.positionWS = ws;
            o.positionCS = TransformWorldToHClip(ws);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            return o;
        }
        ENDHLSL

        // Depth only: hides the inside and the far side of the figure.
        Pass
        {
            Name "HoloDepth"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth
            #pragma multi_compile_instancing

            half4 FragDepth(Varyings i) : SV_Target
            {
                clip(i.positionWS.y - CutHeight());
                return 0;
            }
            ENDHLSL
        }

        // The light itself (added on top of what's behind).
        Pass
        {
            Name "HoloColor"
            Tags { "LightMode" = "UniversalForward" }
            // Glow added on top, and what's behind dimmed a little so the figure still reads against a bright wall.
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            half4 Frag(Varyings i) : SV_Target
            {
                float above = i.positionWS.y - CutHeight();
                clip(above);
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float facing = saturate(abs(dot(n, v)));
                float fres = pow(1.0 - facing, 2.2);
                float t = _Time.y;
                // Fine scanlines crawling up, a slow brighter band, a quick flicker.
                float lines = 0.55 + 0.45 * sin((i.positionWS.y * _Lines - t * 3.0) * 6.2831853);
                float band = 0.8 + 0.35 * smoothstep(0.85, 1.0, sin((i.positionWS.y * 0.9 - t * 0.55) * 6.2831853));
                float flick = 0.86 + 0.14 * Hash(floor(t * 20.0)) - 0.35 * step(0.985, Hash(floor(t * 13.0) + 3.3));
                // A little shape from above so the face and suit read.
                float shape = 0.7 + 0.3 * saturate(n.y * 0.5 + 0.5);
                half3 col = _Color.rgb * (_Fill * shape + fres * _Rim) * lines * band * flick;
                // The line being drawn in glows white-hot.
                float edge = saturate(1.0 - above / max(_Edge, 1e-3));
                col += (_Color.rgb * 2.5 + 0.8) * edge * edge;
                return half4(min(col * _Alpha, 6.0), 0.32 * _Alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
