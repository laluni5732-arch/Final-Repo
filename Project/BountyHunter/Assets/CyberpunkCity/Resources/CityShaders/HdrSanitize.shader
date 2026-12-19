// Cleans up the HDR picture before post-processing (bloom, TAA, tonemapping): pixels that came out NaN or infinite
// (a degenerate normal, a light sitting right on a surface) become black instead of spreading into a white flash,
// and anything brighter than _HdrClamp is capped. Used by CyberpunkCity.HdrSanitizer on the game camera and on
// reflection-probe renders (a single extreme pixel in a probe face averages into every mip, and every shiny surface
// in view then reflects white).
Shader "Hidden/CyberpunkCity/HdrSanitize"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "Sanitize"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _HdrClamp;

            // NaN or +-Inf: the exponent bits are all ones. Checked on the bits so the compiler can't optimise it away.
            bool Bad(float x) { return (asuint(x) & 0x7F800000u) == 0x7F800000u; }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float4 c = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, input.texcoord.xy, 0);
                if (Bad(c.r) || Bad(c.g) || Bad(c.b)) return float4(0, 0, 0, Bad(c.a) ? 1 : c.a);
                c.rgb = clamp(c.rgb, 0.0, _HdrClamp);
                return c;
            }
            ENDHLSL
        }
    }
}
