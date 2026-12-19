// City ground (HD): asphalt / paving PBR materials made wet by the rain. Porous surfaces darken and turn glossy, water
// gathers in low spots (world-space puddles, so they never repeat with the texture tiling) that mirror the street lights,
// signs and windows through the reflection probe, and rain drops ring the puddles. A second, larger-scale sample of the
// albedo breaks up texture repetition. Wetness comes from the global _CityWetness (set by the city's weather).
// Property names match URP Lit where they overlap. Every pass has a DOTS instancing variant for the GPU Resident Drawer.
Shader "CyberpunkCity/Ground"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Normal Scale", Range(0, 2)) = 1
        _MetallicGlossMap("Mask (R metal, G AO, A smooth)", 2D) = "white" {}
        _Smoothness("Smoothness (dry)", Range(0, 2)) = 1
        _Wetness("Wetness when it rains", Range(0, 1)) = 0.85
        _PuddleAmount("Puddles", Range(0, 1)) = 0.35
        _PuddleScale("Puddle Size (m)", Float) = 7
        _WetDarken("Wet Darkening", Range(0, 1)) = 0.45
        _MacroScale("Anti-tiling Scale", Float) = 0.23
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Smoothness;
            half _Wetness;
            half _PuddleAmount;
            float _PuddleScale;
            half _WetDarken;
            float _MacroScale;
        CBUFFER_END

        // 0 = dry, 1 = soaked (rain). Set by the city's weather.
        half _CityWetness;

        TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MetallicGlossMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = nrm.normalWS;
                o.tangentWS = float4(nrm.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 x)
            {
                float2 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i), b = Hash21(i + float2(1, 0)), c = Hash21(i + float2(0, 1)), d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 x)
            {
                return Noise(x) * 0.55 + Noise(x * 2.07 + 13.1) * 0.3 + Noise(x * 4.3 - 7.7) * 0.15;
            }

            // Rain drops landing in a puddle: expanding rings on a jittered grid (two offset layers), as a normal tilt.
            float2 Ripples(float2 p, float t)
            {
                float2 g = 0;
                [unroll] for (int layer = 0; layer < 2; layer++)
                {
                    float2 q = p * 2.6 + layer * float2(0.37, 0.71);
                    float2 cell = floor(q);
                    float2 f = frac(q);
                    float h = Hash21(cell + layer * 19.3);
                    float2 c = float2(0.2, 0.2) + 0.6 * float2(h, frac(h * 13.7));
                    float age = frac(t * (0.9 + 0.4 * frac(h * 5.1)) + h);
                    float2 dv = f - c;
                    float d = length(dv);
                    float r = age * 0.42;
                    float x = (d - r) * 38.0;
                    float ring = sin(x * 3.14159) * exp(-x * x * 0.35) * (1.0 - age) * (1.0 - age);
                    g += dv / max(d, 1e-3) * ring;
                }
                return g;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 normalWS = normalize(input.normalWS);
                float sgn = input.tangentWS.w;
                float3 tangentWS = normalize(input.tangentWS.xyz);
                float3 bitangentWS = sgn * cross(normalWS, tangentWS);
                half3x3 tbn = half3x3(tangentWS, bitangentWS, normalWS);
                float3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float camDist = distance(GetCameraPositionWS(), input.positionWS);
                float2 wp = input.positionWS.xz;

                half4 albT = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                // Anti-tiling: blend in the same texture at a larger, rotated scale, and a slow brightness drift.
                float2 uv2 = float2(input.uv.x * 0.8 - input.uv.y * 0.6, input.uv.x * 0.6 + input.uv.y * 0.8) * _MacroScale + 0.37;
                half3 alb2 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv2).rgb;
                half3 alb = lerp(albT.rgb, alb2, 0.3) * _BaseColor.rgb;
                alb *= 0.86 + 0.24 * Noise(wp * 0.09 + 3.1);
                half4 m = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_BaseMap, input.uv);
                half3 nT = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                half ao = m.g;
                half sm = saturate(m.a * _Smoothness);

                // ---- rain: darkening, gloss, puddles in the low spots, ripples in the puddles
                half wet = saturate(_Wetness * _CityWetness);
                float pn = Fbm(wp / max(_PuddleScale, 0.1));
                float lowSpot = pn + (1.0 - ao) * 0.18;                       // cavities hold water first
                float th = 1.0 - _PuddleAmount * 0.55;
                half puddle = smoothstep(th, th + 0.07, lowSpot) * wet;
                half damp = wet * (0.75 + 0.25 * saturate((lowSpot - th + 0.25) * 4.0));   // wetter towards the puddles

                alb *= lerp(1.0, 1.0 - _WetDarken, damp);
                alb *= lerp(1.0, 0.7, puddle);
                sm = lerp(sm, max(sm, 0.82), damp);
                sm = lerp(sm, 0.985, puddle);
                ao = lerp(ao, 1.0, puddle * 0.6);

                half3 n = normalize(lerp(nT, half3(0, 0, 1), saturate(damp * 0.35 + puddle * 0.95)));
                if (puddle > 0.01 && camDist < 30.0)
                {
                    float2 rg = Ripples(wp, _Time.y) * puddle * saturate(1.0 - camDist / 30.0);
                    // World XZ to tangent space for an up-facing surface.
                    float2 rt = float2(dot(float3(rg.x, 0, rg.y), tangentWS), dot(float3(rg.x, 0, rg.y), bitangentWS));
                    n = normalize(n + half3(rt * 0.35, 0));
                }

                SurfaceData s = (SurfaceData)0;
                s.albedo = alb;
                s.metallic = 0;
                s.smoothness = sm;
                s.normalTS = n;
                s.occlusion = ao;
                s.alpha = 1;

                InputData d = (InputData)0;
                d.positionWS = input.positionWS;
                d.positionCS = input.positionCS;
                d.normalWS = normalize(TransformTangentToWorld(n, tbn));
                d.viewDirectionWS = viewWS;
                d.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                d.fogCoord = input.fogFactor;
                d.bakedGI = SampleSH(d.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(d, s);
                // A mirror-smooth spot right under a bright lamp can exceed what the colour buffer holds; capped so it
                // can't turn into a white flash (bloom, anti-aliasing) or poison a reflection probe.
                color.rgb = min(color.rgb, 64.0);
                color.rgb = MixFog(color.rgb, d.fogCoord);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };

            float4 ShadowVert(A i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 posWS = TransformObjectToWorld(i.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(i.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - posWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 pos = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, lightDir));
            #if UNITY_REVERSED_Z
                pos.z = min(pos.z, UNITY_NEAR_CLIP_VALUE);
            #else
                pos.z = max(pos.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return pos;
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 DepthVert(A i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformObjectToHClip(i.positionOS.xyz); }
            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back

            HLSLPROGRAM
            #pragma vertex NVert
            #pragma fragment NFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V NVert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                V o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }
            half4 NFrag(V i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(n);
                return half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0.0);
            #else
                return half4(n, 0.0);
            #endif
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
