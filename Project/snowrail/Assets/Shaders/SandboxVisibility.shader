Shader "Snowrail/SandboxVisibility" {
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Overlay"}
 Pass {Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma target 3.5
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 float4 _Train,_Haze,_WorldRect,_Cloud;float _Floor,_Core,_ShowTable;float4x4 _InverseViewProjection;
 struct V {float4 vertex:POSITION;};struct O {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;};
 O Vert(V v){O o;o.vertex=float4(v.vertex.xy,.5,1);o.uv=v.vertex.xy*.5+.5;
 #if UNITY_UV_STARTS_AT_TOP
 o.uv.y=1-o.uv.y;
 #endif
 return o;}
 float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
 float noise(float2 p){float2 a=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);}
 half4 Frag(O i):SV_Target {
  float2 uv=i.uv;
  float depth=SampleSceneDepth(uv);
  #if !UNITY_REVERSED_Z
   depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
  #endif
  float3 p=ComputeWorldSpacePosition(uv,depth,_InverseViewProjection);
  #if UNITY_REVERSED_Z
   bool empty=depth<.000001;
  #else
   bool empty=depth>.999999;
  #endif
  if(empty){float3 a=ComputeWorldSpacePosition(uv,.5,_InverseViewProjection);float3 ray=p-a;if(abs(ray.y)<.0001)return half4(_Haze.rgb,1);float t=(_Train.y-a.y)/ray.y;if(t<0)return half4(_Haze.rgb,1);p=a+t*ray;}
  // Table, instruments and room remain readable when zooming out.
  if(_ShowTable>.5&&(p.y<_Floor-.1||any(p.xz<_WorldRect.xy)||any(p.xz>_WorldRect.zw)))discard;
  float distanceToTrain=distance(p.xz,_Train.xz);
  float fog=smoothstep(_Train.w*_Core,_Train.w,distanceToTrain);
  float2 drift=p.xz/max(.1,_Cloud.y)+float2(_Time.y*_Cloud.z,_Time.y*_Cloud.z*.37);
  float cloud=smoothstep(.38,.78,noise(drift)*.65+noise(drift*2.13)*.35)*_Cloud.x;
  cloud*=smoothstep(_Train.w*.4,_Train.w*.85,distanceToTrain);
  return half4(_Haze.rgb*(1+cloud*.5), saturate(fog+cloud*(1-fog)));
 }
 ENDHLSL
 }}
}
