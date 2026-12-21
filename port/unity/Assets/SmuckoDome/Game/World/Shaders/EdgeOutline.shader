// The art style test's ink lines (look A; Game/World/ArtLook.cs): a full-screen pass (URP FullScreenPassRendererFeature
// on Settings/URP_Renderer_Look) that darkens pixels where the depth or the normal jumps between neighbours.
//   _SD_Ink (rgb colour, a strength), _SD_InkWidth (pixels at 720p), _SD_InkDepth (relative depth jump), _SD_InkNormal
Shader "SmuckoDome/EdgeOutline"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always
        Pass
        {
            Name "Ink"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            half4 _SD_Ink;
            float _SD_InkWidth, _SD_InkDepth, _SD_InkNormal;

            float Eye(float2 uv) { return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams); }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord;
                half4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float2 px = _SD_InkWidth * (_ScreenParams.y / 720.0) / _ScreenParams.xy;
                float d = Eye(uv);
                float3 n = SampleSceneNormals(uv);
                float2 offs[4] = { float2(px.x, 0), float2(-px.x, 0), float2(0, px.y), float2(0, -px.y) };
                float de = 0, ne = 0;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float dk = Eye(uv + offs[k]);
                    de = max(de, (dk - d) / max(d, 0.01));   // (only the near side of a jump inks: one line, not two)
                    ne = max(ne, 1.0 - dot(n, SampleSceneNormals(uv + offs[k])));
                }
                float e = max(smoothstep(_SD_InkDepth, _SD_InkDepth * 2.0, de), smoothstep(_SD_InkNormal, _SD_InkNormal * 1.6, ne));
                e *= saturate(1.0 - d / 120.0) * _SD_Ink.a;   // (fades out far away: no noise on the horizon)
                col.rgb = lerp(col.rgb, min(col.rgb * 0.3, _SD_Ink.rgb), e);   // (never lighter than the surface: dark rooms keep dark lines)
                return col;
            }
            ENDHLSL
        }
    }
}
