Shader "Snowrail/SandboxChart" {
 SubShader { Tags {"RenderPipeline"="UniversalPipeline"}
 Pass { Cull Off ZTest Always ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma target 3.5
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 TEXTURE2D(_ChartCells);SAMPLER(sampler_ChartCells);
 TEXTURE2D(_ChartRail);SAMPLER(sampler_ChartRail);
 TEXTURE2D(_Legend);SAMPLER(sampler_Legend);float4 _LegendViewport,_LegendOrigin;
 float4 _ChartRect,_ChartGrid,_Paper,_Ink,_Train,_UnknownBackground;
 float _ChartBlend,_PlaneY,_Fiber,_Far,_TableVisible;
 float4x4 _InverseViewProjection;
 struct V{float4 vertex:POSITION;};struct O{float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;};
 O Vert(V v){O o;o.vertex=float4(v.vertex.xy,.5,1);o.uv=v.vertex.xy*.5+.5;
 #if UNITY_UV_STARTS_AT_TOP
 o.uv.y=1-o.uv.y;
 #endif
 return o;}
 float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
 float noise(float2 p){float2 a=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);}
 float2 cellAt(float2 pos){
  float2 qr=float2(pos.x/1.7320508-pos.y/3,pos.y/1.5)/_ChartGrid.x;
  float3 cube=float3(qr.x,-qr.x-qr.y,qr.y);int3 h=(int3)round(cube);float3 d=abs(h-cube);
  if(d.x>d.y&&d.x>d.z)h.x=-h.y-h.z;else if(d.y<=d.z)h.z=-h.x-h.y;
  return float2(h.x+(h.z-(h.z&1))/2,h.z);
 }
 float4 cell(float2 c){if(any(c<0)||any(c>=_ChartGrid.yz))return 0;return SAMPLE_TEXTURE2D_LOD(_ChartCells,sampler_ChartCells,(c+.5)/_ChartGrid.yz,0);}
 float2 centre(float2 c){return float2((c.x+.5*fmod(c.y,2))*1.7320508,c.y*1.5)*_ChartGrid.x;}
 float knownAt(float2 pos){
  float2 c=cellAt(pos),center=centre(c),local=(pos-center)/_ChartGrid.x;
  float known=cell(c).a;if(known<=0)return 0;
  // Fade only across the six real shared edges. A fully known neighbour removes that edge entirely.
  // At a shared edge both sides approach the same product of their disclosure opacities.
  const float2 normals[6]={float2(1,0),float2(.5,.8660254),float2(-.5,.8660254),
   float2(-1,0),float2(-.5,-.8660254),float2(.5,-.8660254)};
  [unroll] for(int n=0;n<6;n++){
   float neighbour=cell(cellAt(center+normals[n]*1.7320508*_ChartGrid.x)).a;
   float inset=.8660254-dot(local,normals[n]);
   known*=lerp(smoothstep(0,.38,inset),1,neighbour);
  }
  return known;
 }
 float stroke(float2 p,float2 a,float2 b,float width){float2 d=b-a;float t=saturate(dot(p-a,d)/max(.00001,dot(d,d)));float dist=length(p-a-t*d);float aa=max(.018,length(fwidth(p))*.55);return 1-smoothstep(width,width+aa,dist);}
 float pine(float2 p){
  float ink=stroke(p,float2(0,-.43),float2(0,.35),.025);
  ink=max(ink,stroke(p,float2(-.28,-.17),float2(0,.43),.025));ink=max(ink,stroke(p,float2(0,.43),float2(.28,-.17),.025));
  ink=max(ink,stroke(p,float2(-.28,-.17),float2(.28,-.17),.02));
  ink=max(ink,stroke(p,float2(-.18,.07),float2(.18,.07),.015));return ink;
 }
 float building(float2 p,bool ruin){
  float ink=stroke(p,float2(-.34,-.3),float2(-.34,.15),.025);
  ink=max(ink,stroke(p,float2(.34,-.3),float2(.34,ruin?-.02:.15),.025));
  ink=max(ink,stroke(p,float2(-.4,.15),float2(0,.46),.025));
  ink=max(ink,stroke(p,float2(0,.46),float2(ruin?.12:.4,ruin?.32:.15),.025));
  ink=max(ink,stroke(p,float2(-.43,-.3),float2(.43,-.3),.02));
  ink=max(ink,stroke(p,float2(-.07,-.3),float2(-.07,-.03),.02));
  ink=max(ink,stroke(p,float2(-.07,-.03),float2(.1,-.03),.02));
  if(ruin){ink=max(ink,stroke(p,float2(.2,-.15),float2(.45,-.05),.025));ink=max(ink,stroke(p,float2(.28,-.3),float2(.48,-.2),.02));}
  return ink;
 }
 half4 Frag(O i):SV_Target{
  float3 origin=ComputeWorldSpacePosition(i.uv,.8,_InverseViewProjection);
  float3 other=ComputeWorldSpacePosition(i.uv,.2,_InverseViewProjection);
  float3 ray=other-origin;if(abs(ray.y)<.00001)discard;
  float3 p=origin+ray*((_PlaneY-origin.y)/ray.y);
  if(_Far>.5&&_TableVisible>.5){
   float tableDepth=SampleSceneDepth(i.uv);
   #if UNITY_REVERSED_Z
    bool surface=tableDepth>.000001;
   #else
    bool surface=tableDepth<.999999;tableDepth=lerp(UNITY_NEAR_CLIP_VALUE,1,tableDepth);
   #endif
   // In paper-only mode the camera renders layer 30 only: table props may stand above the sheet.
   float3 tablePoint=ComputeWorldSpacePosition(i.uv,tableDepth,_InverseViewProjection);
   if(surface&&tablePoint.y>_PlaneY+.02)discard;
  }
  if(any(p.xz<_ChartRect.xy-40)||any(p.xz>_ChartRect.zw+40))discard;
  float visibleModel=0;
  if(_Far<.5){
   float depth=SampleSceneDepth(i.uv);
   #if !UNITY_REVERSED_Z
   depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
   #endif
   float3 scenePoint=ComputeWorldSpacePosition(i.uv,depth,_InverseViewProjection);
   visibleModel=knownAt(scenePoint.xz);
  }
  // Close view contains real models and a plain undisclosed backdrop only: no paper ink or texture.
  if(_ChartBlend<=0)return half4(_UnknownBackground.rgb,1-visibleModel);
  float2 c=cellAt(p.xz);float4 info=cell(c);
  float2 uv=(p.xz-_ChartRect.xy)/(_ChartRect.zw-_ChartRect.xy);
  float fiber=noise(p.xz*4.2)*.65+noise(p.xz*.9)*.35;
  float3 paper=_Paper.rgb*(1+(fiber-.5)*.18*_Fiber);
  // Empty paper is deliberately independent of terrain/landmark truth.
  float grid=min(abs(frac(p.x/24)-.5),abs(frac(p.z/24)-.5));
  float3 color=lerp(paper,_Ink.rgb,smoothstep(.018,0,grid)*.035);
  float2 local=(p.xz-centre(c))/_ChartGrid.x;
  if(info.a>0){
   bool water=info.g>.8,trees=info.g>.2&&!water;
   float elevation=info.r*127.5-16;
   color=lerp(paper,float3(.44,.57,.58),water?.55:0);
   color*=1-saturate(elevation/100)*.12;
   float contour=abs(frac(elevation/6)-.5);
   color=lerp(color,_Ink.rgb,smoothstep(.09,0,contour)*.07);
   color=lerp(color,_Ink.rgb,trees?pine(local*1.05)*.65:0);
   color=lerp(paper,color,info.a);
  }
  // A confirmed/partially observed landmark need not reveal its centre cell's terrain.
  float mark=round(info.b*255),aa=max(.035,length(fwidth(local))*.65);
  float symbol=mark>.5?building(local,false):0;
  if(mark>1.5)symbol=building(local,true);
  if(mark>2.5)symbol=1-smoothstep(.025,.025+aa,abs(length(local*float2(.8,1.3))-.27));
  if(mark>3.5)symbol=(1-smoothstep(.03,.03+aa,abs(abs(local.x)-abs(local.y))))*(1-smoothstep(.29,.34,max(abs(local.x),abs(local.y))));
  if(mark>4.5)symbol=1-smoothstep(.025,.025+aa,abs(abs(local.x)+abs(local.y)-.36));
  color=lerp(color,_Ink.rgb,symbol*.85);
  float2 rail=SAMPLE_TEXTURE2D_LOD(_ChartRail,sampler_ChartRail,uv,0).rg;
  float dash=step(frac((p.x+p.z)*.35),.58);
  // Two ink rails with short cross-ties. Reports remain a separate dashed convention.
  float lineAA=max(.045,fwidth(rail.r));
  float twin=(1-smoothstep(.13,.13+lineAA,abs(rail.r-.48)))*step(.02,rail.r);
  float ties=step(frac((p.x+p.z)*1.5),.2)*smoothstep(.08,.22,rail.r);
  color=lerp(color,_Ink.rgb,max(max(twin,ties)*info.a,rail.g*dash*.65));
  float pixel=max(length(fwidth(p.xz)),.02);
  float trainSize=max(.45,pixel*4);
  float2 train=(p.xz-_Train.xz)/trainSize;
  float ring=1-smoothstep(.12,.23,abs(length(train)-.72));
  ring=max(ring,1-smoothstep(.16,.24,length(train)));
  color=lerp(color,float3(.58,.24,.13),ring);
  // Clear the physical scene before developing the ink. Rail models and rail symbols never overlap.
  float modelFade=smoothstep(0,.5,_ChartBlend),inkFade=smoothstep(.5,1,_ChartBlend);
  color=lerp(paper,color,inkFade);
  float alpha=1-visibleModel*(1-modelFade);
  color=(_UnknownBackground.rgb*(1-visibleModel)*(1-modelFade)+color*modelFade)/max(alpha,.00001);
  // The legend describes only the train's weather and established knowledge conventions.
  float2 screen=float2(i.uv.x,1-i.uv.y)*_LegendViewport.xy;
  float legendScale=min(1.0,min(_LegendViewport.x/740,_LegendViewport.y/480));
  float2 legendSize=float2(300,176)*legendScale;
  float2 legendUV=(screen-_LegendOrigin.xy)/legendSize;
  if(_LegendViewport.w>.5&&all(legendUV>=0)&&all(legendUV<=1)){
   float2 tile=float2(fmod(_LegendViewport.z,4),1-floor(_LegendViewport.z/4));
   float2 uvLegend=(tile+float2(legendUV.x,1-legendUV.y))/float2(4,2);
   float ink=SAMPLE_TEXTURE2D(_Legend,sampler_Legend,uvLegend).a;
   float fade=smoothstep(.55,1,_ChartBlend);
   color=lerp(color,lerp(paper,_Ink.rgb,ink),fade*.94);alpha=lerp(alpha,1,fade);
  }
  return half4(color,alpha);
 }
 ENDHLSL
 }
 }
}
