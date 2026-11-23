Shader "Snowrail/Map Forest Overview"
{
    Properties { _MainTex ("Forest footprint", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(A a) { V o; o.positionCS = TransformObjectToHClip(a.positionOS.xyz); o.uv = a.uv; return o; }
            half4 Frag(V i) : SV_Target { clip(min(i.uv.x, i.uv.y)); clip(min(1-i.uv.x, 1-i.uv.y)); half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv); clip(c.a - .2); return half4(c.rgb, 1); }
            ENDHLSL
        }
    }
}
