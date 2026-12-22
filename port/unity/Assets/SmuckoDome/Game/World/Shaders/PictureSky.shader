// A painted sky all round (Kart's Boom & Sons): a picture laid by which way you look, u once round, v from straight down (0) to
// straight up (1). A skybox, so the fog leaves it alone.
Shader "SmuckoDome/PictureSky"
{
    Properties
    {
        [MainTexture] _BaseMap ("The sky", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct A { float4 p : POSITION; };
            struct V { float4 p : SV_POSITION; float3 d : TEXCOORD0; };
            V vert(A a) { V o; o.p = TransformObjectToHClip(a.p.xyz); o.d = a.p.xyz; return o; }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.d);
                float2 uv = float2(atan2(d.z, d.x) / 6.2831853 + 0.5, 0.5 + 0.5 * d.y);
                return half4(SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, 0).rgb, 1);   // (no mips: the seam where u wraps)
            }
            ENDHLSL
        }
    }
}
