// The art style test's sky (Game/World/ArtLook.cs): a three-colour gradient skybox (top, horizon, ground below) from
// globals ArtLook updates each frame from the camera's clear colour, so a mode's own sky colour still leads.
Shader "SmuckoDome/SkyGradient"
{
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
            half4 _SD_SkyTop, _SD_SkyHorizon, _SD_SkyGround;
            struct A { float4 p : POSITION; };
            struct V { float4 p : SV_POSITION; float3 d : TEXCOORD0; };
            V vert(A a) { V o; o.p = TransformObjectToHClip(a.p.xyz); o.d = a.p.xyz; return o; }
            half4 frag(V i) : SV_Target
            {
                float y = normalize(i.d).y;
                half3 c = y > 0 ? lerp(_SD_SkyHorizon.rgb, _SD_SkyTop.rgb, pow(saturate(y), 0.6))
                                : lerp(_SD_SkyHorizon.rgb, _SD_SkyGround.rgb, saturate(-y * 6.0));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
