// The art style test's lit shader (Game/World/ArtLook.cs, --art=A|B): URP Lit's properties and its shadow / depth /
// depth-normals passes, with a stylised forward pass driven by globals ArtLook sets once per look:
//   _SD_Bands   0 = smooth light, n = toon bands (look A: hard 2-tone ramp)
//   _SD_Wrap    wrapped diffuse (0 = Lambert; 0.5 = soft painterly falloff, look B)
//   _SD_ShadowTint  the colour the shaded side multiplies toward (cool shadows)
//   _SD_Rim / _SD_RimColor / _SD_RimPower   rim light
//   _SD_Spec / _SD_SpecHard   specular strength, 1 = a hard toon highlight
//   _SD_AmbSky / _SD_AmbGround   hemisphere tint on the ambient (sky above, bounce below)
// Being URP Lit's CBUFFER, every Mats call (colour, emission, see-through) works on it unchanged.
Shader "SmuckoDome/Stylized"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        [HDR] _EmissionColor("Emission Color", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "white" {}
        _Surface("__surface", Float) = 0.0
        _Blend("__blend", Float) = 0.0
        _Cull("__cull", Float) = 2.0
        [HideInInspector] _AlphaClip("__clip", Float) = 0.0
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _SrcBlendAlpha("__srcA", Float) = 1.0
        [HideInInspector] _DstBlendAlpha("__dstA", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend[_SrcBlend][_DstBlend], [_SrcBlendAlpha][_DstBlendAlpha]
            ZWrite[_ZWrite]
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local_fragment _ _EMISSION
            #pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float _SD_Bands, _SD_Wrap, _SD_Rim, _SD_RimPower, _SD_Spec, _SD_SpecHard;
            half4 _SD_ShadowTint, _SD_RimColor, _SD_AmbSky, _SD_AmbGround;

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
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogCoord : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogCoord = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // a light's diffuse term: wrapped, then banded (toon) when _SD_Bands > 0
            half Ramp(half ndl, half atten)
            {
                half d = saturate((ndl + _SD_Wrap) / (1.0 + _SD_Wrap)) * atten;
                if (_SD_Bands > 0.5)
                {
                    half s = d * _SD_Bands;
                    d = (floor(s) + smoothstep(0.42, 0.58, frac(s))) / _SD_Bands;
                }
                return d;
            }

            // the sun bands its shadow too; a lamp bands only its angle (its falloff stays smooth, or a dim lamp's light
            // rounds down to nothing)
            half3 Shade(Light l, half3 n, half3 v, half3 albedo, half spec, bool sun)
            {
                half lit = sun ? Ramp(dot(n, l.direction), l.distanceAttenuation * l.shadowAttenuation)
                               : Ramp(dot(n, l.direction), 1.0) * l.distanceAttenuation * l.shadowAttenuation;
                half3 h = SafeNormalize(l.direction + v);
                half sp = pow(saturate(dot(n, h)), exp2(10.0 * _Smoothness + 1.0));
                sp = lerp(sp, smoothstep(0.45, 0.55, sp), _SD_SpecHard) * _SD_Spec * spec * lit;
                half3 tint = lerp(_SD_ShadowTint.rgb, 1.0, lit);
                return l.color * (albedo * lit * tint + sp);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 tex = SampleAlbedoAlpha(i.uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap));
                half3 albedo = tex.rgb * _BaseColor.rgb;
                half alpha = tex.a * _BaseColor.a;
                #if defined(_ALPHATEST_ON)
                    clip(alpha - _Cutoff);
                #endif
                half3 n = normalize(i.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                half4 shadowMask = half4(1, 1, 1, 1);
                Light main = GetMainLight(sc, i.positionWS, shadowMask);
                half spec = lerp(0.04, 1.0, _Metallic) + _Smoothness * 0.5;

                half3 amb = SampleSH(n) * lerp(_SD_AmbGround.rgb, _SD_AmbSky.rgb, n.y * 0.5 + 0.5);
                half3 col = albedo * amb * lerp(_SD_ShadowTint.rgb, 1.0, 0.5);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(suv);
                    col *= ao.indirectAmbientOcclusion;
                #endif
                col += Shade(main, n, v, albedo, spec, true);

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint count = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    UNITY_LOOP for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                    {
                        Light l = GetAdditionalLight(li, i.positionWS, shadowMask);
                        col += Shade(l, n, v, albedo, spec, false);
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, i.positionWS, shadowMask);
                        col += Shade(l, n, v, albedo, spec, false);
                    LIGHT_LOOP_END
                #endif

                half fres = pow(1.0 - saturate(dot(n, v)), _SD_RimPower);
                if (_SD_Bands > 0.5)
                    fres = smoothstep(0.45, 0.55, fres);
                half up = saturate(dot(n, main.direction) * 0.5 + 0.5);
                col += _SD_RimColor.rgb * fres * _SD_Rim * (0.35 + 0.65 * up) * max(albedo, 0.25);

                #if defined(_EMISSION)
                    col += _EmissionColor.rgb;
                #endif
                col = MixFog(col, i.fogCoord);
                return half4(col, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull[_Cull]
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull[_Cull]
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull[_Cull]
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
