// The yard's ground (App/Yard/YardLook.Ground, port-only): one flat sheet, asphalt, dirt and dry weeds laid in metres and mixed by a
// painted map of the whole lot (_Map: r dirt, g weeds, b wet, a how worn / dark), so nothing repeats and no edge is straight.
// Wet spots go dark and smooth: the lamps and the evening sky shine in them. URP's own lighting, shadows, contact shading and fog.
Shader "SmuckoDome/LotGround"
{
    Properties
    {
        _Asphalt ("Asphalt", 2D) = "grey" {}
        _Dirt ("Dirt", 2D) = "grey" {}
        _Weeds ("Weeds", 2D) = "grey" {}
        _Map ("The lot (r dirt, g weeds, b wet, a wear)", 2D) = "black" {}
        _AsphaltC ("Asphalt's tint", Color) = (1, 1, 1, 1)
        _DirtC ("Dirt's tint", Color) = (1, 1, 1, 1)
        _WeedsC ("Weeds' tint", Color) = (1, 1, 1, 1)
        _Lot ("The map's corner (xz) and size (zw), m", Vector) = (-32, -28, 64, 48)
        _Tile ("Metres a tile (asphalt, dirt, weeds)", Vector) = (5, 6, 5, 0)
        _Sky ("The sky in a puddle", Color) = (0.2, 0.24, 0.42, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _AsphaltC, _DirtC, _WeedsC, _Lot, _Tile, _Sky;
            CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Asphalt); SAMPLER(sampler_Asphalt);
            TEXTURE2D(_Dirt);
            TEXTURE2D(_Weeds);
            TEXTURE2D(_Map); SAMPLER(sampler_Map);
            struct A { float4 p : POSITION; };
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float fog : TEXCOORD1; };
            V vert(A a)
            {
                V o;
                o.w = TransformObjectToWorld(a.p.xyz);
                o.p = TransformWorldToHClip(o.w);
                o.fog = ComputeFogFactor(o.p.z);
                return o;
            }
            half Grey(half3 c) { return dot(c, half3(0.3, 0.59, 0.11)); }
            half4 frag(V i) : SV_Target
            {
                float2 p = i.w.xz;
                half4 m = SAMPLE_TEXTURE2D(_Map, sampler_Map, (p - _Lot.xy) / _Lot.zw);
                // (each layer twice, at two scales and turns: the tile doesn't show)
                float2 q = float2(p.x * 0.8 + p.y * 0.6, p.y * 0.8 - p.x * 0.6);
                // (each picture over its own mean, so the tints are the layers' real colours whatever the pack's exposure)
                half3 a = SAMPLE_TEXTURE2D(_Asphalt, sampler_Asphalt, p / _Tile.x).rgb;
                a = lerp(a, SAMPLE_TEXTURE2D(_Asphalt, sampler_Asphalt, q / (_Tile.x * 2.7)).rgb, 0.45);
                a /= max(Grey(SAMPLE_TEXTURE2D_LOD(_Asphalt, sampler_Asphalt, p, 12).rgb), 0.01);
                half3 d = SAMPLE_TEXTURE2D(_Dirt, sampler_Asphalt, q / _Tile.y).rgb / max(Grey(SAMPLE_TEXTURE2D_LOD(_Dirt, sampler_Asphalt, p, 12).rgb), 0.01);
                half3 g = SAMPLE_TEXTURE2D(_Weeds, sampler_Asphalt, p / _Tile.z).rgb / max(Grey(SAMPLE_TEXTURE2D_LOD(_Weeds, sampler_Asphalt, p, 12).rgb), 0.01);
                half ha = Grey(a), hd = Grey(d), hg = Grey(g);
                // the layer that stands higher wins at the seam: a ragged edge, not a blur
                half dk = saturate((m.r - 0.5 + (hd - ha) * 0.3) * 4.0);
                half gk = saturate((m.g - 0.5 + (hg - hd) * 0.3) * 4.0);
                a = lerp(ha.xxx, a, 0.3) * _AsphaltC.rgb;
                d = lerp(hd.xxx, d, 0.3) * _DirtC.rgb;
                g = lerp(hg.xxx, g, 0.5) * _WeedsC.rgb;
                half3 c = lerp(lerp(a, d, dk), g, gk) * lerp(0.7, 1.25, m.a);
                half wet = smoothstep(0.36, 0.5, m.b - gk * 0.4 - (ha - 1.0) * 0.15);
                c *= lerp(1.0, 0.42, wet);

                half3 n = half3(0, 1, 0);
                half3 v = GetWorldSpaceNormalizeViewDir(i.w);
                half smooth = lerp(0.12, 0.93, wet);
                float2 suv = GetNormalizedScreenSpaceUV(i.p);
                half occl = 1.0, direct = 1.0;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(suv);
                    occl = ao.indirectAmbientOcclusion; direct = ao.directAmbientOcclusion;
                #endif
                half3 amb = SampleSH(n);
                half3 col = c * lerp(Grey(amb).xxx, amb, 0.45) * occl;   // (the sky's blue on the sun's red made the asphalt purple)
                BRDFData b;
                half alpha = 1.0;
                InitializeBRDFData(c, 0.0, half3(0.04, 0.04, 0.04), smooth, alpha, b);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.w), i.w, half4(1, 1, 1, 1));
                col += LightingPhysicallyBased(b, sun, n, v) * direct;
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.w;
                    inputData.normalizedScreenSpaceUV = suv;
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, i.w, half4(1, 1, 1, 1));
                        col += LightingPhysicallyBased(b, l, n, v) * direct;
                    LIGHT_LOOP_END
                #endif
                half fres = pow(1.0 - saturate(v.y), 4.0);
                col += _Sky.rgb * wet * (0.4 + 1.1 * fres) * occl;
                return half4(MixFog(col, i.fog), 1.0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct A { float4 p : POSITION; };
            float4 vert(A a) : SV_POSITION { return TransformObjectToHClip(a.p.xyz); }
            half4 frag() : SV_Target { return half4(0, 1, 0, 0); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct A { float4 p : POSITION; };
            float4 vert(A a) : SV_POSITION { return TransformObjectToHClip(a.p.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
