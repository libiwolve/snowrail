Shader "Snowrail/RiverbendPilotTerrain"
{
    Properties { _BaseColor("Color", Color)=(1,1,1,1) _MainTex("Texture",2D)="white"{} _Cull("Cull",Float)=2 _AmbientBoost("Ambient",Float)=1 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor; float4 _MainTex_ST; float _Cull; float _AmbientBoost;
            CBUFFER_END
            struct A { float4 p:POSITION; float3 n:NORMAL; float4 c:COLOR; float2 uv:TEXCOORD0; };
            struct V { float4 p:SV_POSITION; float3 w:TEXCOORD0; float3 n:TEXCOORD1; float4 c:COLOR; float2 uv:TEXCOORD2; };
            V vert(A a) { V o; o.w=TransformObjectToWorld(a.p.xyz); o.p=TransformWorldToHClip(o.w); o.n=TransformObjectToWorldNormal(a.n); o.c=a.c; o.uv=TRANSFORM_TEX(a.uv,_MainTex); return o; }
            half4 frag(V i):SV_Target
            {
                half3 n=normalize(i.n);
                Light light=GetMainLight(TransformWorldToShadowCoord(i.w));
                half3 color=_BaseColor.rgb*i.c.rgb*SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
                return half4(color*(SampleSH(n)*_AmbientBoost+light.color*saturate(dot(n,light.direction))*light.shadowAttenuation),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
