// The hologram projector's light: the beam cone (fades towards the floor, soft at its edges, rings running down)
// and the glowing lens / floor ring (_Fade 0: solid). Added on top of what's behind.
Shader "Shop/HoloGlow"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.25, 1.0, 1.8, 1)
        _Alpha ("Alpha", Range(0, 2)) = 1
        _Fade ("Fade Along Beam", Range(0, 1)) = 0
        _Rings ("Running Rings", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Alpha, _Fade, _Rings;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float a = 1.0;
                if (_Fade > 0.0)
                {
                    // Beam: brightest at the projector, gone at the floor; soft where it turns away from you,
                    // like light in haze rather than a solid cone.
                    float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                    float side = pow(saturate(abs(dot(normalize(i.normalWS), v))), 1.6);
                    float along = pow(saturate(1.0 - i.uv.y), 1.4);
                    a = lerp(1.0, along * side, _Fade);
                    float rings = 0.7 + 0.6 * pow(saturate(sin((i.uv.y * 9.0 - _Time.y * 2.2) * 6.2831853)), 6.0);
                    a *= lerp(1.0, rings, _Rings);
                }
                return half4(min(_Color.rgb * a * _Alpha, 8.0), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
