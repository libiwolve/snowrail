Shader "Snowrail/SandboxVisibility" {
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Overlay"}
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 float4 _Train,_Haze,_WorldRect,_Cloud;float4 _Eye,_Flurry,_HexGrid,_Viewport;float _Floor,_Core,_ShowTable,_Window; TEXTURE2D(_KnownCells); SAMPLER(sampler_KnownCells);float4x4 _InverseViewProjection;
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
 float knownAt(float2 pos){
  float2 qr=float2(pos.x/1.7320508-pos.y/3,pos.y/1.5)/_HexGrid.x;
  float3 cube=float3(qr.x,-qr.x-qr.y,qr.y);int3 h=(int3)round(cube);float3 d=abs(h-cube);
  if(d.x>d.y&&d.x>d.z)h.x=-h.y-h.z;else if(d.y<=d.z)h.z=-h.x-h.y;
  float2 cell=float2(h.x+(h.z-(h.z&1))/2,h.z);
  if(any(cell<0)||any(cell>=_HexGrid.yz))return 0;
  return SAMPLE_TEXTURE2D_LOD(_KnownCells,sampler_KnownCells,(cell+.5)/_HexGrid.yz,0).r;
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
  if(empty){float3 a=ComputeWorldSpacePosition(uv,.5,_InverseViewProjection);float3 ray=p-a;if(abs(ray.y)<.0001)return half4(_Haze.rgb,1);float t=(_Train.y-a.y)/ray.y;if(t<0)return half4(_Haze.rgb,1);p=a+t*ray;}
  // Table, instruments and room remain readable when zooming out.
  if(_ShowTable>.5&&(p.y<_Floor-.1||any(p.xz<_WorldRect.xy)||any(p.xz>_WorldRect.zw)))discard;
  float distanceToTrain=distance(p.xz,_Window>.5?_Eye.xz:_Train.xz);
  float fog=smoothstep(_Train.w*_Core,_Train.w,distanceToTrain);
  // The window fades into distant silhouettes; the map alone defines hex discovery.
  if(_Window>.5)fog=.65*fog+.35*smoothstep(_Train.w,_Train.w*2.2,distanceToTrain);
  float2 drift=p.xz/max(.1,_Cloud.y)+float2(_Time.y*_Cloud.z,_Time.y*_Cloud.z*.37);
  float cloud=smoothstep(.38,.78,noise(drift)*.65+noise(drift*2.13)*.35)*_Cloud.x;
  cloud*=smoothstep(_Train.w*.4,_Train.w*.85,distanceToTrain);
  float3 tint=_Haze.rgb*(1+cloud*.5);
  if(_Window<.5&&knownAt(p.xz)>.5){tint=lerp(tint,float3(.028,.05,.075),.78);fog*=.50;}
  return half4(tint,saturate(fog+cloud*(1-fog)));
 }
 ENDHLSL
 }
 Pass {Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Snow
 #pragma target 3.5
 float layer(float2 uv,float density,float speed,float salt){
  float t=_Flurry.z*speed;float2 v=uv*density+float2(-t*(.22+.72*_Flurry.x),t);
  float2 id=floor(v);float n=hash(id+salt);float2 f=frac(v)-float2(.24+.5*n,.24+.5*hash(id.yx+salt+12));
  f.x+=.065*sin(t*.85+n*6.28);f.y*=.64;
  float radius=max(.032+.052*n,1.05*density/_Viewport.y);
  return (1-smoothstep(radius*.22,radius,length(f)))*step(n,.08+.29*sqrt(_Flurry.x));
 }
 half4 Snow(O i):SV_Target{
  // Use raster coordinates: texture UVs are flipped in the camera capture path.
  float2 uv=i.vertex.xy/_Viewport.y;
  float flakes=layer(uv,12,2.1,13)*.82+layer(uv,22,2.6,57)*.48;
  return half4(lerp(float3(.9,.96,1),float3(.40,.56,.74),_Flurry.y),saturate(flakes*_Flurry.w));
 }
 ENDHLSL
 }}
}
