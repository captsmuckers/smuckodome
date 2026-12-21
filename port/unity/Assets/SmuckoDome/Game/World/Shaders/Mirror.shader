// LILITH'S mirror (2026-12-20, the vampire gag): a planar mirror. Game/World/PlanarMirror.cs renders the room from the
// mirrored eye into _ReflTex (a proper camera at the reflected pose, so its picture is the reflection flipped left to right:
// sampled here at 1 - u, in the main camera's screen space). Old silver: a faint dark tint and a tarnished edge. _On 0 (no
// reflection rendered: nobody in the room, or no camera) shows plain dark glass. _Tint is over 1: the reflection camera has
// no colour grade or exposure (the game camera adds about +1 EV), matched here.
Shader "SmuckoDome/Mirror"
{
    Properties
    {
        _ReflTex ("Reflection (PlanarMirror)", 2D) = "black" {}
        _Tint ("Silver tint", Color) = (1.7, 1.6, 1.62, 1)
        _Glass ("Dark glass", Color) = (0.035, 0.03, 0.035, 1)
        _On ("Reflecting", Float) = 0
        _FlipY ("Flip v", Float) = 0
        _Edge ("Tarnished edge", Float) = 0.12
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Mirror"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_ReflTex);
            SAMPLER(sampler_ReflTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _ReflTex_ST;
                float4 _Tint;
                float4 _Glass;
                float _On;
                float _FlipY;
                float _Edge;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screen : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.screen = ComputeScreenPos(o.positionCS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 s = i.screen.xy / max(i.screen.w, 1e-5);
                s.x = 1.0 - s.x;
                if (_FlipY > 0.5)
                    s.y = 1.0 - s.y;
                half3 refl = SAMPLE_TEXTURE2D(_ReflTex, sampler_ReflTex, s).rgb * _Tint.rgb * _On;
                // tarnish: the old silver darkens toward the frame, a little uneven
                float2 e = min(i.uv, 1.0 - i.uv);
                float edge = saturate(min(e.x, e.y) / max(_Edge, 1e-3));
                float blot = 0.85 + 0.15 * sin(i.uv.x * 23.0 + sin(i.uv.y * 17.0) * 2.0);
                half3 c = refl * lerp(0.45, 1.0, edge) * blot + _Glass.rgb;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
