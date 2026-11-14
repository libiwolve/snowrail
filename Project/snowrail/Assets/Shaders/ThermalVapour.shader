Shader "Snowrail/Thermal Vapour" {
 Properties { _BaseMap ("Soft vapour", 2D)="white" {} _BaseColor("Vapour tint",Color)=(.91,.95,.96,1) }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
  Pass {
   Tags { "LightMode"="UniversalForward" }
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off
   Cull Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST; half4 _BaseColor;
   CBUFFER_END
   struct A { float4 positionOS:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR; };
   struct V { float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR; };
   V Vert(A a){V v;v.positionCS=TransformObjectToHClip(a.positionOS.xyz);v.uv=TRANSFORM_TEX(a.uv,_BaseMap);v.color=a.color*_BaseColor;return v;}
   half4 Frag(V v):SV_Target {half4 tex=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,v.uv);return half4(v.color.rgb*tex.rgb,v.color.a*tex.a);}
   ENDHLSL
  }
 }
}
