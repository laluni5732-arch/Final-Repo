// City facade (HD): real cladding (brick, concrete, metal) at true scale, with procedurally drawn windows. Each window is
// a recessed opening (jambs, head and sill traced in the pixel shader), a frame with mullions and a transom, and glass
// that reflects the sky, with a furnished, lit room behind it (interior mapping). Every window is a room with its own light,
// colour temperature, curtains or blinds, and an occupancy that changes every few minutes, so the city never repeats.
// Windows are analytic (anti-aliased by pixel footprint), so they stay sharp up close and average out cleanly far away.
// Property names match URP Lit where they overlap. Every pass has a DOTS instancing variant for the GPU Resident Drawer.
Shader "CyberpunkCity/Facade"
{
    Properties
    {
        [MainTexture] _BaseMap("Weathering (grime, rain streaks)", 2D) = "white" {}
        [MainColor] _BaseColor("Wall Tint", Color) = (1,1,1,1)
        _DetailAlbedoMap("Cladding Albedo", 2D) = "grey" {}
        [Normal] _DetailNormalMap("Cladding Normal", 2D) = "bump" {}
        _CladMask("Cladding Mask (R metal, G AO, A smooth)", 2D) = "white" {}
        _DetailNormalMapScale("Cladding Normal Scale", Range(0, 2)) = 1
        _Smoothness("Wall Smoothness", Range(0, 2)) = 1
        _Metallic("Wall Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor("Window Light Intensity", Color) = (1,1,1,1)
        _Cells("Window Cells per Tile", Float) = 8
        _CellMeters("Cell Size (m)", Float) = 3.5
        _RoomDepth("Room Depth (cells)", Range(0.2, 2)) = 0.9
        _InteriorStrength("Interior Brightness", Range(0, 3)) = 1
        _WinRect("Window Opening in a Cell (x0 y0 x1 y1)", Vector) = (0.143, 0.167, 0.857, 0.8)
        _WinShape("Window: pair, recess m, mullions, transom", Vector) = (1, 0.2, 1, 0.72)
        _Trim("Stone trim: sill, lintel, overhang, on", Vector) = (0, 0, 0, 0)
        _TrimColor("Stone Trim Colour", Color) = (0.6, 0.58, 0.54, 1)
        _FrameColor("Window Frame (A = metallic)", Color) = (0.08, 0.08, 0.09, 0.6)
        _GlassColor("Glass Tint", Color) = (0.02, 0.025, 0.03, 1)
        _LightMood("Lights: lit share, office floors, -, coverings", Vector) = (0.4, 0.05, 0, 0.6)

        // Kept so older materials keep their values (unused by this shader).
        [HideInInspector] _BumpMap("Relief Normal", 2D) = "bump" {}
        [HideInInspector] _BumpScale("Normal Scale", Float) = 1
        [HideInInspector] _EmissionMap("Window Lights", 2D) = "black" {}
        [HideInInspector] _DetailMask("Wall Mask", 2D) = "white" {}
        [HideInInspector] _DetailAlbedoMapScale("Detail Strength", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float4 _DetailAlbedoMap_ST;
            half _DetailNormalMapScale;
            half _Smoothness;
            half _Metallic;
            half4 _EmissionColor;
            float _Cells;
            float _CellMeters;
            float _RoomDepth;
            half _InteriorStrength;
            float4 _WinRect;
            float4 _WinShape;
            float4 _Trim;
            half4 _TrimColor;
            half4 _FrameColor;
            half4 _GlassColor;
            half4 _LightMood;
            half _BumpScale;
            half _DetailAlbedoMapScale;
        CBUFFER_END

        // Set by the game's graphics options (CityGraphics.WindowDetailDistance): beyond this distance windows skip the
        // recess and the rooms and show a flat lit pane. 0 (never set) = no limit.
        float _CityFacadeLod;
        // Warm light thrown up the lower floors by street lamps and shop fronts (rgb, a = height it reaches, m).
        float4 _CityStreetGlow;

        TEXTURE2D(_BaseMap);         SAMPLER(sampler_BaseMap);
        TEXTURE2D(_DetailAlbedoMap); SAMPLER(sampler_DetailAlbedoMap);
        TEXTURE2D(_DetailNormalMap); SAMPLER(sampler_DetailNormalMap);
        TEXTURE2D(_CladMask);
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
                o.uv = input.uv;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            // ---------------------------------------------------------------- helpers

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Share of a pixel footprint [x - w/2, x + w/2] inside [a, b]: an anti-aliased step pair.
            float Cover(float x, float a, float b, float w)
            {
                return saturate((min(x + 0.5 * w, b) - max(x - 0.5 * w, a)) / max(w, 1e-5));
            }

            // Same, for an interval that repeats every cell (windows that touch the cell edge continue into the next).
            float CoverP(float x, float a, float b, float w)
            {
                return saturate(Cover(x, a, b, w) + Cover(x, a - 1.0, b - 1.0, w) + Cover(x, a + 1.0, b + 1.0, w));
            }

            half3 Lin(half3 srgb) { return pow(max(srgb, 0.0), 2.2); }

            // Real interior light: mostly warm incandescent/LED homes, cool-white offices, the odd TV or coloured LED strip.
            half3 WindowColor(float h, half office)
            {
                half3 c;
                if (office > 0.5)   c = h < 0.55 ? half3(0.95, 0.97, 1.0) : (h < 0.85 ? half3(1.0, 0.93, 0.82) : half3(0.9, 0.95, 0.98));
                else if (h < 0.42)  c = half3(1.0, 0.71, 0.44);    // 2700 K
                else if (h < 0.7)   c = half3(1.0, 0.79, 0.58);    // 3000 K
                else if (h < 0.86)  c = half3(1.0, 0.89, 0.76);    // 4000 K
                else if (h < 0.965) c = half3(0.93, 0.95, 1.0);    // daylight LED
                else if (h < 0.985) c = half3(0.72, 0.8, 1.0);     // screens
                else if (h < 0.993) c = half3(1.0, 0.55, 0.82);    // magenta LED strip
                else                c = half3(0.6, 0.9, 1.0);      // cyan LED strip
                return Lin(c);
            }

            struct Room
            {
                half3 light;    // what the room is lit with (colour x brightness)
                half on;
                half office;
                half tv;
                float h1, h2, h3, h4;
                float slot;     // shops: which of the shop's cells this is (a shop is ShopSpan cells wide)
                half kind;      // shops: 0..0.4 convenience store, ..0.65 clothes, ..0.85 cafe, ..1 electronics
            };

            #define ShopSpan 4.0

            Room GetRoom(float2 cellId, float faceSeed)
            {
                Room r;
                float2 key = cellId + float2(faceSeed * 613.0, faceSeed * 157.0);
                r.h1 = Hash21(key); r.h2 = Hash21(key + 17.31); r.h3 = Hash21(key + 41.97); r.h4 = Hash21(key + 73.13);
                float floorH = Hash21(float2(cellId.y * 1.37 + faceSeed * 211.0, faceSeed * 59.0 + 3.1));
                r.office = floorH < _LightMood.y ? 1.0 : 0.0;
                half share = r.office > 0.5 ? 0.9 : (floorH > 0.94 ? _LightMood.x * 0.15 : _LightMood.x);
                // People come and go: each room may switch every few minutes, all at different times.
                float epoch = floor(_Time.y / 300.0 + r.h4 * 11.0);
                r.on = Hash21(key * 1.31 + epoch * 7.77) < share ? 1.0 : 0.0;
                half bright = r.office > 0.5 ? 0.4 + 0.14 * r.h3 : 0.2 + 0.75 * r.h3 * r.h3;
                r.light = WindowColor(r.office > 0.5 ? frac(floorH * 13.7) : r.h2, r.office) * bright * r.on;
                r.tv = (r.office < 0.5 && r.h4 > 0.96) ? 1.0 : 0.0;
                r.slot = 0; r.kind = 0;
                if (_LightMood.z > 0.5)
                {
                    // A shop: several cells wide, one kind of store, open (lit) or closed as a whole.
                    float shopKey = floor(cellId.x / ShopSpan);
                    float2 sk = float2(shopKey * 3.17 + cellId.y * 11.3, faceSeed * 97.0 + 0.71);
                    r.h1 = Hash21(sk); r.h2 = Hash21(sk + 17.31); r.h3 = Hash21(sk + 41.97); r.h4 = Hash21(sk + 73.13);
                    r.slot = cellId.x - shopKey * ShopSpan;
                    r.kind = r.h4;
                    float shopEpoch = floor(_Time.y / 600.0 + r.h1 * 5.0);
                    r.on = Hash21(float2(r.h2 * 31.7, shopEpoch * 3.3)) < _LightMood.x ? 1.0 : 0.0;
                    bool cafe = r.kind > 0.65 && r.kind < 0.85;
                    half3 c = cafe ? half3(1.0, 0.74, 0.5)
                        : frac(r.h3 * 7.1) < 0.4 ? half3(1.0, 0.9, 0.78) : frac(r.h3 * 7.1) < 0.7 ? half3(1.0, 0.86, 0.72) : half3(0.93, 0.96, 1.0);
                    r.light = Lin(c) * (0.45 + 0.25 * r.h2) * r.on;
                    r.office = 0; r.tv = 0;
                }
                return r;
            }

            half3 TvLight(Room r)
            {
                float t = _Time.y;
                half flick = 0.55 + 0.25 * sin(t * (2.3 + r.h1 * 3.0) + r.h2 * 20.0) + 0.2 * sin(t * 7.1 + r.h3 * 9.0);
                return Lin(half3(0.55, 0.66, 1.0)) * 0.2 * flick;
            }

            // A room box behind the glass: x, y across the cell (0..1), z from the glass (0) back to -depth.
            // pc = where the view ray meets the glass; rd = the ray, in cell units, going in (z < 0).
            half3 Interior(float2 pc, float3 rd, Room r)
            {
                half3 L = r.light + (r.tv > 0.5 ? TvLight(r) * (r.on > 0.5 ? 0.6 : 1.0) : half3(0, 0, 0));
                bool shop = _LightMood.z > 0.5;
                float span = shop ? ShopSpan : 1.0;               // a shop is one room several cells wide
                float depth = _RoomDepth * (shop ? 1.0 : 0.7 + 0.6 * r.h3);
                float3 dir = rd;
                dir.x /= span;
                dir.z = min(dir.z, -1e-3);
                dir.x = abs(dir.x) < 1e-5 ? 1e-5 : dir.x;
                dir.y = abs(dir.y) < 1e-4 ? 1e-4 : dir.y;
                float3 p = float3((r.slot + pc.x) / span, pc.y, 0);
                float tx = ((dir.x > 0 ? 1.0 : 0.0) - p.x) / dir.x;
                float ty = ((dir.y > 0 ? 0.92 : 0.0) - p.y) / dir.y;       // ceiling under the next floor's slab
                float tz = -depth / dir.z;
                float t = min(tx, min(ty, tz));

                // Furniture: a desk / sofa / counter block across the back half of the room
                // (a shop: display tables, or a run of shelving in a convenience store).
                float fy = shop ? (r.kind < 0.4 ? 0.44 : 0.24) : r.office > 0.5 ? 0.21 : 0.13 + 0.1 * r.h2;
                float fz0 = -depth * (r.office > 0.5 ? 0.25 : 0.45 + 0.2 * r.h1);
                float fx0 = r.office > 0.5 ? 0.04 : 0.12 + 0.2 * r.h4, fx1 = r.office > 0.5 ? 0.96 : 0.6 + 0.3 * r.h3;
                int surf = t == tz ? 0 : (t == ty ? (dir.y > 0 ? 1 : 2) : 3);   // back, ceiling, floor, side
                float3 hit = p + dir * t;
                if (dir.y < 0)
                {
                    float tt = (fy - p.y) / dir.y;                // top of the block
                    float3 h2 = p + dir * tt;
                    if (tt > 0 && tt < t && h2.z < fz0 && h2.x > fx0 && h2.x < fx1) { t = tt; hit = h2; surf = 4; }
                }
                float tf = (fz0 - p.z) / dir.z;                    // its front face
                float3 hf = p + dir * tf;
                if (tf > 0 && tf < t && hf.y < fy && hf.x > fx0 && hf.x < fx1) { t = tf; hit = hf; surf = 5; }

                // Paint, floor and furniture colours (sRGB) for this room.
                half3 paint = r.office > 0.5 ? half3(0.82, 0.82, 0.8)
                    : (r.h1 < 0.4 ? half3(0.86, 0.83, 0.77) : r.h1 < 0.6 ? half3(0.77, 0.69, 0.57) : r.h1 < 0.75 ? half3(0.62, 0.64, 0.66)
                    : r.h1 < 0.87 ? half3(0.6, 0.67, 0.74) : r.h1 < 0.95 ? half3(0.6, 0.66, 0.56) : half3(0.3, 0.26, 0.27));
                half3 floorC = r.office > 0.5 ? half3(0.33, 0.34, 0.36) : (r.h3 < 0.5 ? half3(0.5, 0.35, 0.22) : r.h3 < 0.8 ? half3(0.42, 0.41, 0.4) : half3(0.72, 0.71, 0.68));
                half3 furn = r.office > 0.5 ? half3(0.55, 0.55, 0.53) : (r.h2 < 0.4 ? half3(0.3, 0.27, 0.26) : r.h2 < 0.7 ? half3(0.45, 0.33, 0.22) : half3(0.55, 0.52, 0.48));

                // Light from a fixture in the middle of the ceiling (offices: rows of panels, evenly lit).
                float3 lp = float3(0.5, 0.88, -depth * 0.5);
                float3 dl = (hit - lp) * float3(1.0, 1.0, 1.0 / max(depth, 0.2));
                half I = shop ? 0.75 : r.office > 0.5 ? 0.6 : 0.28 + 0.85 / (1.0 + 7.0 * dot(dl, dl));

                half3 alb;
                half glow = 0;
                if (shop)
                {
                    // q: position along the wall in cells (side walls run back from the glass), and height.
                    half kind = r.kind;
                    bool cafe = kind >= 0.65 && kind < 0.85;
                    float2 q = surf == 3 ? float2(-hit.z * 1.6 + (hit.x > 0.5 ? 7.0 : 0.0), hit.y) : float2(hit.x * span, hit.y);
                    bool wall = surf == 0 || surf == 3 || (surf == 5 && kind < 0.4);
                    if (wall)
                    {
                        if (kind < 0.4)
                        {
                            // Convenience store: shelving full of packs of all heights and (muted) colours.
                            alb = half3(0.66, 0.66, 0.64);
                            if (q.y > 0.04 && q.y < 0.7)
                            {
                                float row = floor((q.y - 0.04) / 0.13), fyr = frac((q.y - 0.04) / 0.13);
                                float ix = q.x * 18.0 + row * 3.7;
                                float hi = Hash21(float2(floor(ix), row + r.h1 * 13.0));
                                half3 hue = 0.5 + 0.5 * cos(6.2831 * (hi * 0.9 + half3(0.0, 0.33, 0.67)));
                                half3 goods = lerp(half3(0.62, 0.6, 0.56), hue, 0.42) * (0.5 + 0.45 * frac(hi * 5.3));
                                float topY = 0.5 + 0.4 * frac(hi * 3.1);
                                alb = fyr < 0.08 ? half3(0.66, 0.66, 0.66) : (fyr < topY && frac(ix) > 0.1 ? goods : half3(0.14, 0.14, 0.14));
                            }
                        }
                        else if (kind < 0.65)
                        {
                            // Clothes shop: pale walls, rails of garments.
                            alb = half3(0.84, 0.82, 0.78);
                            if (q.y > 0.18 && q.y < 0.56)
                            {
                                float ix = q.x * 26.0;
                                float hi = Hash21(float2(floor(ix), r.h1 * 7.0));
                                half3 hue = 0.5 + 0.5 * cos(6.2831 * (hi * 0.8 + 0.1 + half3(0.0, 0.33, 0.67)));
                                half3 cloth = lerp(half3(0.33, 0.32, 0.31), hue, 0.35) * (0.45 + 0.6 * frac(hi * 4.7));
                                float hem = 0.18 + 0.12 * frac(hi * 9.1);
                                if (q.y > hem && frac(ix) > 0.08) alb = cloth;
                            }
                            if (abs(q.y - 0.565) < 0.007) alb = half3(0.7, 0.7, 0.7);       // the rail
                        }
                        else if (cafe)
                        {
                            // Cafe / restaurant: wood wainscot, warm walls, framed pictures.
                            alb = q.y < 0.3 ? half3(0.3, 0.2, 0.13) : half3(0.55, 0.44, 0.33);
                            if (surf == 0)
                            {
                                // Behind the counter: menu boards over a shelf of bottles and cups.
                                float mx = frac(q.x * 0.5 + r.h2);
                                if (mx > 0.12 && mx < 0.88 && q.y > 0.47 && q.y < 0.66)
                                {
                                    alb = half3(0.05, 0.05, 0.05);
                                    float ln = frac((q.y - 0.47) * 55.0);
                                    if (mx > 0.18 && mx < 0.82 && ln < 0.35 && frac(mx * 9.0 + floor((q.y - 0.47) * 55.0) * 0.37) < 0.75) alb = half3(0.75, 0.73, 0.68);
                                }
                                if (q.y > 0.32 && q.y < 0.43)
                                {
                                    float bx = q.x * 30.0;
                                    float hb = Hash21(float2(floor(bx), r.h3 * 9.0));
                                    float topB = 0.35 + 0.06 * hb;
                                    alb = abs(q.y - 0.325) < 0.006 ? half3(0.3, 0.22, 0.15)
                                        : (q.y < topB && abs(frac(bx) - 0.5) < 0.22 ? lerp(half3(0.12, 0.25, 0.14), half3(0.55, 0.32, 0.12), hb) : alb * 0.8);
                                }
                            }
                            else
                            {
                                float px = frac(q.x * 0.9 + r.h2);
                                if (px > 0.35 && px < 0.62 && q.y > 0.42 && q.y < 0.62)
                                    alb = (abs(px - 0.485) > 0.12 || abs(q.y - 0.52) > 0.085) ? half3(0.08, 0.07, 0.06)
                                        : lerp(half3(0.5, 0.36, 0.26), half3(0.3, 0.4, 0.45), frac(q.x * 3.3));
                            }
                        }
                        else
                        {
                            // Electronics / showroom: dark walls lined with lit screens.
                            alb = half3(0.18, 0.18, 0.2);
                            float sx = frac(q.x * 1.2 + r.h3);
                            if (sx > 0.15 && sx < 0.85 && q.y > 0.3 && q.y < 0.58) { alb = half3(0.03, 0.03, 0.035); glow = 1; }
                        }
                    }
                    else if (surf == 1)
                    {
                        alb = cafe ? half3(0.24, 0.19, 0.15) : half3(0.88, 0.88, 0.86);
                        if (kind < 0.65 && abs(frac(hit.x * span * 1.5) - 0.5) < 0.05) { alb = 1; I = 1.6; }                 // strip lights
                        if (kind >= 0.65 && length(float2(frac(hit.x * span * 1.2) - 0.5, (hit.z + depth * 0.5) / depth * 2.0)) < 0.09)
                        { alb = 1; I = 2.6; }                                                                                     // spots / pendants
                    }
                    else if (surf == 2)
                        alb = (kind >= 0.4 && kind < 0.85) ? half3(0.42, 0.3, 0.2) * (0.85 + 0.15 * frac(hit.x * span * 9.0))
                            : ((frac(hit.x * span * 4.0) < 0.03 || frac(-hit.z * 4.0) < 0.03) ? half3(0.45, 0.45, 0.45) : half3(0.74, 0.73, 0.7));
                    else alb = surf == 5 ? half3(0.4, 0.31, 0.23) : (kind >= 0.85 ? half3(0.82, 0.82, 0.84) : half3(0.55, 0.43, 0.32));
                }
                else if (surf == 0)
                {
                    alb = paint;
                    // A picture on the wall, a dark doorway, or shelves.
                    float2 q = hit.xy;
                    float2 pic = abs(q - float2(0.3 + 0.4 * r.h4, 0.56)) - float2(0.1 + 0.06 * r.h2, 0.08);
                    if (r.office < 0.5 && max(pic.x, pic.y) < 0)
                        alb = max(pic.x, pic.y) > -0.012 ? half3(0.1, 0.09, 0.08) : lerp(half3(0.55, 0.3, 0.2), half3(0.2, 0.35, 0.5), r.h3);
                    if (r.h2 > 0.75 && q.x > 0.72 && q.x < 0.9 && q.y < 0.62) alb = half3(0.18, 0.14, 0.11);
                    // A TV on the back wall.
                    float2 tv = abs(q - float2(0.5, 0.36)) - float2(0.14, 0.08);
                    if (r.tv > 0.5 && max(tv.x, tv.y) < 0) { alb = half3(0.02, 0.02, 0.02); glow = 1; }
                    // Office: monitors along the desks.
                    if (r.office > 0.5 && q.y > fy && q.y < fy + 0.09 && frac(q.x * 4.0) > 0.25 && frac(q.x * 4.0) < 0.7) { alb = half3(0.04, 0.04, 0.05); glow = 0.6; }
                }
                else if (surf == 1)
                {
                    alb = half3(0.9, 0.9, 0.88);
                    if (r.office > 0.5)
                    {
                        float2 g = frac(float2(hit.x * 2.0, -hit.z / depth * 3.0));
                        if (g.x > 0.2 && g.x < 0.8 && g.y > 0.35 && g.y < 0.65) { alb = 1; I = 1.7; }
                    }
                    else if (length(float2(hit.x - 0.5, (hit.z + depth * 0.5) / depth)) < 0.07) { alb = 1; I = 3.0; }
                }
                else if (surf == 2) alb = floorC;
                else if (surf == 3)
                {
                    alb = paint * 0.92;
                    // A door on one side wall.
                    float dz = -hit.z / depth;
                    if (r.h4 < 0.5 && hit.y < 0.62 && dz > 0.55 && dz < 0.8 && (hit.x > 0.5) == (r.h1 > 0.5)) alb = half3(0.35, 0.26, 0.18);
                }
                else alb = furn * (surf == 5 ? 0.65 : 1.0);

                half3 c = Lin(alb) * L * I;
                if (glow > 0) c += (r.tv > 0.5 ? TvLight(r) * 4.0 : Lin(half3(0.7, 0.8, 1.0)) * 0.35 * r.on) * glow;
                c *= 1.0 - 0.35 * saturate(-hit.z / depth);

                // Curtains, blinds or a roller shade just behind the glass, lit from behind.
                float k = frac(r.h1 * 7.31 + r.h3 * 3.7);
                half cover = _LightMood.w;
                if (k < cover * 0.45)
                {
                    float open = 0.2 + 0.6 * r.h2;
                    if (abs(pc.x - 0.5) > open * 0.5)
                    {
                        half3 fabric = r.h4 < 0.5 ? half3(0.85, 0.8, 0.7) : r.h4 < 0.75 ? half3(0.55, 0.55, 0.56) : r.h4 < 0.9 ? half3(0.5, 0.2, 0.18) : half3(0.2, 0.25, 0.4);
                        half fold = 0.75 + 0.25 * sin(pc.x * 70.0 + r.h1 * 10.0);
                        c = Lin(fabric) * L * 0.55 * fold;
                    }
                }
                else if (k < cover * 0.8)
                {
                    float down = 1.0 - (0.25 + 0.75 * r.h2);
                    if (pc.y > down && frac(pc.y * 30.0) < 0.72) c = Lin(half3(0.8, 0.8, 0.78)) * L * (0.32 + 0.1 * frac(pc.y * 30.0));
                }
                else if (k < cover)
                {
                    if (pc.y > 1.0 - (0.2 + 0.6 * r.h2)) c = Lin(half3(0.92, 0.86, 0.74)) * L * 0.62;
                }
                return c * _InteriorStrength;
            }

            // ---------------------------------------------------------------- fragment

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float2 uv = input.uv;
                float3 normalWS = normalize(input.normalWS);
                float sgn = input.tangentWS.w;
                float3 tangentWS = normalize(input.tangentWS.xyz);
                float3 bitangentWS = sgn * cross(normalWS, tangentWS);
                half3x3 tbn = half3x3(tangentWS, bitangentWS, normalWS);
                float3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 viewTS = float3(dot(viewWS, tangentWS), dot(viewWS, bitangentWS), dot(viewWS, normalWS));
                float camDist = distance(GetCameraPositionWS(), input.positionWS);
                bool nearDetail = _CityFacadeLod <= 0 || camDist < _CityFacadeLod;

                float cm = _CellMeters;
                float2 cellUV = uv * _Cells;
                float2 cellId = floor(cellUV);
                float2 f = cellUV - cellId;
                float2 pw = max(fwidth(cellUV), 1e-5);          // pixel footprint, in cells
                float pmax = max(pw.x, pw.y);

                // A seed per wall face (its plane), so buildings that share a UV layout still light differently.
                float planeD = dot(input.positionWS, normalWS);
                float faceSeed = Hash21(float2(floor(planeD * 2.0 + 0.5) * 0.0131 + 0.17, floor(normalWS.x * 8.0 + 0.5) * 0.37 + floor(normalWS.z * 8.0 + 0.5) * 0.091));

                // Slit windows come in mirrored pairs.
                float mirror = (_WinShape.x > 1.5 && f.x > 0.5) ? -1.0 : 1.0;
                float2 wf = float2(mirror < 0 ? 1.0 - f.x : f.x, f.y);
                float4 R = _WinRect;
                float covX = CoverP(wf.x, R.x, R.z, pw.x);
                float covY = CoverP(wf.y, R.y, R.w, pw.y);
                float area = (R.z - R.x) * (R.w - R.y) * (_WinShape.x > 1.5 ? 2.0 : 1.0);
                float farMix = saturate(pmax * 2.0 - 0.6);       // several cells per pixel: average them
                float winCov = lerp(covX * covY, area, farMix);

                // ---- wall: cladding at real scale, weathered
                float2 duv = uv * _DetailAlbedoMap_ST.xy + _DetailAlbedoMap_ST.zw;
                half3 clad = SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, duv).rgb;
                half4 cladM = SAMPLE_TEXTURE2D(_CladMask, sampler_DetailAlbedoMap, duv);
                half3 cladN = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, duv), _DetailNormalMapScale);
                half4 macro = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                half3 wallAlb = clad * _BaseColor.rgb * macro.rgb;

                // Stone sills and lintels round punched windows.
                float trimX = Cover(wf.x, R.x - _Trim.z, R.z + _Trim.z, pw.x);
                float trim = saturate(trimX * (Cover(wf.y, R.y - _Trim.x, R.y, pw.y) + Cover(wf.y, R.w, R.w + _Trim.y, pw.y))) * _Trim.w;
                trim *= 1.0 - farMix;
                half3 stoneAlb = _TrimColor.rgb * macro.rgb * (0.85 + 0.25 * cladM.g);

                half3 albW = lerp(wallAlb, stoneAlb, trim);
                half3 nW = normalize(lerp(cladN, half3(0, 0, 1), trim));
                half smW = lerp(saturate(cladM.a * _Smoothness), 0.32, trim);
                half mtW = cladM.r * _Metallic * (1.0 - trim);
                half aoW = lerp(cladM.g, 1.0, trim);

                // ---- window
                half3 albN = albW, nN = nW, emN = 0;
                half smN = smW, mtN = mtW, aoN = aoW;
                if (winCov > 0.001)
                {
                    float detailFade = nearDetail ? saturate(1.0 - (pmax - 0.025) / 0.05) : 0.0;
                    float D = (_WinShape.y / cm) * detailFade;               // recess depth, cells
                    float3 rdT = -viewTS;                                     // into the wall (true cell space)
                    rdT.z = min(rdT.z, -1e-4);
                    float3 rd = float3(rdT.x * mirror, rdT.y, rdT.z);         // in the (mirrored) window's space
                    rd.x = abs(rd.x) < 1e-5 ? 1e-5 : rd.x;
                    rd.y = abs(rd.y) < 1e-5 ? 1e-5 : rd.y;
                    float2 p0 = clamp(wf, R.xy, R.zw);
                    bool jambs = (R.z - R.x) < 0.999;
                    float tG = D / -rd.z;
                    float tX = jambs ? ((rd.x > 0 ? R.z : R.x) - p0.x) / rd.x : 1e6;
                    float tY = ((rd.y > 0 ? R.w : R.y) - p0.y) / rd.y;
                    float t = min(tG, min(tX, tY));
                    float3 hit = float3(p0, 0) + rd * t;

                    Room room = GetRoom(cellId, faceSeed);
                    if (t < tG - 1e-6)
                    {
                        // The ray meets a reveal before the glass: jamb, head or sill, shaded deeper inside.
                        bool sideHit = tX < tY;
                        half3 nr = sideHit ? half3(-sign(rdT.x), 0, 0) : half3(0, -sign(rd.y), 0);
                        float depthFrac = saturate(-hit.z / max(D, 1e-5));
                        bool sillHit = !sideHit && rd.y < 0;
                        albN = sillHit && _Trim.w > 0.5 ? stoneAlb : wallAlb * 0.92;
                        nN = nr;
                        smN = smW; mtN = mtW;
                        aoN = lerp(1.0, 0.5, depthFrac) * aoW;
                        // Room light spilling onto the reveal next to the glass.
                        emN = Lin(albN) * room.light * 0.25 * depthFrac * _EmissionColor.rgb;
                    }
                    else
                    {
                        float2 gp = hit.xy;                                    // on the glass, mirrored window space
                        float2 gpT = float2(mirror < 0 ? 1.0 - gp.x : gp.x, gp.y);

                        // Frame and glazing bars (metres from the nearest bar), anti-aliased by the pixel size there.
                        float2 wsz = (R.zw - R.xy) * cm;
                        float2 wq = saturate((gp - R.xy) / max(R.zw - R.xy, 1e-4));
                        float border = min(min(gp.x - R.x, R.z - gp.x) * (jambs ? cm : 1e3), min(gp.y - R.y, R.w - gp.y) * cm);
                        float panes = _WinShape.z + 1.0;
                        float mx = frac(wq.x * panes);
                        float mull = _WinShape.z > 0.5 ? min(mx, 1.0 - mx) * wsz.x / panes : 1e3;
                        if (!jambs) mull = min(mull, min(f.x, 1.0 - f.x) * cm);       // ribbon / curtain wall: bar at each cell line
                        float tr = _WinShape.w > 0.01 ? abs(wq.y - _WinShape.w) * wsz.y : 1e3;
                        float pix = pmax * cm;                                          // pixel size, metres
                        float frameCov = 1.0 - smoothstep(-0.5 * pix, 0.5 * pix, border - 0.06);
                        frameCov = max(frameCov, 1.0 - smoothstep(-0.5 * pix, 0.5 * pix, min(mull, tr) - 0.028));
                        frameCov = lerp(frameCov, 0.12, saturate(pix / 0.08 - 0.5));   // bars thinner than a pixel: their average

                        // Each pane sits at a slightly different angle, so reflections break up like real glass.
                        float paneId = floor(wq.x * panes) + floor(wq.y * 2.0) * 7.0;
                        float hp = Hash21(cellId * 1.7 + paneId + faceSeed * 31.0);
                        half3 nGlass = normalize(half3((hp - 0.5) * 0.035, (frac(hp * 7.13) - 0.5) * 0.035, 1.0));

                        // Far away: the room's average light, brighter towards the ceiling fixture and dimmed by
                        // curtains / blinds (the same ones Interior draws), so distant windows are not flat tiles.
                        float ck = frac(room.h1 * 7.31 + room.h3 * 3.7);
                        half cov = _LightMood.w;
                        half flatK = (ck < cov * 0.45 ? 0.6 : ck < cov * 0.8 ? 0.5 : ck < cov ? 0.75 : 1.0) * (0.7 + 0.6 * wq.y);
                        half3 roomC;
                        if (detailFade > 0.01 && (room.on > 0.5 || room.tv > 0.5))
                        {
                            roomC = Interior(gpT, rdT, room);
                            half3 flatC = room.light * 0.36 * flatK * _InteriorStrength;
                            roomC = lerp(flatC, roomC, detailFade);
                        }
                        else
                            roomC = (room.light * 0.36 * flatK + (room.tv > 0.5 ? TvLight(room) * 0.3 : half3(0, 0, 0))) * _InteriorStrength;

                        albN = lerp(_GlassColor.rgb, _FrameColor.rgb, frameCov);
                        nN = normalize(lerp(nGlass, half3(0, 0, 1), frameCov));
                        smN = lerp(0.96, 0.55, frameCov);
                        mtN = lerp(0.0, _FrameColor.a, frameCov);
                        aoN = 1.0;
                        emN = roomC * _EmissionColor.rgb * (1.0 - frameCov) * 0.9;
                    }
                }

                SurfaceData s = (SurfaceData)0;
                s.albedo = lerp(albW, albN, winCov);
                s.metallic = lerp(mtW, mtN, winCov);
                s.smoothness = lerp(smW, smN, winCov);
                s.normalTS = normalize(lerp(nW, nN, winCov));
                s.occlusion = lerp(aoW, aoN, winCov);
                s.alpha = 1;
                s.emission = emN * winCov;

                // Warm bounce from the street onto the lower floors.
                float glowH = max(_CityStreetGlow.a, 1e-3);
                s.emission += s.albedo * _CityStreetGlow.rgb * saturate(1.0 - input.positionWS.y / glowH) * (1.0 - winCov * 0.7);

                InputData d = (InputData)0;
                d.positionWS = input.positionWS;
                d.positionCS = input.positionCS;
                d.normalWS = normalize(TransformTangentToWorld(s.normalTS, tbn));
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
