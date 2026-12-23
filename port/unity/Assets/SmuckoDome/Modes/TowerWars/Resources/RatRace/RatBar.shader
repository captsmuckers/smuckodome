// RAT RACE: a health bar over the vermin (one quad each, always turned to the camera, all in one draw call). _Anim.x = health 0..1.
Shader "SmuckoDome/RatBar"
{
    Properties { _Anim("Anim", Vector) = (1,0,0,0) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            UNITY_INSTANCING_BUFFER_START(Rat)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Anim)
            UNITY_INSTANCING_BUFFER_END(Rat)
            struct A { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float hp : TEXCOORD1; };
            V vert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                float4x4 m = GetObjectToWorldMatrix();
                float2 size = float2(length(m._m00_m10_m20), length(m._m01_m11_m21));
                float3 at = mul(UNITY_MATRIX_V, float4(m._m03_m13_m23, 1)).xyz;
                at.xy += v.pos.xy * size;
                o.cs = mul(UNITY_MATRIX_P, float4(at, 1));
                o.uv = v.pos.xy + 0.5;
                o.hp = UNITY_ACCESS_INSTANCED_PROP(Rat, _Anim).x;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float2 e = min(i.uv, 1 - i.uv) / max(fwidth(i.uv), 1e-5);
                half3 c = i.uv.x <= i.hp ? lerp(half3(0.85, 0.06, 0.04), half3(0.16, 0.75, 0.10), smoothstep(0.25, 0.65, i.hp)) : half3(0.02, 0.02, 0.025);
                return half4(min(e.x, e.y) < 1.0 ? half3(0, 0, 0) : c, 1);
            }
            ENDHLSL
        }
    }
}
