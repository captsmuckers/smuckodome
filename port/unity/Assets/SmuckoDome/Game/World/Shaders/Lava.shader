// games/floor_is_lava/game.gd:1393-1452 LAVA_SHADER: the Floor Is Lava lava, unshaded, back faces culled (a ghost under it
// sees its room's ceiling, not a glowing lid). Moving Voronoi cells: deep red / crust plates, orange seams, yellow-hot
// cracks pulsing per cell, small fast bubbles on top; the surface bobs a little. (Godot also brightens it where it
// meets a wall, from the depth texture: _Rim, which FloorIsLava's LavaDepthRim sets to 1 only while it has turned the
// camera's depth texture on; the URP asset keeps none by default. Drawn at the transparent queue's start, after URP's
// depth copy, but opaque: no blend, it writes depth.)
Shader "SmuckoDome/Lava"
{
    Properties
    {
        _Scale ("Cells per metre", Float) = 0.55
        _Rim ("Wall rim (needs the depth texture)", Float) = 0
        _Crust ("A foundry's melt: dark crust, thin cracks (0: the cartoon lava)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" }
        Pass
        {
            Name "Lava"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Scale;
                float _Rim;
                float _Crust;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 wpos : TEXCOORD0;
                float eye : TEXCOORD1;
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
                UNITY_SETUP_INSTANCE_ID(v);
                float3 w = TransformObjectToWorld(v.positionOS.xyz);
                float t = _Time.y;
                // (Godot's world z is Unity's -z: the pattern only needs to move, not to match)
                w.y += sin(w.x * 0.8 + t * 1.3) * 0.025 + cos(w.z * 1.1 + t * 0.9) * 0.025;
                o.wpos = w;
                o.positionCS = TransformWorldToHClip(w);
                o.eye = -TransformWorldToView(w).z;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.wpos.xz * _Scale + float2(t * 0.04, t * 0.025);
                float3 c = cells(p, t * 0.35);
                float edge = c.y - c.x;
                float3 deep = float3(0.62, 0.06, 0.02);
                float3 mid = float3(1.0, 0.36, 0.04);
                float3 hot = float3(1.0, 0.86, 0.25);
                float3 crust = float3(0.2, 0.06, 0.04);
                float w = 0.5 + 0.5 * sin(t * 0.7 + c.z * 30.0);
                float3 col = c.z > 0.55 ? crust : deep;
                if (edge < 0.22) col = mid;
                if (edge < 0.07 + 0.03 * w) col = hot;
                float3 b = cells(i.wpos.xz * 1.6 - float2(t * 0.09, 0.0), t);
                if (b.x < 0.09 + 0.04 * w) col = lerp(col, hot, 0.7);
                if (_Crust > 0.0)
                {
                    // plates of crust, darker in their middle, mottled; the heat between them fades from yellow over orange to a dull red. Each
                    // plate has its own breath
                    float slow = 1.0 + 0.28 * sin(t * 0.8 + c.z * 30.0);
                    float3 g = cells(i.wpos.xz * 2.3 + c.z * 7.0, 0.0);
                    float3 rock = lerp(float3(0.030, 0.020, 0.020), float3(0.075, 0.042, 0.034), g.z) * (0.75 + 0.5 * smoothstep(0.0, 0.25, g.y - g.x));
                    // small cracks in the plates: what one sees with one's nose just over it
                    float3 s = cells(i.wpos.xz * 1.9 + float2(c.z * 11.0, t * 0.02), t * 0.12);
                    float fine = exp(-(s.y - s.x) * 22.0) * smoothstep(0.75, 0.15, edge) * (0.35 + 0.65 * s.z);
                    float heat = exp(-edge * 15.0) * slow;
                    float glow = exp(-edge * 6.0) * (0.25 + 0.6 * c.z);
                    float3 melt = rock + float3(0.34, 0.030, 0.004) * glow + float3(1.0, 0.27, 0.025) * heat + float3(0.5, 0.48, 0.16) * exp(-edge * 42.0) + float3(0.85, 0.17, 0.02) * fine;
                    col = lerp(col, melt, _Crust);
                }
                if (_Rim > 0.0)
                {
                    // brighter where it meets a wall: the scene's depth behind this pixel is within 0.18 m
                    float2 uv = i.positionCS.xy / _ScaledScreenParams.xy;
                    float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    float r = 1.0 - smoothstep(0.0, 0.18, scene - i.eye);
                    col = lerp(col, hot, r * _Rim);
                }
                return half4(col * 1.25, 1.0);
            }
            ENDHLSL
        }
    }
}
