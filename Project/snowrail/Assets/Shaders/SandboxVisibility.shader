Shader "Snowrail/SandboxVisibility" {
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Overlay"}
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 TEXTURE2D(_Ridge);SAMPLER(sampler_Ridge);
 float4 _Train,_Haze,_WorldRect,_Cloud;float4 _Eye,_HexGrid,_Air;float _MistTime,_WeatherFog;float _Floor,_Core,_ShowTable,_Window; TEXTURE2D(_KnownCells); SAMPLER(sampler_KnownCells);float4x4 _InverseViewProjection;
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
  float3 tint=_WeatherFog>0.5||_Window>0.5?airColor():_Haze.rgb;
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
  if(_Window<.5&&_WeatherFog<.5){
   // Discovery cover only: no distance tint, clouds or haze over revealed terrain.
   return half4(tint,(1-knownAt(p.xz))*smoothstep(_Core,1,d));
  }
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
 // Independent of discovery cover and fog: world-space moving shadows, plus clouds in the window sky.
 Pass {Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Clouds
 #pragma target 3.5
 float _ShadowFactor;
 half4 Clouds(O i):SV_Target {
  float depth=SampleSceneDepth(i.uv);
  #if UNITY_REVERSED_Z
   bool sky=depth<.000001;
  #else
   bool sky=depth>.999999;depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
  #endif
  float3 p=ComputeWorldSpacePosition(i.uv,depth,_InverseViewProjection);
  if(sky){
   discard;
  }else{
   if(any(p.xz<_WorldRect.xy)||any(p.xz>_WorldRect.zw)||p.y<_Floor-.1)discard;
   if(_Window>.5&&distance(p,_Eye.xyz)<1.2)discard;
  }
  float2 uv=p.xz/max(.1,_Cloud.y)-float2(_MistTime*_Cloud.z*.12,_MistTime*_Cloud.z*.045);
  float cloud=noise(uv)*.6+noise(uv*2.07)*.3+noise(uv*4.13)*.1;
  float amount=smoothstep(.35,.72,cloud)*_Cloud.x;
  return half4(.07,.10,.15,amount*5*_ShadowFactor);
 }
 ENDHLSL
 }
 // Sky is drawn at the actual far depth. Opaque geometry, including leaves that wrote depth,
 // must win even if a copied depth texture is flipped or lacks an alpha-tested silhouette.
 Pass {Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex FarVert
 #pragma fragment Sky
 #pragma target 3.5
 O FarVert(V v){O o=Vert(v);o.vertex.z=UNITY_RAW_FAR_CLIP_VALUE;return o;}
 half4 Sky(O i):SV_Target {
  float3 ray=normalize(ComputeWorldSpacePosition(i.uv,.5,_InverseViewProjection)-_Eye.xyz);
  float bearing=atan2(ray.x,ray.z)/6.2831853+.5/96;
  float2 ridge=SAMPLE_TEXTURE2D_LOD(_Ridge,sampler_Ridge,float2(bearing,.5),0).rg*1.3-.3;
  float slope=ray.y/max(.001,length(ray.xz));
  float back=1-smoothstep(ridge.y-.008,ridge.y+.008,slope),front=1-smoothstep(ridge.x-.012,ridge.x+.012,slope);
  float mask=max(front,back);float luminance=dot(_Haze.rgb,float3(.2126,.7152,.0722));
  float3 ridgeColor=lerp(luminance.xxx,_Haze.rgb,.28)*lerp(1.65,1.25,front);
  float2 uv=(_Eye.xz+ray.xz*(24/max(.04,ray.y)))/max(.1,_Cloud.y)-float2(_MistTime*_Cloud.z*.12,_MistTime*_Cloud.z*.045);
  float cloud=smoothstep(.35,.72,noise(uv)*.6+noise(uv*2.07)*.3+noise(uv*4.13)*.1)*_Cloud.x*8*(1-mask);
  float alpha=mask+cloud;return half4((ridgeColor*mask+_Haze.rgb*.48*cloud)/max(.001,alpha),saturate(alpha));
 }
 ENDHLSL
 }
 }
}
