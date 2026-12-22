// A painted sky (Kart's Pirate Cove; port-only): a dome round the camera with a picture on it, drawn at the far plane after the game's own
// skybox and before anything see-through, so only where nothing else is. No fog. _Color may be over 1 (a sun, lightning).
Shader "SmuckoDome/PaintedSky"
{
    Properties
    {
        _BaseMap ("Picture", 2D) = "white" {}
        [HDR] _Color ("Tint", Color) = (1, 1, 1, 1)
        _SunDir ("Toward the sun (0: none)", Vector) = (0, 0, 0, 0)
        [HDR] _Sun ("Its colour", Color) = (5, 3.6, 1.9, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-490" }
        Pass
        {
            Name "PaintedSky"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _Color, _SunDir, _Sun;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 d : TEXCOORD1; };
            V vert(A a)
            {
                V o;
                float3 w = TransformObjectToWorld(a.p.xyz);
                o.d = w - _WorldSpaceCameraPos;
                o.p = TransformWorldToHClip(w);
                #if UNITY_REVERSED_Z
                    o.p.z = o.p.w * 1.0e-7;
                #else
                    o.p.z = o.p.w * 0.9999999;
                #endif
                o.uv = a.uv;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _Color.rgb;
                float s = dot(normalize(i.d), normalize(_SunDir.xyz + float3(0, 1e-5, 0)));
                float on = step(0.01, dot(_SunDir.xyz, _SunDir.xyz));
                c += on * _Sun.rgb * (smoothstep(0.99885, 0.99915, s) + 0.10 * pow(saturate(s), 180.0) + 0.07 * pow(saturate(s), 22.0) + 0.035 * pow(saturate(s), 5.0));
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
