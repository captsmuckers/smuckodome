// Kart's Pirate Cove (port-only): a sea. The mesh is a level sheet; each vertex's colour says what's round it: r how near something
// stands in the water (1 = at it: foam laps there), g how deep it is (0..1), b under a roof (0..1: dark, lit by _Lamps only), a how high
// its waves may be (0..1). Waves are four sines on the world's own metres and seconds, so blocks of it meet and every screen's looks alike.
// Drawn like the rest: flat bands of colour, a sheet of light toward the sun, lace of foam. Opaque, with fog and the sun's shadows.
Shader "SmuckoDome/Sea"
{
    Properties
    {
        _Deep ("Deep", Color) = (0.02, 0.13, 0.2, 1)
        _Mid ("Body", Color) = (0.03, 0.3, 0.34, 1)
        _Shoal ("Shallows", Color) = (0.16, 0.6, 0.52, 1)
        _Sky ("The sky in it", Color) = (0.42, 0.6, 0.68, 1)
        _SkySun ("The sky in it, toward the sun", Color) = (1.0, 0.74, 0.44, 1)
        _Foam ("Foam", Color) = (1, 0.95, 0.86, 1)
        _Sun ("The sun's glitter", Color) = (2.4, 1.5, 0.7, 1)
        _SunDir ("Toward the sun", Vector) = (0, 0.4, 1, 0)
        _High ("Wave height, m", Float) = 0.5
        _Flash ("A flash over it (rgb)", Color) = (0, 0, 0, 1)
        _FlashAt ("Where", Vector) = (0, 0, 0, 0)
        _LampC ("Lamps' colour", Color) = (1.6, 0.8, 0.3, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Pass
        {
            Name "Sea"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Deep, _Mid, _Shoal, _Sky, _SkySun, _Foam, _Sun, _SunDir, _Flash, _FlashAt, _LampC;
                float _High;
            CBUFFER_END
            float4 _SeaLamps[8];   // (xyz: a lamp; w: how bright)

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 w : TEXCOORD0; float4 c : TEXCOORD1; float3 n : TEXCOORD2; float2 k : TEXCOORD3; };

            float h1(float2 p) { p = frac(p * float2(0.1031, 0.1127)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 1.7); }
            float ns(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(h1(i), h1(i + float2(1, 0)), f.x), lerp(h1(i + float2(0, 1)), h1(i + float2(1, 1)), f.x), f.y);
            }
            // a net of thin light: how near the edge between two cells of a moving scatter
            float lace(float2 p, float t)
            {
                float2 i = floor(p), f = frac(p);
                float a = 8.0, b = 8.0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 g = float2(x, y);
                        float2 o = float2(h1(i + g), h1(i + g + 19.7));
                        float2 q = g + 0.5 + 0.4 * sin(t + 6.2831 * o) - f;
                        float d = dot(q, q);
                        if (d < a) { b = a; a = d; } else if (d < b) b = d;
                    }
                return sqrt(b) - sqrt(a);
            }

            // four long waves: (height, its slope x, its slope z)
            float3 swell(float2 p, float t)
            {
                float3 o = 0;
                const float4 W[4] = { float4(0.83, 0.55, 0.115, 0.42), float4(-0.35, 0.94, 0.19, 0.28), float4(0.98, -0.2, 0.31, 0.18), float4(0.45, -0.89, 0.53, 0.12) };
                for (int k = 0; k < 4; k++)
                {
                    float a = dot(p, W[k].xy) * W[k].z + t * sqrt(9.8 * W[k].z) * 0.62 + k * 1.7;
                    o.x += sin(a) * W[k].w;
                    o.yz += cos(a) * W[k].w * W[k].z * W[k].xy;
                }
                return o;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.w = TransformObjectToWorld(v.positionOS.xyz);
                float3 s = swell(o.w.xz, _Time.y) * _High * v.color.a;
                o.w.y += s.x;
                o.n = float3(-s.y, 1.0, -s.z);
                o.c = v.color;
                o.positionCS = TransformWorldToHClip(o.w);
                o.k = float2(ComputeFogFactor(o.positionCS.z), s.x);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float3 v = _WorldSpaceCameraPos - i.w;
                float far = length(v);
                v /= max(far, 0.01);
                float2 p = i.w.xz;
                // chop: two lays of ripples crossing, fading out with distance so nothing crawls
                float near = 1.0 / (1.0 + far * 0.012);
                float2 q1 = p * 0.42 + float2(t * 0.35, t * 0.22), q2 = p * 0.95 - float2(t * 0.3, -t * 0.42);
                float e = 0.22;
                float r0 = ns(q1) + 0.5 * ns(q2);
                float2 g = float2(ns(q1 + float2(e, 0)) + 0.5 * ns(q2 + float2(e, 0)), ns(q1 + float2(0, e)) + 0.5 * ns(q2 + float2(0, e))) - r0;
                float3 n = normalize(i.n + float3(-g.x, 0, -g.y) * (0.35 + 0.8 * near));
                float open = saturate(i.c.a * 1.6);
                // the body: bands of depth and of the waves' own height
                float deep = saturate(i.c.g + (r0 - 0.75) * 0.22);
                float3 col = lerp(_Shoal.rgb, _Mid.rgb, smoothstep(0.05, 0.42, deep));
                col = lerp(col, _Deep.rgb, smoothstep(0.45, 1.0, deep) * 0.85);
                float crest = i.k.y / max(_High, 0.01);
                col += _Mid.rgb * 0.45 * smoothstep(0.1, 0.75, crest + (r0 - 0.75) * 0.7) * open;
                col *= 0.86 + 0.28 * smoothstep(0.62, 0.68, r0);
                // the sky on it, more the flatter you look
                float fres = pow(1.0 - saturate(dot(n, v)), 4.0);
                float sunward = pow(saturate(dot(normalize(-v.xz + 0.0001), normalize(_SunDir.xz))), 3.0);
                col = lerp(col, lerp(_Sky.rgb, _SkySun.rgb, sunward), saturate(fres * 0.62));
                // the sun: a road of hard-edged sparks
                float3 L = normalize(_SunDir.xyz);
                float s = saturate(dot(reflect(-v, n), L));
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                    float shade = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.w));
                    shade = lerp(shade, 1.0, saturate((far - 22.0) / 7.0));
                #else
                    float shade = 1.0;
                #endif
                float glit = smoothstep(0.984, 0.991, s + 0.014 * (r0 - 0.75)) * 0.75 + 0.13 * smoothstep(0.9, 0.98, s);
                col = col * lerp(0.62, 1.0, shade) + _Sun.rgb * glit * shade * (1.0 - i.c.b) * 0.8;
                // foam: laps in lines round whatever stands in it, lace behind them, caps on the open sea
                float edge = i.c.r + 0.1 * (ns(p * 0.8 + t * 0.3) - 0.5);
                float net = lace(p * 0.62 + (r0 - 0.7) * 0.5, t * 0.7);
                float lap = frac(edge * 2.2 - t * 0.22 + 0.4 * ns(p * 0.22));
                float foam = smoothstep(0.8, 0.86, edge + 0.12 * (1.0 - smoothstep(0.0, 0.3, net)));
                foam = max(foam, smoothstep(0.72, 0.8, lap) * smoothstep(0.3, 0.6, edge) * smoothstep(0.42, 0.3, net * edge));
                foam = max(foam, (1.0 - smoothstep(0.03, 0.1, net)) * smoothstep(0.35, 0.8, edge) * 0.85);
                float cap = smoothstep(0.62, 0.9, crest + 0.55 * (ns(p * 0.35 + 7.0) - 0.4)) * open;
                foam = max(foam, cap * (1.0 - smoothstep(0.05, 0.2, net)) * 0.9);
                float3 white = _Foam.rgb * lerp(0.6, 1.0, shade);
                // a roof over it: only lamps light it, each a broken streak
                float3 dark = lerp(col, _Deep.rgb, 0.75) * 0.62;
                float3 lamps = 0;
                for (int k = 0; k < 8; k++)
                {
                    float3 d = _SeaLamps[k].xyz - i.w;
                    float l = max(length(d), 0.5);
                    float sp = saturate(dot(reflect(-v, normalize(n * float3(0.6, 1, 0.6))), d / l));
                    lamps += _LampC.rgb * _SeaLamps[k].w * (smoothstep(0.93, 0.985, sp) + 3.0 / (6.0 + l * l));
                }
                col = lerp(col, dark + lamps, i.c.b);
                white = lerp(white, _Foam.rgb * (0.28 + lamps * 0.6), i.c.b);
                // guns
                float3 f = _FlashAt.xyz - i.w;
                float fl = max(length(f), 1.0);
                col += _Flash.rgb * (40.0 / (90.0 + fl * fl)) * (0.5 + smoothstep(0.86, 0.97, saturate(dot(reflect(-v, n), f / fl))));   // (near the gun only)
                col = lerp(col, white, saturate(foam));
                return half4(MixFog(col, i.k.x), 1.0);
            }
            ENDHLSL
        }
    }
}
