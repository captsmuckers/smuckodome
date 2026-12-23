// RAT RACE's rigs and vermin (Modes/TowerWars/RatMesh.cs): vertex colours, lit like the sets round them, and the small movements a mesh
// carries itself (legs, tails, wings, wheels), so that a kind is one mesh, one material and one draw call however many stand there.
//   COLOR      rgb the colour (linear), a how much of it glows
//   TEXCOORD0  x what moves (0 nothing, 1 swings about x while walking, 2 sways about y, 3 flaps about z, 4 rolls about x, 5 turns about y,
//              6 bobs while walking), y how far (radians, metres), z its own beat, w how fast
//   TEXCOORD1  xyz the joint it moves about, w gloss
//   _Anim      per thing: x the beat (it grows with the way walked), y walking 0..1, z just hit 0..1, w beats a second standing still
//   _Tint      per thing: rgb, a how strong (slowed: cold)
Shader "SmuckoDome/RatRace"
{
    Properties
    {
        _Anim("Anim", Vector) = (0,0,0,0)
        _Tint("Tint", Color) = (1,1,1,0)
        _Lift("Light of its own", Float) = 0.16
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        float _Lift;
        UNITY_INSTANCING_BUFFER_START(Rat)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Anim)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
        UNITY_INSTANCING_BUFFER_END(Rat)

        struct A
        {
            float4 pos : POSITION;
            float3 n : NORMAL;
            float4 col : COLOR;
            float4 move : TEXCOORD0;
            float4 joint : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        void Move(inout A v)
        {
            float4 an = UNITY_ACCESS_INSTANCED_PROP(Rat, _Anim);
            int k = (int)(v.move.x + 0.5);
            if (k == 0)
                return;
            float beat = (an.x + _Time.y * an.w) * v.move.w + v.move.z;
            if (k == 6)
            {
                v.pos.y += v.move.y * abs(sin(beat)) * an.y;
                return;
            }
            float a = k >= 4 ? beat : v.move.y * sin(beat) * (k == 1 ? an.y : 1.0);
            float s, c;
            sincos(a, s, c);
            float3 p = v.pos.xyz - v.joint.xyz, n = v.n;
            if (k == 1 || k == 4) { p = float3(p.x, c * p.y - s * p.z, s * p.y + c * p.z); n = float3(n.x, c * n.y - s * n.z, s * n.y + c * n.z); }
            else if (k == 3) { p = float3(c * p.x - s * p.y, s * p.x + c * p.y, p.z); n = float3(c * n.x - s * n.y, s * n.x + c * n.y, n.z); }
            else { p = float3(c * p.x + s * p.z, p.y, c * p.z - s * p.x); n = float3(c * n.x + s * n.z, n.y, c * n.z - s * n.x); }
            v.pos.xyz = p + v.joint.xyz;
            v.n = n;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            struct V
            {
                float4 cs : SV_POSITION;
                float3 ws : TEXCOORD0;
                float3 n : TEXCOORD1;
                float4 col : TEXCOORD2;
                float2 fogGloss : TEXCOORD3;
                float4 tint : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            V vert(A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                Move(v);
                VertexPositionInputs p = GetVertexPositionInputs(v.pos.xyz);
                o.cs = p.positionCS;
                o.ws = p.positionWS;
                o.n = TransformObjectToWorldNormal(v.n);
                o.col = v.col;
                o.fogGloss = float2(ComputeFogFactor(p.positionCS.z), v.joint.w);
                o.tint = UNITY_ACCESS_INSTANCED_PROP(Rat, _Tint);
                o.tint.rgb = lerp(float3(1, 1, 1), o.tint.rgb, o.tint.a);
                o.tint.a = UNITY_ACCESS_INSTANCED_PROP(Rat, _Anim).z;
                return o;
            }

            half3 Shade(Light l, half3 n, half3 v, half3 albedo, half gloss)
            {
                half at = l.distanceAttenuation * l.shadowAttenuation;
                half lit = saturate((dot(n, l.direction) + 0.35) / 1.35) * at;
                half3 h = SafeNormalize(l.direction + v);
                half sp = pow(saturate(dot(n, h)), exp2(3.0 + 6.0 * gloss)) * gloss * at;
                return l.color * (albedo * lit + sp * 0.8);
            }

            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 albedo = i.col.rgb * i.tint.rgb;
                half3 n = normalize(i.n);
                half3 v = GetWorldSpaceNormalizeViewDir(i.ws);
                half gloss = i.fogGloss.y;
                half4 mask = half4(1, 1, 1, 1);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws), i.ws, mask);
                half3 amb = albedo * (SampleSH(n) + _Lift * (0.75 + 0.25 * n.y));
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.cs));
                    amb *= ao.indirectAmbientOcclusion;
                #endif
                half3 col = amb + Shade(sun, n, v, albedo, gloss);
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.ws;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                    uint count = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    UNITY_LOOP for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                    {
                        Light l = GetAdditionalLight(li, i.ws, mask);
                        col += Shade(l, n, v, albedo, gloss);
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, i.ws, mask);
                        col += Shade(l, n, v, albedo, gloss);
                    LIGHT_LOOP_END
                #endif
                // (a cool edge from the street behind: it lifts a thing off the wet ground)
                half rim = pow(1.0 - saturate(dot(n, v)), 3.0);
                col += rim * (0.10 + 0.25 * albedo) * half3(0.75, 0.88, 1.1);
                col = lerp(col, albedo * 1.7, i.col.a);
                col += i.tint.a * half3(0.30, 0.24, 0.20);
                return half4(MixFog(col, i.fogGloss.x), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 vert(A v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Move(v);
                float3 ws = TransformObjectToWorld(v.pos.xyz), n = TransformObjectToWorldNormal(v.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 d = normalize(_LightPosition - ws);
                #else
                    float3 d = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, d)));
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            float4 vert(A v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Move(v);
                return TransformObjectToHClip(v.pos.xyz);
            }
            half frag(float4 cs : SV_POSITION) : SV_Target { return cs.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct V { float4 cs : SV_POSITION; float3 n : TEXCOORD0; };
            V vert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                Move(v);
                o.cs = TransformObjectToHClip(v.pos.xyz);
                o.n = TransformObjectToWorldNormal(v.n);
                return o;
            }
            half4 frag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
