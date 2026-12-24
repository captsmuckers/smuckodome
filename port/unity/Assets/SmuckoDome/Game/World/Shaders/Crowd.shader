// Kart's speedway (port-only): a whole stand of spectators in one mesh, moved here, so nobody costs the CPU anything. They sway,
// a slow wave runs along the stands, and whoever has a kart going by (_KartAt, set once a frame by SpeedwayView) hops and throws
// their arms up. Flags on it wave too. Vertex colours, the sun with its shadows, the ambient light, fog.
//   uv0: x = the person's own number 0..1, y = how much of a person's hop it takes, z = how far out along a flag (0 = not cloth)
//   uv1: the person's feet;  uv2: where the vertex goes with the arms up, less where it is
Shader "SmuckoDome/Crowd"
{
    Properties
    {
        _Hop ("Hop, m", Float) = 0.26
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Crowd"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Hop;
            CBUFFER_END
            float _SD_CalmLook;   // (Flashing.Reduced: 1, the crowd cheers slowly)
            float4 _KartAt[8];
            float _KartAts;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float3 own : TEXCOORD0;
                float3 foot : TEXCOORD1;
                float3 up : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half3 color : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float t = _Time.y, me = v.own.x * 6.2831;
                float3 foot = TransformObjectToWorld(v.foot);
                float near = 1e4;
                for (int i = 0; i < 8; i++)
                    if (i < _KartAts)
                        near = min(near, distance(foot.xz, _KartAt[i].xz));
                // (not everyone is as keen)
                float cheer = (1.0 - smoothstep(24.0, 46.0, near)) * (0.45 + 0.55 * v.own.x);
                float wave = pow(saturate(sin((foot.x + foot.z) * 0.045 - t * 1.1)), 24.0) * 0.8;
                float arms = saturate(max(cheer * (0.75 + 0.35 * sin(t * lerp(8.0, 2.5, _SD_CalmLook) + me * 3.0)), wave));
                float3 p = v.positionOS.xyz + v.up * arms;
                float tall = max(p.y - v.foot.y, 0.0);
                p.x += v.own.y * sin(t * 1.6 + me) * 0.035 * tall;
                p.z += v.own.y * cos(t * 1.3 + me * 2.0) * 0.03 * tall;
                p.y += v.own.y * cheer * abs(sin(t * lerp(5.5, 2.0, _SD_CalmLook) + me * 2.0)) * _Hop;
                float cloth = v.own.z;
                p += v.normalOS * cloth * sin(t * lerp(7.0, 2.5, _SD_CalmLook) + me - cloth * 5.0) * 0.22;
                p.y += cloth * cos(t * 5.0 + me - cloth * 3.0) * 0.05;
                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color.rgb;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half lit = saturate(dot(n, sun.direction) * 0.8 + 0.2) * sun.shadowAttenuation;
                half3 col = i.color * (SampleSH(n) + sun.color * lit);
                col = MixFog(col, i.fog);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
