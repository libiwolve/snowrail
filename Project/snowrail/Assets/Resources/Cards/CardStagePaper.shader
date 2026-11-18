Shader "Snowrail/Cards/Stage Paper" {
 Properties {
  _BaseMap("Card face",2D)="white"{} _BaseColor("Paper tint",Color)=(1,1,1,1)
  [Normal] _BumpMap("Paper normal",2D)="bump"{} _BumpScale("Normal strength",Float)=1
  _Cutoff("Alpha cutoff",Range(0,1))=.5 _Cull("Cull",Float)=2
 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass {
   Tags {"LightMode"="UniversalForward"} Cull [_Cull] ZWrite On
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_local _ _NORMALMAP
   #pragma multi_compile_local_fragment _ _ALPHATEST_ON
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float4 _BaseMap_ST,_BaseColor;float _BumpScale,_Cutoff;
   CBUFFER_END
   TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
   TEXTURE2D(_BumpMap);SAMPLER(sampler_BumpMap);
   struct A {float3 position:POSITION;float3 normal:NORMAL;float4 tangent:TANGENT;float2 uv:TEXCOORD0;};
   struct V {float4 position:SV_POSITION;float2 uv:TEXCOORD0;float3 normal:TEXCOORD1;float3 tangent:TEXCOORD2;float3 bitangent:TEXCOORD3;};
   V Vert(A a){V o;o.position=TransformObjectToHClip(a.position);o.uv=TRANSFORM_TEX(a.uv,_BaseMap);
    VertexNormalInputs n=GetVertexNormalInputs(a.normal,a.tangent);o.normal=n.normalWS;o.tangent=n.tangentWS;o.bitangent=n.bitangentWS;return o;}
   half4 Frag(V i):SV_Target {
    half4 face=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor;
    #if _ALPHATEST_ON
     clip(face.a-_Cutoff);
    #endif
    float3 n=normalize(i.normal);
    #if _NORMALMAP
     float3 bump=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),_BumpScale);
     n=normalize(bump.x*i.tangent+bump.y*i.bitangent+bump.z*n);
    #endif
    // A broad camera-space reading light keeps print legible and small paper
    // relief visible. No scene sun, exposure, weather or global ambient input.
    float3 viewNormal=TransformWorldToViewDir(n,true);
    float light=.82+.18*saturate(dot(viewNormal,normalize(float3(-.3,.4,1))));
    return half4(face.rgb*light,face.a);
   }
   ENDHLSL
  }
 }
}
