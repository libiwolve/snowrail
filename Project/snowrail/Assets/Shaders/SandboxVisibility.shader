Shader "Snowrail/SandboxVisibility" {
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Overlay"}
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 TEXTURE2D(_Ridge);SAMPLER(sampler_Ridge);
 float4 _Train,_Haze,_WorldRect,_Cloud;float4 _Eye,_HexGrid,_Air;float _MistTime,_WeatherFog;float _Floor,_Core,_ShowTable,_Window; TEXTURE2D(_KnownCells); SAMPLER(sampler_KnownCells);float4x4 _InverseViewProjection;
 // Optional rectangular knowledge mask for an unfolded expedition board.
 // Sandbox callers leave this zero and retain their hex-cell memory path.
 float _CoverageMode;float4 _CoverageRect,_CoverageAir;
 TEXTURE2D(_Coverage);SAMPLER(sampler_Coverage);
 struct V {float4 vertex:POSITION;};struct O {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;};
 O Vert(V v){O o;o.vertex=float4(v.vertex.xy,.5,1);o.uv=v.vertex.xy*.5+.5;
 #if UNITY_UV_STARTS_AT_TOP
 o.uv.y=1-o.uv.y;
 #endif
 return o;}
 float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
 float noise(float2 p){float2 a=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);}
 float3 airColor(){
  float luminance=dot(_Haze.rgb,float3(.2126,.7152,.0722));
  return lerp(luminance.xxx,_Haze.rgb,_Air.w);
 }
 float4 _SnowAir,_SkySun,_SkySunColor,_SkyShape,_WindowDistance;float3 _CloudSun;float _TerrainRelief;
 ENDHLSL
 Pass { Name "DiscoveryFog" Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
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
  if(_CoverageMode>.5){
   // Integrate the SAME knowledge field through shallow air above the board.
   // Painting only the nearest depth leaves the exact silhouette of every hidden tree.
   float3 ray=normalize(ComputeWorldSpacePosition(uv,.5,_InverseViewProjection)-_Eye.xyz);
   float3 lo=float3(_CoverageRect.x-1.5,_Floor,_CoverageRect.y-1.5);
   float3 hi=float3(_CoverageRect.x+_CoverageRect.z+1.5,_CoverageAir.x,_CoverageRect.y+_CoverageRect.w+1.5);
   float3 safeRay=float3(ray.x>=0?1:-1,ray.y>=0?1:-1,ray.z>=0?1:-1)*max(abs(ray),.00001);
   float3 ta=(lo-_Eye.xyz)/safeRay,tb=(hi-_Eye.xyz)/safeRay;
   float3 nearT=min(ta,tb),farT=max(ta,tb);
   float enter=max(0,max(nearT.x,max(nearT.y,nearT.z)));
   float leave=min(farT.x,min(farT.y,farT.z));
   if(!empty)leave=min(leave,distance(p,_Eye.xyz));
   if(leave<=enter)discard;
   float stepLength=(leave-enter)/12;
   float optical=0;
   [unroll] for(int s=0;s<12;s++){
    float3 sample=_Eye.xyz+ray*(enter+(s+.5)*stepLength);
    float2 kUV=(sample.xz-_CoverageRect.xy)/_CoverageRect.zw;
    float known=any(kUV<0)||any(kUV>1)?0:SAMPLE_TEXTURE2D_LOD(_Coverage,sampler_Coverage,kUV,0).r;
    float2 edge=min(sample.xz-lo.xz,hi.xz-sample.xz);
    float taper=smoothstep(0,1.5,min(edge.x,edge.y))*smoothstep(0,2,hi.y-sample.y);
    optical+=(1-known)*taper*stepLength*_CoverageAir.y;
   }
   // Keep the ground and already-known roofs clear even when a slanted camera
   // ray enters through unknown air in front of them.
   float3 groundPoint=_Eye.xyz+ray*((_CoverageAir.w-_Eye.y)/safeRay.y);
   float2 groundUV=(groundPoint.xz-_CoverageRect.xy)/_CoverageRect.zw;
   float clear=any(groundUV<0)||any(groundUV>1)?0:SAMPLE_TEXTURE2D_LOD(_Coverage,sampler_Coverage,groundUV,0).r;
   if(!empty){
    float2 surfaceUV=(p.xz-_CoverageRect.xy)/_CoverageRect.zw;
    float surfaceKnown=any(surfaceUV<0)||any(surfaceUV>1)?0:SAMPLE_TEXTURE2D_LOD(_Coverage,sampler_Coverage,surfaceUV,0).r;
    clear=max(clear,surfaceKnown);
   }
   optical*=1-clear;
   float3 at=_Eye.xyz+ray*(enter+1.5);
   float2 drift=at.xz/_CoverageAir.z+float2(_MistTime*_Cloud.z,_MistTime*_Cloud.z*.37);
   float wisp=noise(drift)*.65+noise(drift*2.13)*.35;
   return half4(airColor()*(1+(wisp-.5)*.12),1-exp(-optical));
  }
  if(_Window>.5){
   float3 ray=normalize(ComputeWorldSpacePosition(uv,.5,_InverseViewProjection)-_Eye.xyz);
   // A pale horizon merges with the distant terrain; the upper sky keeps the cold blue.
   float horizon=exp(-abs(ray.y)*4);
   tint*=.94+.18*horizon;
   if(empty)return half4(tint,1);
  }
  if(empty){float3 a=ComputeWorldSpacePosition(uv,.5,_InverseViewProjection);float3 ray=p-a;if(abs(ray.y)<.0001)return half4(tint,1);float t=(_Train.y-a.y)/ray.y;if(t<0)return half4(tint,1);p=a+t*ray;}
  // Table, instruments and room remain readable when zooming out.
  if(_CoverageMode<.5&&_ShowTable>.5&&(p.y<_Floor-.1||any(p.xz<_WorldRect.xy)||any(p.xz>_WorldRect.zw)))discard;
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
 // The real cloud pool supplies this footprint. No independent procedural cloud field.
 // Attenuate the existing surface; a fixed blue overlay would brighten dark night scenery.
 Pass { Name "CloudShadow" Cull Off ZWrite Off ZTest Always Blend Zero OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Clouds
 #pragma target 3.5
 float _ShadowFactor,_CloudShadowOpacity;float4 _CloudShadowRect;
 TEXTURE2D(_CloudShadowMap);SAMPLER(sampler_CloudShadowMap);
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
   if(_Window>.5&&distance(p,_Eye.xyz)<max(2.5,_SnowAir.w))discard;
  }
  float2 projected=p.xz+_CloudSun.xz*max(0,_CloudShadowRect.w-p.y)/max(.15,_CloudSun.y);
  float2 uv=(projected-_CloudShadowRect.xy)/_CloudShadowRect.z;
  if(any(uv<0)||any(uv>1)||p.y>_CloudShadowRect.w)discard;
  float edge=min(min(uv.x,uv.y),min(1-uv.x,1-uv.y));
  float amount=1-SAMPLE_TEXTURE2D(_CloudShadowMap,sampler_CloudShadowMap,uv).r;
  float daylight=smoothstep(0,.3,_SkySun.w)*smoothstep(.08,.25,_CloudSun.y);
  return half4(0,0,0,amount*_CloudShadowOpacity*_ShadowFactor*daylight*smoothstep(0,.08,edge));
 }
 ENDHLSL
 }
 // Sky is drawn at the actual far depth. Opaque geometry, including leaves that wrote depth,
 // must win even if a copied depth texture is flipped or lacks an alpha-tested silhouette.
 Pass { Name "Sky" Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex FarVert
 #pragma fragment Sky
 #pragma target 3.5
 #include "SandboxNightSky.hlsl"
 O FarVert(V v){O o=Vert(v);o.vertex.z=UNITY_RAW_FAR_CLIP_VALUE;return o;}
 half4 Sky(O i):SV_Target {
  float3 ray=normalize(ComputeWorldSpacePosition(i.uv,.5,_InverseViewProjection)-_Eye.xyz);
  float bearing=atan2(ray.x,ray.z)/6.2831853+.5/96;
  float2 ridge=SAMPLE_TEXTURE2D_LOD(_Ridge,sampler_Ridge,float2(bearing,.5),0).rg*1.3-.3;
  float slope=ray.y/max(.001,length(ray.xz));
  float edge=max(fwidth(slope),.001);
  float back=1-smoothstep(ridge.y-edge,ridge.y+edge,slope),front=1-smoothstep(ridge.x-edge,ridge.x+edge,slope);
  float mask=max(front,back);float luminance=dot(_Haze.rgb,float3(.2126,.7152,.0722));
  // Natural relief remains behind the real terrain, with darker near silhouettes.
  float3 ridgeColor=lerp(luminance.xxx,_Haze.rgb,.82)*lerp(.88,.48,front);
  // Sky appearance follows the existing directional light; the night fill never becomes a sun disc.
  float daylight=smoothstep(0,.18,_SkySun.w);
  float horizon=exp(-abs(ray.y)*5)*_SkyShape.z*daylight;
  float alignment=dot(ray,_SkySun.xyz);
  float disc=smoothstep(cos(_SkyShape.x),cos(_SkyShape.x*.8),alignment);
  float glow=pow(saturate(alignment),18)*_SkyShape.y;
  float3 sky=_Haze.rgb*(1+horizon)+_SkySunColor.rgb*(disc*.65+glow)*daylight*_SkyShape.w;
  sky+=celestialSky(ray);
  return half4(lerp(sky,ridgeColor,mask*(1-_TerrainRelief)),1);
 }
 ENDHLSL
 }
 Pass { Name "SnowAir" Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment SnowAir
 half4 SnowAir(O i):SV_Target{
  float depth=SampleSceneDepth(i.uv);
  #if UNITY_REVERSED_Z
   bool sky=depth<.000001;
  #else
   bool sky=depth>.999999;depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
  #endif
  float3 p=ComputeWorldSpacePosition(i.uv,depth,_InverseViewProjection);
  float3 d=p-_Eye.xyz;float total=length(d);float3 ray=d/max(.0001,total);
  if(sky)total=min(total,100);
  float inside=0;
  if(abs(ray.y)>.0001){
   float lo=(_SnowAir.x-_Eye.y)/ray.y,hi=(_SnowAir.y-_Eye.y)/ray.y;
   inside=max(0,min(total,max(lo,hi))-max(0,min(lo,hi)));
  }else if(_Eye.y>=_SnowAir.x&&_Eye.y<=_SnowAir.y)inside=total;
  // A train-height slab misses distant valleys. Window rays accumulate snowy air
  // along their full length; overhead rays retain the shallow miniature snow layer.
  float opticalDistance=_Window>.5?max(0,total-_SnowAir.w):max(0,inside-.7);
  float alpha=1-exp(-_SnowAir.z*opticalDistance);
  alpha=min(.94,alpha);
  // Existing terrain/trees lose contrast gradually before reaching the distant relief.
  // This is independent of snowfall and never treats the cabin or near track as distant.
  float depthBlend=_Window>.5&&!sky?smoothstep(_WindowDistance.x,_WindowDistance.y,total)*_WindowDistance.z:0;
  float luminance=dot(_Haze.rgb,float3(.2126,.7152,.0722));
  float3 ridgeTint=lerp(luminance.xxx,_Haze.rgb,.82)*.48;
  float combined=alpha+depthBlend*(1-alpha);
  return half4((airColor()*alpha+ridgeTint*depthBlend*(1-alpha))/max(.0001,combined),combined);
 }
 ENDHLSL
 }
 // Cloud-only far distance: nearest natural surface, independent of the detail depth.
 Pass { Name "CloudReliefDistance" Cull Off ZWrite Off ZTest Always Blend One One BlendOp Min ColorMask R
 HLSLPROGRAM
 #pragma vertex CloudReliefVert
 #pragma fragment CloudReliefFrag
 struct CloudReliefA {float4 positionOS:POSITION;};
 struct CloudReliefV {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;};
 CloudReliefV CloudReliefVert(CloudReliefA a){CloudReliefV o;o.world=a.positionOS.xyz;
  o.positionCS=TransformWorldToHClip(o.world);o.positionCS.z=UNITY_RAW_FAR_CLIP_VALUE*o.positionCS.w;return o;}
 float4 CloudReliefFrag(CloudReliefV i):SV_Target{
  float2 edgeDistance=min(i.world.xz-_WorldRect.xy,_WorldRect.zw-i.world.xz);
  clip(min(edgeDistance.x,edgeDistance.y)-.01);
  return float4(saturate(distance(i.world,_Eye.xyz)/1024),0,0,1);
 }
 ENDHLSL
 }
 // Natural mid/far terrain behind opaque scenery. Only height field samples are supplied.
 Pass { Name "TerrainRelief" Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex ReliefVert
 #pragma fragment ReliefFrag
 struct ReliefA {float4 positionOS:POSITION;float3 normalOS:NORMAL;};
 struct ReliefV {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;float3 normal:TEXCOORD1;};
 ReliefV ReliefVert(ReliefA a){ReliefV o;o.world=a.positionOS.xyz;o.normal=a.normalOS;
  o.positionCS=TransformWorldToHClip(o.world);o.positionCS.z=UNITY_RAW_FAR_CLIP_VALUE*o.positionCS.w;return o;}
 half4 ReliefFrag(ReliefV i):SV_Target{
  float range=distance(i.world,_Eye.xyz);float3 n=normalize(i.normal);if(n.y<0)n=-n;
  float light=saturate(dot(n,_SkySun.xyz));float slope=saturate(n.y);
  float near=1-smoothstep(50,320,range);
  float3 distant=_Haze.rgb*.88;
  float3 terrain=_Haze.rgb*(.20+.16*slope+light*.40*smoothstep(0,.3,_SkySun.w));
  float2 edgeDistance=min(i.world.xz-_WorldRect.xy,_WorldRect.zw-i.world.xz);
  float edgeFade=smoothstep(0,32,min(edgeDistance.x,edgeDistance.y));
  return half4(lerp(distant,terrain,near),edgeFade);
 }
 ENDHLSL
 }
 }
}


