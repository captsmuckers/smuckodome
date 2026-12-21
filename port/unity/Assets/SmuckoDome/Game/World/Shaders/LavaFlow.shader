// Kart's Mount Kaboom (port-only): lava that runs along a mesh, for the falls, the streams down the mountain, the tongues
// over the road and the glowing pools and bombs. Unshaded, both sides, with fog. The pattern is Lava.shader's (moving
// Voronoi cells) with eddies of noise, dark crust to deep red, orange and yellow-hot seams, laid in the mesh's UVs (metres: u across, v along
// the flow, from the spring to the end) and stretched along it. The vertex alpha is how much lava there is (1 = whole, 0 = none): it
// breaks up into ragged blobs in between, cut out, never see-through. _Cover does the same to the whole mesh.
Shader "SmuckoDome/LavaFlow"
{
    Properties
    {
        _Scale ("Cells per metre", Float) = 0.7
        _Stretch ("Stretch along the flow", Float) = 2.6
        _Flow ("Flow, m/s", Float) = 2.0
        _Crust ("Crust, 0..1", Range(0, 1)) = 0.35
        _Glow ("Brightness", Float) = 1.2
        _Cover ("Cover, 0..1", Range(0, 1)) = 1.0
        _Near ("Gone this near the camera, m (0 = never)", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Pass
        {
            Name "LavaFlow"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Scale;
                float _Stretch;
                float _Flow;
                float _Crust;
                float _Glow;
                float _Cover;
                float _Near;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float cover : TEXCOORD1;
                float fog : TEXCOORD2;
                float3 wpos : TEXCOORD3;
            };

            float2 h2(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            // (nearest distance, second nearest, the nearest cell's id)
            float3 cells(float2 p, float t)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float d1 = 8.0, d2 = 8.0, id = 0.0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 g = float2(x, y);
                        float2 o = h2(i + g);
                        float2 q = g + 0.5 + 0.38 * sin(t + 6.2831 * o) - f;
                        float d = dot(q, q);
                        if (d < d1) { d2 = d1; d1 = d; id = o.x; }
                        else if (d < d2) { d2 = d; }
                    }
                return float3(sqrt(d1), sqrt(d2), id);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.wpos = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.wpos);
                o.uv = v.uv;
                o.cover = v.color.a;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float n2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = h2(i).x, b = h2(i + float2(1, 0)).x, c = h2(i + float2(0, 1)).x, d = h2(i + float2(1, 1)).x;
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 m = float2(i.uv.x, i.uv.y - t * _Flow);
                float2 p = m * _Scale * float2(1.0, 1.0 / max(_Stretch, 0.01));
                // eddies: the flow bends itself (two lays of noise, the second slower, so it never looks like a sliding picture)
                float2 slow = float2(i.uv.x, i.uv.y - t * _Flow * 0.55) * _Scale * float2(1.0, 1.0 / max(_Stretch, 0.01));
                float2 q = float2(n2(p * 1.7 + 3.1), n2(p * 1.7 + 17.7)) - 0.5;
                float w = n2(slow * 1.3 + q * 1.6 + 7.0);
                float fine = n2(p * 5.3 + q * 3.0);
                float3 c = cells(p + q * 0.9, t * 0.4);
                float edge = c.y - c.x;
                // where it thins out it breaks up, cell by cell
                float cover = i.cover * _Cover;
                // a curtain parts for the camera that goes through it: whole at twice _Near, torn open, gone at _Near
                if (_Near > 0.0)
                    cover *= smoothstep(_Near, _Near * 2.0, distance(i.wpos, _WorldSpaceCameraPos));
                float keep = cover * 1.5 - (1.0 - saturate(edge * 1.6)) * 0.35 - w * 0.4;
                clip(cover > 0.98 ? 1.0 : keep - 0.25);
                // how hot it is here: the body, brighter seams between its plates, dark crust riding on it
                float heat = 0.24 + 0.42 * w + 0.16 * (fine - 0.5);
                heat += 0.42 * (1.0 - smoothstep(0.02, 0.16, edge)) * (0.35 + 0.65 * w);
                float crust = smoothstep(1.0 - _Crust * 0.62, 1.06 - _Crust * 0.62, c.z * 0.6 + (1.0 - w) * 0.55) * smoothstep(0.1, 0.24, edge);
                heat = lerp(heat, 0.05 + 0.1 * fine, crust);
                if (cover <= 0.98)
                    heat += 0.35 * (1.0 - smoothstep(0.25, 0.42, keep));   // (a hot rim along its ragged edge)
                float3 col = lerp(float3(0.1, 0.02, 0.015), float3(0.78, 0.07, 0.01), smoothstep(0.08, 0.4, heat));
                col = lerp(col, float3(1.0, 0.3, 0.03), smoothstep(0.38, 0.66, heat));
                col = lerp(col, float3(1.0, 0.74, 0.22), smoothstep(0.68, 0.98, heat));
                col *= _Glow;
                col = MixFog(col, i.fog);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
