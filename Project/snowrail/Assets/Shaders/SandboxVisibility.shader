Shader "Snowrail/SandboxVisibility" {
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Overlay"}
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 float4 _Train,_Haze,_WorldRect,_Cloud;float4 _Eye,_HexGrid,_Air;float _MistTime;float _Floor,_Core,_ShowTable,_Window; TEXTURE2D(_KnownCells); SAMPLER(sampler_KnownCells);float4x4 _InverseViewProjection;
 struct V {float4 vertex:POSITION;};struct O {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;};
 O Vert(V v){O o;o.vertex=float4(v.vertex.xy,.5,1);o.uv=v.vertex.xy*.5+.5;
 #if UNITY_UV_STARTS_AT_TOP
 o.uv.y=1-o.uv.y;
 #endif
 return o;}
 float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
 float noise(float2 p){float2 a=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);}
 ENDHLSL
 Pass {Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma target 3.5
 float knownCell(float2 cell){
  if(any(cell<0)||any(cell>=_HexGrid.yz))return 0;
  return SAMPLE_TEXTURE2D_LOD(_KnownCells,sampler_KnownCells,(cell+.5)/_HexGrid.yz,0).r;
 }
 // Interpolate the three nearby hex centres on their triangular lattice. This affects ink, never gameplay knowledge.
 float inkAt(float2 axial){
  float2 cell=float2(axial.x+floor(axial.y*.5),axial.y);return knownCell(cell);
 }
 float knownAt(float2 pos){
  float2 qr=float2(pos.x/1.7320508-pos.y/3,pos.y/1.5)/_HexGrid.x;
  float2 a=floor(qr),f=frac(qr);float v;
  if(f.x+f.y<=1)v=(1-f.x-f.y)*inkAt(a)+f.x*inkAt(a+float2(1,0))+f.y*inkAt(a+float2(0,1));
  else v=(f.x+f.y-1)*inkAt(a+1)+(1-f.y)*inkAt(a+float2(1,0))+(1-f.x)*inkAt(a+float2(0,1));
  return smoothstep(.42,.84,v);
 }
 float3 airColor(){
  float luminance=dot(_Haze.rgb,float3(.2126,.7152,.0722));
  return lerp(luminance.xxx,_Haze.rgb,_Air.w);
 }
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
  float3 tint=airColor();
  if(_Window>.5){
   float3 ray=normalize(ComputeWorldSpacePosition(uv,.5,_InverseViewProjection)-_Eye.xyz);
   // A pale horizon merges with the distant terrain; the upper sky keeps the cold blue.
   float horizon=exp(-abs(ray.y)*4);
   tint*=.94+.18*horizon;
   if(empty)return half4(tint,1);
  }
  if(empty){float3 a=ComputeWorldSpacePosition(uv,.5,_InverseViewProjection);float3 ray=p-a;if(abs(ray.y)<.0001)return half4(tint,1);float t=(_Train.y-a.y)/ray.y;if(t<0)return half4(tint,1);p=a+t*ray;}
  // Table, instruments and room remain readable when zooming out.
  if(_ShowTable>.5&&(p.y<_Floor-.1||any(p.xz<_WorldRect.xy)||any(p.xz>_WorldRect.zw)))discard;
  float d=distance(p.xz,_Window>.5?_Eye.xz:_Train.xz)/max(.01,_Train.w);
  // Smooth world-space wisps. Drift affects thin air only, never the knowledge mask.
  float2 drift=p.xz/max(.1,_Cloud.y)+float2(_MistTime*_Cloud.z,_MistTime*_Cloud.z*.37);
  float wisp=smoothstep(.32,.78,noise(drift)*.65+noise(drift*2.13)*.35);
  float cloud=wisp*_Cloud.x;
  float fog;
  if(_Window>.5){
   float depthFade=saturate((d-_Air.x)/max(.1,_Air.y-_Air.x));
   // Long gradual contrast falloff instead of an opaque wall at the reveal radius.
   fog=1-exp(-2.4*depthFade*depthFade);
   fog=lerp(fog,1,smoothstep(.78,1,depthFade));
   float ground=exp(-abs(p.y-_Train.y)*.42);
   fog+=cloud*ground*smoothstep(.35,1.2,d)*(1-fog);
  }else{
   float ink=knownAt(p.xz);
   // An irregular transition is entirely INSIDE the existing live visibility radius.
   float edge=lerp(.68,1,noise(p.xz/max(.1,_Cloud.y)*1.3));
   float live=smoothstep(_Core*.65,1,d/max(.68,edge));
   float memory=_Air.z*smoothstep(_Core,1.6,d);
   fog=lerp(live,memory,ink);
   fog+=cloud*.45*(1-fog)*smoothstep(.4,1.4,d);
   // Unknown areas get low-contrast moving air rather than flat blue paint.
   tint*=1+(wisp-.5)*.07*(1-ink);
  }
  return half4(tint,saturate(fog));
 }
 ENDHLSL
 }
 }
}
