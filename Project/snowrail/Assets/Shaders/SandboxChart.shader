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
 TEXTURE2D(_PaperStock);SAMPLER(sampler_PaperStock);float _PaperAge;
 TEXTURE2D(_Legend);SAMPLER(sampler_Legend);float4 _LegendViewport,_LegendOrigin;
 float4 _ChartRect,_ChartGrid,_Paper,_Ink,_Train,_UnknownBackground;
 float4 _DeskLamp,_DeskLampColor;
 float4 _WeatherGlow,_WeatherGlowColor;
 float4 _LandscapeInks,_NearWeather;
 float4 _PaperAurora,_PaperAuroraLow,_PaperAuroraHigh;
 float _ChartBlend,_PlaneY,_Fiber,_Far,_TableVisible,_MapBackingHeight;
 TEXTURE2D(_ShelterOutline);SAMPLER(sampler_ShelterOutline);float _HasShelterOutline;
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
 // A broad inward fade over the disclosed footprint. Hidden cells never become visible.
 // Rounded distances are world-anchored: no animated dissolve or camera-dependent boundary.
 float nearKnown(float2 pos){
  float2 c=cellAt(pos);float known=cell(c).a;if(known<=0)return 0;
  float2 axial=float2(c.x-floor(c.y*.5),c.y);
  [unroll] for(int z=-2;z<=2;z++)[unroll] for(int x=-2;x<=2;x++){
   if(abs(x+z)>2||(x==0&&z==0))continue;
   float2 a=axial+float2(x,z),next=float2(a.x+floor(a.y*.5),a.y);
   float edge=smoothstep(.90,.90+_NearWeather.x,length(pos-centre(next))/_ChartGrid.x);
   known=min(known,lerp(edge,1,cell(next).a));
  }
  return known;
 }
 // Paper markings live on the physical sheet, never in screen space or in the terrain atlas.
 float3 paperStock(float2 pos){
  float2 lo=_ChartRect.xy-40,hi=_ChartRect.zw+40;
  float2 sheet=saturate((pos-lo)/(hi-lo));
  float grain=(noise(pos*float2(4,9))-.5)*saturate(1-length(fwidth(pos))*4);
  if(_PaperAge<=0)return _Paper.rgb*(1+grain*.18*_Fiber);
  float impression=dot(SAMPLE_TEXTURE2D(_PaperStock,sampler_PaperStock,sheet.yx).rgb,float3(.299,.587,.114));
  // Sample the unmarked interior again at local scale; never tile its dark outer edge.
  float2 weave=.24+abs(frac(mul(float2x2(.94,-.34,.34,.94),pos)/float2(83,126)+.27)*2-1)*.52;
  float mottling=dot(SAMPLE_TEXTURE2D(_PaperStock,sampler_PaperStock,weave).rgb,float3(.299,.587,.114));
  float localDetail=1-smoothstep(.18,1.1,length(fwidth(pos)));
  float tooth=((mottling-.53)*.85+grain*.26)*localDetail;
  float3 paper=_Paper.rgb*(1+_PaperAge*(impression-.53)*float3(1.14,1.36,1.53)+tooth*_Fiber);
  float2 margin=min(pos-lo,hi-pos);float edge=min(margin.x,margin.y);
  float aa=max(.04,fwidth(edge));
  float ruling=1-smoothstep(.40,.40+aa,abs(edge-6.5));
  ruling=max(ruling,.55*(1-smoothstep(.17,.17+aa,abs(edge-8.2))));
  // Shallow folds, wider and softer than a rail stroke. They carry no route information.
  float2 fold=abs(frac(sheet*float2(4,2)+.5)-.5)*(hi-lo)/float2(4,2);
  float crease=(1-smoothstep(0,2.2+aa,min(fold.x,fold.y)))*smoothstep(4,12,edge);
  // Wear belongs to the perimeter of the physical sheet, never to an explored hex.
  float patina=1-smoothstep(.1,1.8+2.3*noise(pos*.19),edge);
  float nick=1-smoothstep(.24,.62+aa,edge-.85*noise(pos*1.3));
  float3 aged=lerp(paper,_Ink.rgb,_PaperAge*(.22*patina+.36*nick));
  return lerp(aged,_Ink.rgb,_PaperAge*(.26*ruling+.065*crease));
 }
 float stroke(float2 p,float2 a,float2 b,float width){float2 d=b-a;float t=saturate(dot(p-a,d)/max(.00001,dot(d,d)));float dist=length(p-a-t*d);float aa=max(.018,length(fwidth(p))*.55);return 1-smoothstep(width,width+aa,dist);}
 // Interpolate only disclosed survey samples on the triangular lattice of hex centres.
 // An undisclosed neighbour takes the current sample's value, never its hidden geography.
 float4 survey(float2 id,float4 fallback){
  float4 v=cell(id);return lerp(fallback,v,v.a);
 }
 float2 offsetCell(float2 axial){return float2(axial.x+floor(axial.y*.5),axial.y);}
 float tide(float4 sampleData){return step(.8,sampleData.g);}
 float surveySurface(float2 pos,float4 fallback,out float wet,out float2 grade){
  float2 qr=float2(pos.x/1.7320508-pos.y/3,pos.y/1.5)/_ChartGrid.x;
  float2 base=floor(qr),uv=frac(qr);float signDir=1;
  if(uv.x+uv.y>1){base+=1;uv=1-uv;signDir=-1;}
  float4 a=survey(offsetCell(base),fallback);
  float4 b=survey(offsetCell(base+float2(signDir,0)),fallback);
  float4 c=survey(offsetCell(base+float2(0,signDir)),fallback);
  wet=tide(a)*(1-uv.x-uv.y)+tide(b)*uv.x+tide(c)*uv.y;
  float2 dz=float2(b.r-a.r,c.r-a.r)*(127.5*signDir/_ChartGrid.x);
  grade=float2(dz.x/1.7320508,(dz.y-.5*dz.x)/1.5);
  return (a.r+(b.r-a.r)*uv.x+(c.r-a.r)*uv.y)*127.5-16;
 }
 // Three unequal boughs in silhouette. Use the same cell-seeded marks at every zoom.
 float fir(float2 q,float jitter,float aa){
  float h=q.y+.46;
  float span=max(max(.31*(1-saturate(h/.62))-.035,.235*(1-saturate((h-.22)/.49))*step(.22,h)),.155*(1-saturate((h-.49)/.49))*step(.49,h));
  float x=q.x-h*jitter;
  float canopy=(1-smoothstep(span-aa,span+aa,abs(x)))*smoothstep(-aa,aa,h)*smoothstep(-aa,aa,.98-h);
  return max(canopy,(1-smoothstep(.021,.021+aa,abs(q.x)))*smoothstep(-.6,-.56,q.y)*step(q.y,-.39));
 }
 // Tree crowns can extend into an already surveyed adjoining hex. Weights from
 // real neighbouring stands join into one wash; an unknown anchor never contributes.
 float crown(float4 datum,float2 delta){
  float d=dot(delta,delta);
  float w=saturate(1-d/4.35);
  return step(.2,datum.g)*(1-step(.8,datum.g))*datum.a*w*w;
 }
 float canopy(float2 id,float2 local,float4 info){
  float cover=crown(info,local);
  float odd=fmod(id.y,2);
  const float2 adjacent[6]={float2(1,0),float2(.5,.8660254),float2(-.5,.8660254),
                            float2(-1,0),float2(-.5,-.8660254),float2(.5,-.8660254)};
  [unroll] for(int j=0;j<6;j++){
   float2 offset=adjacent[j]*1.7320508;
   float2 next=id+float2(round(adjacent[j].x+(j==0||j==3?0:odd-.5)),round(adjacent[j].y));
   cover+=crown(cell(next),local-offset);
  }
  return cover;
 }
 // Stagger independent rows of trunks within the connected woodland silhouette.
 float treeMark(float2 p,float col,float row,float shift,float aa){
  float2 seed=float2(col,row);float n=hash(seed);
  float scale=.69+.20*hash(seed+21);
  float2 root=float2(col+.5-shift+(n-.5)*.25,row+.48+(hash(seed+17)-.5)*.28);
  // Decide at the trunk, not at each pixel: a forest edge must not cut trees into scraps.
  float2 anchor=float2(root.x-.09*root.y,root.y)*(_ChartGrid.x*float2(1.10,1)*_LandscapeInks.z);
  float4 datum=cell(cellAt(anchor));
  if(datum.a<=0||datum.g<.2||datum.g>=.8)return 0;
  float2 q=p-root;q.x=(q.x-.11*q.y)*.84;
  float group=smoothstep(.20,.62,noise(root*.34));
  return fir(q/scale,(n-.5)*.10,aa/scale)*(.76+.15*n)*step(.35-.25*group,hash(seed+37))*datum.a;
 }
 float treeRow(float2 p,float row,float aa){
  float shift=hash(float2(row,7));float col=floor(p.x+shift);
  float pen=treeMark(p,col,row,shift,aa);
  // At cell joins the nearest neighbouring trunk can overhang into this column.
  float dx=p.x+shift-col-.5;
  if(abs(dx)>.15)pen=max(pen,treeMark(p,col+sign(dx),row,shift,aa));
  return pen;
 }
 float woodland(float2 pos,float cover,float aa){
  float2 p=pos/(_ChartGrid.x*float2(1.10,1)*_LandscapeInks.z);p.x+=.09*p.y;float row=floor(p.y);
  float pen=max(treeRow(p,row,aa),max(treeRow(p,row-1,aa),treeRow(p,row+1,aa)));
  return .025*smoothstep(.28,.86,cover)+pen*.73;
 }
 float inkBand(float d,float w,float aa){return 1-smoothstep(w,w+aa,abs(d));}
 // Broad relief is read from disclosed heights, not a repeating mountain glyph.
 // Drawing along an elevation band joins its lip across neighbouring cells; below
 // it a short shadow wash and broken strokes describe the face of the same hill.
 float relief(float2 pos,float4 info,float height,float aa){
  float2 p=pos/_ChartGrid.x;float radius=2.85*_ChartGrid.x;
  float wet;float2 unused;
  float l=surveySurface(pos-float2(radius,0),info,wet,unused),r=surveySurface(pos+float2(radius,0),info,wet,unused);
  float b=surveySurface(pos-float2(0,radius),info,wet,unused),t=surveySurface(pos+float2(0,radius),info,wet,unused);
  float2 slope=float2(r-l,t-b)/(2*radius);float steep=length(slope);
  float measure=(height*2+l+r+b+t)/6;float convex=height-(l+r+b+t)*.25;
  float weight=smoothstep(.14,.65,steep);
  // Unequal broken-rock faces cut into the contour on exposed slopes.
  float run=p.x*.76+p.y*.43;
  float base=floor(run*.39),u=frac(run*.39);
  float tooth=lerp(hash(float2(base,57)),hash(float2(base+1,57)),u);
  float crestBias=(tooth-.5)*1.58+.26*noise(p*.68);
  float phase=(measure+crestBias)/4.6;
  float band=frac(phase);
  float width=min(.30,max(.008,fwidth(phase)*.74));
  float lip=inkBand(min(band,1-band),.015,width);
  float dark=smoothstep(-.22,.48,dot(slope,float2(.82,-.57)));
  float face=1-smoothstep(.13,.52,1-band);
  float facet=saturate(.46+tooth*.76+dark*.32);
  float flank=face*facet;
  float fold=smoothstep(-.1,.9,convex)*.27;
  float hatchPhase=p.x*1.57+p.y*.62+measure*.87+.26*noise(p*.83);
  float hatch=inkBand(frac(hatchPhase)-.5,.082,min(.43,max(.045,fwidth(hatchPhase)*.65)));
  hatch=lerp(hatch,.22,smoothstep(.38,1,fwidth(hatchPhase)));
  float cleft=inkBand(band-.82+.08*tooth,.012,width)*flank;
  return weight*saturate(.015+.10*dark+flank*(.50+.39*hatch)+fold*hatch+.76*lip+.20*cleft);
 }
 float3 paintedTerrain(float2 pos,float2 id,float4 info,float2 local,float3 paper){
  float aa=max(.012,length(fwidth(pos))/_ChartGrid.x*.5);
  float grain=noise(pos*2.3);float wet;float2 grade;float height=surveySurface(pos+float2(noise(pos*.56),noise(pos*.59+41))*.66-.33,info,wet,grade);
  float water=smoothstep(.42,.57,wet),bank=inkBand(wet-.5,.023,min(.17,.035+aa*.4))*step(.002,wet)*step(wet,.998);
  float3 ink=_Ink.rgb*float3(.68,.81,.91);
  float3 snow=lerp(paper,float3(.84,.84,.79),.77)*(1+.035*(grain-.5));
  float wash=smoothstep(.15,.85,length(grade))*(.032+.043*saturate(dot(grade,float2(.7,-.7))));
  float3 painted=lerp(snow,ink,wash);
  float ripple=inkBand(frac(pos.y*.89+.15*sin(pos.x*.9))-.5,.025,.07+min(aa,.25))*smoothstep(.55,.83,noise(pos*float2(.69,2.2)));
  float3 lake=lerp(snow,float3(.24,.37,.42),.78+.08*grain);
  lake=lerp(lake,ink,ripple*.28);
  painted=lerp(painted,lake,water);painted=lerp(painted,ink,bank*.75);
  float cover=canopy(id,local,info);
  float r=saturate(relief(pos,info,height,aa)*_LandscapeInks.y)*(1-water)*(1-.72*smoothstep(.12,.65,cover));
  painted=lerp(painted,ink,r*.90);
  painted=lerp(painted,lerp(ink,float3(.056,.088,.070),.63),saturate(woodland(pos,cover,aa)*_LandscapeInks.x)*(1-water));
  return painted;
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
 float3 auroraPaper(float3 paper,float2 world){
  if(_PaperAurora.x<=.0001)return paper;
  // Broad world-anchored folds: weather only, with no undisclosed landscape input.
  float2 p=mul(float2x2(.94,-.34,.34,.94),world)/max(20,_PaperAurora.y);
  float phase=p.y+sin(p.x*2.1+_PaperAurora.z*.35)*.35+sin(p.x*4.7-_PaperAurora.z*.2)*.1;
  float band=pow(.5+.5*cos(phase*6.28318-_PaperAurora.z*.18),5);
  float fringe=pow(.5+.5*cos((phase+.17)*6.28318-_PaperAurora.z*.18),9);
  float fold=.7+.3*sin(p.x*5+_PaperAurora.z*.4);
  // Tint the paper stock before drawing ink: rail strokes, labels and icons remain readable.
  float3 green=paper*float3(.36,.82,.75)+_PaperAuroraLow.rgb*.20;
  float3 violet=paper*float3(.73,.58,.89)+_PaperAuroraHigh.rgb*.20;
  paper=lerp(paper,green,band*fold*_PaperAurora.x);
  return lerp(paper,violet,fringe*fold*_PaperAurora.x*.55);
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
   #if UNITY_REVERSED_Z
   bool surface=depth>.000001;
   #else
   bool surface=depth<.999999;
   depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
   #endif
   float3 scenePoint=ComputeWorldSpacePosition(i.uv,depth,_InverseViewProjection);
   // The backing below missing/unloaded terrain is not surveyed scenery. Its
   // oblique projection can otherwise expose a bright rectangular patch at night.
   visibleModel=surface&&scenePoint.y>_MapBackingHeight+.05?nearKnown(scenePoint.xz):0;
   if(_HasShelterOutline>.5)visibleModel=max(visibleModel,SAMPLE_TEXTURE2D_LOD(_ShelterOutline,sampler_ShelterOutline,i.uv,0).r);
  }
  // Close view contains real models and a plain undisclosed backdrop only: no paper ink or texture.
  float snowAir=_NearWeather.y*smoothstep(_Train.w*.7,_Train.w*3.2,length(p.xz-_Train.xz));
  // Pulling the lens away adds snowy air between it and the miniature scene.
  // This is optical contrast only; ink develops separately and stays readable.
  snowAir=1-(1-snowAir)*(1-_NearWeather.z);
  visibleModel*=1-snowAir;
  float3 air=_UnknownBackground.rgb*(1+.035*(noise(p.xz*.12)-.5));
  if(_ChartBlend<=0)return half4(air,1-visibleModel);
  float2 c=cellAt(p.xz);float4 info=cell(c);
  float2 uv=(p.xz-_ChartRect.xy)/(_ChartRect.zw-_ChartRect.xy);
  // The near view returned above. Develop paper texture only once the models have faded.
  float3 paper=_Paper.rgb;
  if(_ChartBlend>.5)paper=lerp(paper,paperStock(p.xz),smoothstep(.5,1,_ChartBlend));
  paper=lerp(paper,auroraPaper(paper,p.xz),smoothstep(.35,1,_ChartBlend));
  // Empty paper is deliberately independent of terrain/landmark truth.
  float grid=min(abs(frac(p.x/24)-.5),abs(frac(p.z/24)-.5));
  float3 color=lerp(paper,_Ink.rgb,smoothstep(.018,0,grid)*.035);
  float2 local=(p.xz-centre(c))/_ChartGrid.x;
  if(info.a>0){
   float3 painted=paintedTerrain(p.xz,c,info,local,paper);
   color=lerp(paper,painted,knownAt(p.xz));
  }
  // A confirmed/partially observed landmark need not reveal its centre cell's terrain.
  float mark=round(info.b*255),aa=max(.035,length(fwidth(local))*.65);
  float symbol=mark>.5?building(local,false):0;
  if(mark>1.5)symbol=building(local,true);
  if(mark>2.5)symbol=1-smoothstep(.025,.025+aa,abs(length(local*float2(.8,1.3))-.27));
  if(mark>4.5)symbol=1-smoothstep(.025,.025+aa,abs(abs(local.x)+abs(local.y)-.36));
  color=lerp(color,_Ink.rgb,symbol*.85);
  float2 rail=SAMPLE_TEXTURE2D_LOD(_ChartRail,sampler_ChartRail,uv,0).rg;
  float dash=step(frac((p.x+p.z)*.35),.58);
  // Two ink rails with short cross-ties. Reports remain a separate dashed convention.
  float lineAA=max(.045,fwidth(rail.r));
  float twin=(1-smoothstep(.13,.13+lineAA,abs(rail.r-.48)))*step(.02,rail.r);
  float ties=step(frac((p.x+p.z)*1.5),.2)*smoothstep(.08,.22,rail.r);
  color=lerp(color,_Ink.rgb,rail.g*dash*.65);
  float track=max(max(twin,ties),smoothstep(.18,.88,rail.r)*.64)*info.a;
  color=lerp(color,_Ink.rgb*float3(.82,.74,.70),track);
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
   float2 cardEdge=min(legendUV,1-legendUV);
   float backing=smoothstep(0,.068,min(cardEdge.x,cardEdge.y));
   color=lerp(color,paper,fade*backing*.80);
   color=lerp(color,_Ink.rgb,ink*fade);alpha=lerp(alpha,1,fade);
  }
  float lampFalloff=saturate(pow(saturate(1-distance(p.xz,_DeskLamp.xy)/max(1,_DeskLamp.z)),2)*_DeskLamp.w*3)*modelFade;
  color=lerp(color,color*float3(1.1,.87,.65)+_DeskLampColor.rgb*.16,lampFalloff);
  float weatherFalloff=pow(saturate(1-distance(p.xz,_WeatherGlow.xy)/max(1,_WeatherGlow.z)),2)*_WeatherGlow.w*modelFade;
  color=lerp(color,color*(.65+_WeatherGlowColor.rgb*.35)+_WeatherGlowColor.rgb*.18,weatherFalloff);
  return half4(color,alpha);
 }
 ENDHLSL
 }
 // Mark only triangles which actually supplied the main camera's visible opaque depth.
 Pass { Cull Back ZTest Always ZWrite Off
 HLSLPROGRAM
 #pragma vertex OutlineVert
 #pragma fragment OutlineFrag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 float4x4 _OutlineViewProjection;float _ShelterOpacity;float4 _LegendViewport,_ShelterBase;
 struct Outline {float4 pos:SV_POSITION;float height:TEXCOORD0;};
 Outline OutlineVert(float3 pos:POSITION){Outline o;float3 world=TransformObjectToWorld(pos);o.pos=mul(_OutlineViewProjection,float4(world,1));o.height=world.y;return o;}
 half4 OutlineFrag(Outline i):SV_Target{
  float depth=SampleSceneDepth(i.pos.xy/_LegendViewport.xy);
  clip(0.000002-abs(i.pos.z-depth));
  float baseFade=_ShelterBase.y>0?smoothstep(0,_ShelterBase.y,i.height-_ShelterBase.x):1;
  return _ShelterOpacity*baseFade;
 }
 ENDHLSL
 }
 // A screen-sized annotation at the disclosed map cell, in the same ink phase as the sheet.
 Pass { Cull Off ZTest Always ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex SignVert
 #pragma fragment SignFrag
 #pragma target 3.5
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 float4x4 _OutlineViewProjection,_InverseViewProjection;
 float4 _LegendViewport,_LegendOrigin,_Ink,_Train;float _SignPixels,_PlaneY,_ChartBlend,_TableVisible;
 struct Sign {float4 pos:SV_POSITION;float3 glyph:TEXCOORD0;};
 Sign SignVert(float3 anchor:POSITION,float3 glyph:TEXCOORD0){
  Sign o;o.pos=mul(_OutlineViewProjection,float4(anchor.x,_PlaneY,anchor.z,1));
  float size=glyph.z>=7?_SignPixels*(glyph.z>=11?1.35:1.50):_SignPixels;
  o.pos.xy+=glyph.xy*size*2/_LegendViewport.xy*o.pos.w;o.glyph=glyph;return o;
 }
 float bar(float2 p,float2 a,float2 b){float2 d=b-a;return length(p-a-d*saturate(dot(p-a,d)/dot(d,d)));}
 // Schematic roofs retain an unambiguous outline at a whole-region reading distance.
 // Several roofs denote scale; they do not claim a count or plan of unseen houses.
 float2 roofMark(float2 p,float2 at,float size){
  p=(p-at)/size;float aa=max(.04,length(fwidth(p))*.5);
  float roof=(1-smoothstep(.40,.40+aa,abs(p.x)))*step(-.02,p.y)*(1-smoothstep(.40,.40+aa,p.y+abs(p.x)*.86));
  float wall=(1-smoothstep(.31,.31+aa,abs(p.x)))*smoothstep(-.41,-.41+aa,p.y)*(1-smoothstep(-.04,.02,p.y));
  float edge=min(bar(p,float2(-.43,-.02),float2(0,.39)),bar(p,float2(0,.39),float2(.43,-.02)));
  edge=min(edge,min(bar(p,float2(-.31,-.03),float2(-.31,-.41)),bar(p,float2(.31,-.03),float2(.31,-.41))));
  edge=min(edge,bar(p,float2(-.36,-.41),float2(.36,-.41)));
  float ink=1-smoothstep(.025,.025+aa,edge);
  float door=(1-smoothstep(.047,.047+aa,abs(p.x-.09)))*smoothstep(-.42,-.35,p.y)*(1-smoothstep(-.14,-.10,p.y));
  return float2(max(max(ink,door*.75),wall*.13),roof);
 }
 float outline(float d,float2 p){return 1-smoothstep(.025,.025+max(.035,length(fwidth(p))*.45),d);}
 float2 shelterMark(float2 p){
  // Open frame, roof and bench. No wall/door that would imply a dwelling.
  float roof=min(bar(p,float2(-.76,.30),float2(-.05,.57)),bar(p,float2(-.05,.57),float2(.76,.30)));
  roof=min(roof,bar(p,float2(-.76,.30),float2(.76,.30)));
  float posts=min(bar(p,float2(-.61,.27),float2(-.61,-.54)),bar(p,float2(.61,.27),float2(.61,-.54)));
  float seat=bar(p,float2(-.38,-.18),float2(.38,-.18));
  seat=min(seat,min(bar(p,float2(-.29,-.21),float2(-.29,-.46)),bar(p,float2(.29,-.21),float2(.29,-.46))));
  float base=bar(p,float2(-.77,-.55),float2(.77,-.55));
  return float2(outline(min(min(posts,seat),base),p),outline(roof,p));
 }
 float2 ruinMark(float2 p,bool buried){
  float roof=min(bar(p,float2(-.74,.12),float2(-.16,.62)),bar(p,float2(-.16,.62),float2(buried?.58:.23,buried?.18:.37)));
  float chimney=min(bar(p,float2(.04,.49),float2(.04,.79)),bar(p,float2(.04,.79),float2(.26,.79)));
  chimney=min(chimney,bar(p,float2(.26,.79),float2(.26,.40)));
  float left=bar(p,float2(-.57,.07),float2(-.57,-.32));
  float right=bar(p,float2(.53,-.18),float2(.53,-.40));
  float floor=bar(p,float2(-.76,-.44),float2(.80,-.44));
  float drift=abs(p.y-(-.20+.055*sin(p.x*5)))*step(abs(p.x),.84)+(1-step(abs(p.x),.84))*9;
  float debris=min(bar(p,float2(.22,-.23),float2(.67,.02)),bar(p,float2(.65,-.33),float2(.83,-.17)));
  return float2(outline(min(min(left,right),buried?drift:min(floor,debris)),p),outline(min(roof,buried?chimney:9),p)*.78);
 }
 half4 SignFrag(Sign i):SV_Target{
  float2 uv=i.pos.xy/_LegendViewport.xy;
  float2 legend=(float2(uv.x,1-uv.y)*_LegendViewport.xy-_LegendOrigin.xy);
  if(_LegendViewport.w>.5&&all(legend>=0)&&all(legend<=float2(300,176)*min(1,min(_LegendViewport.x/740,_LegendViewport.y/480))))discard;
  if(_TableVisible>.5){
   float z=SampleSceneDepth(uv);
   #if UNITY_REVERSED_Z
    bool surface=z>.000001;
   #else
    bool surface=z<.999999;z=lerp(UNITY_NEAR_CLIP_VALUE,1,z);
   #endif
   if(surface&&ComputeWorldSpacePosition(uv,z,_InverseViewProjection).y>_PlaneY+.02)discard;
  }
  float2 p=i.glyph.xy;bool settlement=i.glyph.z>=7;bool crater=!settlement&&i.glyph.z!=2,cut=!settlement&&i.glyph.z>=2;
  // An irregular rim with short inward hachures leaves a clear centre for a second fact.
  float rim=abs(length(p*float2(.95,1.14))-(.76+.043*sin(atan2(p.y,p.x)*3)));
  float hatch=min(bar(p,float2(-.67,.31),float2(-.48,.21)),bar(p,float2(.39,.51),float2(.29,.37)));
  hatch=min(hatch,bar(p,float2(.37,-.54),float2(.28,-.40)));
  float a=crater?1-smoothstep(.035,.035+1/_SignPixels,min(rim,hatch)):0;
  // Two broken rails, with a transverse sleeper on each surviving side.
  float2 q=float2(.94*p.x-.342*p.y,.342*p.x+.94*p.y)/(crater?.66:1);
  float2 k=float2(abs(q.x),q.y*sign(q.x));
  float iron=min(bar(k,float2(.24,.19),float2(.77,.19)),bar(k,float2(.16,-.19),float2(.77,-.19)));
  iron=min(iron,bar(k,float2(.61,-.34),float2(.61,.34)));
  float b=cut?1-smoothstep(.047,.047+1/(_SignPixels*(crater?.66:1)),iron):0;
  // The train's position stays in front of handwritten notes at the same location.
  float3 sheet=ComputeWorldSpacePosition(uv,i.pos.z,_InverseViewProjection);
  float r=length(sheet.xz-_Train.xz)/max(.45,max(length(fwidth(sheet.xz)),.02)*4);
  float train=max(1-smoothstep(.12,.23,abs(r-.72)),1-smoothstep(.16,.24,r));
  float2 home=0;
  if(settlement){
   #if UNITY_UV_STARTS_AT_TOP
    p.y=-p.y;
   #endif
   if(i.glyph.z<7.5)home=roofMark(p,float2(0,0),1.65);
   else if(i.glyph.z>=14.5){
    // A witnessed warning sign, not a mapped crater or a claim of current exposure.
    float radius=length(p);float aa=max(.035,length(fwidth(p))*.45);
    float ring=outline(abs(radius-.79),p);
    float angle=atan2(p.y,p.x);
    float lobes=smoothstep(0,aa*4,cos(3*(angle-1.5707963)))*smoothstep(.19,.19+aa,radius)*(1-smoothstep(.62,.62+aa,radius));
    float center=1-smoothstep(.09,.09+aa,radius);
    home=float2(max(ring,max(lobes,center)),0);
   }else if(i.glyph.z>=13.5){
    // Ice-fishing site: fish and line, deliberately no house/roof or reward colour.
    float body=abs(length((p-float2(.12,-.10))*float2(1.45,2.8))-.66)/2.8;
    float tail=min(bar(p,float2(-.32,-.10),float2(-.70,.20)),bar(p,float2(-.70,.20),float2(-.70,-.39)));
    tail=min(tail,bar(p,float2(-.70,-.39),float2(-.32,-.10)));
    float fishingLine=min(bar(p,float2(.20,.70),float2(.20,.29)),bar(p,float2(.20,.29),float2(.05,.15)));
    float eye=length(p-float2(.35,-.04));
    home=float2(max(outline(min(min(body,tail),fishingLine),p),1-smoothstep(.025,.07,eye)),0);
   }else if(i.glyph.z>=11){
    home=i.glyph.z<11.5?shelterMark(p):ruinMark(p,i.glyph.z<12.5);
   }else{
    float size=i.glyph.z<8.5?1.00:.88;
    home=max(roofMark(p,float2(-.39,.05),size),roofMark(p,float2(.39,-.22),size));
    if(i.glyph.z>=8.5)home=max(home,roofMark(p,float2(.10,.46),.80));
    if(i.glyph.z>=9.5)home=max(home,roofMark(p,float2(-.30,-.48),.75));
   }
  }
  float alpha=max(max(a,b),max(home.x,home.y*.92))*smoothstep(.5,1,_ChartBlend)*(1-train);
  return half4(lerp(_Ink.rgb,float3(.29,.055,.024),settlement?home.y*(1-home.x)*(i.glyph.z>=12?.25:1):b),alpha);
 }
 ENDHLSL
 }
 }
}
