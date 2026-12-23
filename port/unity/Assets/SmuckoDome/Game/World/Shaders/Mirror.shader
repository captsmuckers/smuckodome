// LILITH'S mirrors (2026-12-20, the vampire gag; 2026-12-21, the owner: "terrible and distracting"): old silvered glass.
// _On 1: Game/World/PlanarMirror.cs renders the room from the mirrored eye into _ReflTex (its picture is the reflection flipped
// left to right: sampled at 1 - u in the main camera's screen space; HDR and linear, so the game camera's own exposure and tone
// mapping treat it like the rest of the view). It is shown as an old mirror would: dimmer than the room, a little soft, softer
// and darker toward the frame, foxed. _On 0: no reflection at all: tarnished near-black glass with a faint warm glow that slides
// over it as you move (the chandelier, from its place in the room): a mirror from outside the lounge, too far off, or seen in another.
Shader "SmuckoDome/Mirror"
{
    Properties
    {
        _ReflTex ("Reflection (PlanarMirror)", 2D) = "black" {}
        _Tint ("Silver tint", Color) = (1.0, 0.88, 0.84, 1)
        _Glass ("Dark glass", Color) = (0.012, 0.009, 0.01, 1)
        _On ("Reflecting", Float) = 0
        _FlipY ("Flip v", Float) = 0
        _Edge ("Tarnished edge", Float) = 0.2
        _Age ("Tarnish and spots (1 the lounge's old silver, 0 a clean mirror)", Range(0, 1)) = 1
        _Soft ("Softness (share of the screen's height)", Float) = 0.0035
        _GlowPos ("Glow: the lamp's place (world)", Vector) = (0, 0, 0, 0)
        _GlowCol ("Glow colour", Color) = (0.5, 0.2, 0.08, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Mirror"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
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
                float4 _GlowPos;
                float4 _GlowCol;
                float _On;
                float _FlipY;
                float _Edge;
                float _Age;
                float _Soft;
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
                float4 screen : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 ws : TEXCOORD2;
                float3 n : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.screen = ComputeScreenPos(o.positionCS);
                o.uv = v.uv;
                o.n = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            float H(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float N(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                // the silver's age: eaten away from the frame inwards, unevenly, with foxing spots
                float2 e = min(i.uv, 1.0 - i.uv);
                float rag = N(i.uv * 9.0) * 0.6 + N(i.uv * 27.0) * 0.4;
                float edge = smoothstep(0.0, 1.0, saturate((min(e.x, e.y) + (rag - 0.5) * 0.09 * _Age) / max(_Edge, 1e-3)));
                float fox = smoothstep(0.66, 0.86, N(i.uv * 14.0 + 7.3) * 0.65 + N(i.uv * 41.0) * 0.35) * _Age;
                float cloud = lerp(1.0, 0.82 + 0.18 * N(i.uv * 3.1 + 2.0), _Age);
                float silver = lerp(0.12, 1.0, edge) * (1.0 - 0.6 * fox) * cloud;
                half3 c;
                if (_On > 0.5)
                {
                    float2 s = i.screen.xy / max(i.screen.w, 1e-5);
                    s.x = 1.0 - s.x;
                    if (_FlipY > 0.5)
                        s.y = 1.0 - s.y;
                    float r = _Soft * lerp(0.25, 1.0, _Age) * (1.0 + 2.5 * (1.0 - edge));
                    float2 a = float2(r * _ScreenParams.y / _ScreenParams.x, r);
                    half3 sum = SAMPLE_TEXTURE2D(_ReflTex, sampler_ReflTex, s).rgb * 2.0;
                    [unroll] for (int k = 0; k < 10; k++)
                    {
                        float an = k * 2.39996, q = sqrt((k + 0.5) / 10.0);
                        sum += min(SAMPLE_TEXTURE2D(_ReflTex, sampler_ReflTex, s + float2(cos(an), sin(an)) * q * a).rgb, 1.2);
                    }
                    sum /= 12.0;
                    // (highlights held down: nothing in the glass outshines the room; a little of the colour gone)
                    sum = sum / (1.0 + 0.7 * max(sum.r, max(sum.g, sum.b)));
                    sum = lerp(dot(sum, half3(0.3, 0.59, 0.11)).xxx, sum, 0.8);
                    c = sum * _Tint.rgb * silver;
                }
                else
                {
                    float3 v = normalize(i.ws - _WorldSpaceCameraPos), rd = reflect(v, normalize(i.n));
                    float3 to = normalize(_GlowPos.xyz - i.ws);
                    float g = saturate(dot(rd, to));
                    c = (_GlowCol.rgb * (pow(g, 26.0) + 0.3 * pow(g, 5.0)) + half3(0.05, 0.013, 0.011) * (0.65 + 0.35 * rd.y)) * silver;
                }
                return half4(c + _Glass.rgb * (0.7 + 0.6 * rag), 1);
            }
            ENDHLSL
        }
    }
}
