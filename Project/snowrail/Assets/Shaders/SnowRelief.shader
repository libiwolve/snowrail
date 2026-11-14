Shader "Snowrail/Snow relief"
{
 Properties {
  _Shape("Slope and hollow field",2D)="gray"{}
  _FieldRect("Field origin XZ and size XZ",Vector)=(0,0,1,1)
  _LichenMask("Local tundra with living lichen",2D)="black"{}
  _LichenColor("Lichen under snow",Color)=(.51,.55,.43,1)
  _LichenAmount("Exposed lichen",Range(0,1))=0
  _LichenGlade("Exposed patch centre XZ and radii",Vector)=(0,0,1,1)
  _Snow("Lit snow",Color)=(.89,.92,.94,1)
  _Shade("Sheltered snow",Color)=(.57,.68,.76,1)
  _Stone("Exposed stone",Color)=(.38,.45,.49,1)
  _StoneAmount("Wind-scoured faces",Range(0,1))=.62
  [Toggle(_RIDGE_FIELD)] _RidgeEnabled("Use published highland exposure",Float)=0
  _RidgeField("Highland slope, shoulder and coverage",2D)="black"{}
  _RidgeRect("Highland field world XZ origin and size",Vector)=(0,0,1,1)
  _RidgeSchist("Cold layered bedrock",Color)=(.37,.42,.45,1)
  _RidgeStrength("Highland face contrast",Range(0,1))=.8
  _KeyXZ("Painted winter light direction XZ",Vector)=(.78,0,-.63,0)
  _HazeColor("Haze",Color)=(.67,.75,.80,1)
  _HazeStart("Haze start",Float)=140
  _HazeEnd("Haze end",Float)=1000
  _TileReadability("Sand table hex edge strength",Range(0,0.4))=0
  _TileGrid("Map origin XZ, cell width, row spacing",Vector)=(0,0,1.73205,1.5)
 }
 SubShader {Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
 Pass { Tags {"LightMode"="UniversalForward"}
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma shader_feature_local_fragment _RIDGE_FIELD
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 TEXTURE2D(_Shape); SAMPLER(sampler_Shape);
 TEXTURE2D(_LichenMask); SAMPLER(sampler_LichenMask);
 TEXTURE2D(_RidgeField); SAMPLER(sampler_RidgeField);
 CBUFFER_START(UnityPerMaterial)
 float4 _FieldRect,_KeyXZ,_LichenGlade;half4 _Snow,_Shade,_Stone,_HazeColor,_LichenColor;float _StoneAmount,_HazeStart,_HazeEnd,_LichenAmount;
 float4 _RidgeRect;half4 _RidgeSchist;float _RidgeStrength;
 float4 _TileGrid;float _TileReadability;
 CBUFFER_END
 struct A{float4 pos:POSITION;float3 normal:NORMAL;half4 color:COLOR;};
 struct V{float4 clip:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;half4 color:COLOR;};
 V Vert(A a){V o;o.world=TransformObjectToWorld(a.pos.xyz);o.clip=TransformWorldToHClip(o.world);o.normal=TransformObjectToWorldNormal(a.normal);o.color=a.color;return o;}
 float Hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
 float Noise(float2 p){float2 id=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(Hash(id),Hash(id+float2(1,0)),f.x),lerp(Hash(id+float2(0,1)),Hash(id+1),f.x),f.y);}
 half4 Frag(V i):SV_Target{
  float2 xz=i.world.xz;Light light=GetMainLight();float3 n=normalize(i.normal);
  float3 base=i.color.rgb*(half3(.36,.40,.44)+light.color*saturate(dot(n,light.direction))*.72);
  float wind=Noise(float2(xz.x*.04+xz.y*.016,xz.y*.3));base*=1-step(.6,min(i.color.r,min(i.color.g,i.color.b)))*(.025+.065*wind);
  float2 uv=(xz-_FieldRect.xy)/_FieldRect.zw;
  float4 f=SAMPLE_TEXTURE2D(_Shape,sampler_Shape,uv);float2 grad=(f.rg*2-1)*1.6;
  float3 broad=normalize(float3(-grad.x,1,-grad.y));float exposure=dot(broad.xz,normalize(_KeyXZ.xz));
  float grain=Noise(xz*.066)*.64+Noise(xz*.17+4.7)*.36;
  float shelter=saturate(.30-exposure*.97+(f.b-.5)*.65);
  float stone=smoothstep(.40,.85,length(grad)+(grain-.5)*.42)*smoothstep(-.1,.62,exposure+grain*.44)*_StoneAmount;
  float3 snow=lerp(lerp(_Snow.rgb,_Shade.rgb,shelter),_Stone.rgb,stone);
  // Keep the shape of close cut faces without lighting every vertical riser as a dark stripe.
  float face=saturate(1-distance(_WorldSpaceCameraPos,i.world)/45);
  snow*=.98+(.018+.07*face)*clamp(dot(n-broad,light.direction),-.6,.6)+.025*(grain-.5);
  float3 col=lerp(base,snow,f.a);
  float footprint=length((xz-_LichenGlade.xy)/max(_LichenGlade.zw,1));
  float patch=1-smoothstep(.33,1.0,footprint+(grain-.5)*.5);
  float eligible=SAMPLE_TEXTURE2D(_LichenMask,sampler_LichenMask,uv).r;
  float2 tap=1.0/_FieldRect.zw;
  float fringe=.25*(SAMPLE_TEXTURE2D(_LichenMask,sampler_LichenMask,uv+float2(tap.x,0)).r
      +SAMPLE_TEXTURE2D(_LichenMask,sampler_LichenMask,uv-float2(tap.x,0)).r
      +SAMPLE_TEXTURE2D(_LichenMask,sampler_LichenMask,uv+float2(0,tap.y)).r
      +SAMPLE_TEXTURE2D(_LichenMask,sampler_LichenMask,uv-float2(0,tap.y)).r);
  float exposed=patch*eligible*(.14+.86*fringe)*smoothstep(.18,.77,grain+.15*(Noise(xz*.87)-.5));
  if(all(uv>=0)&&all(uv<=1))col=lerp(col,_LichenColor.rgb,exposed*_LichenAmount);
  #if defined(_RIDGE_FIELD)
   float2 ridgeUV=(xz-_RidgeRect.xy)/_RidgeRect.zw;
   float4 rf=SAMPLE_TEXTURE2D(_RidgeField,sampler_RidgeField,ridgeUV);
   float2 fall=(rf.rg*2-1)*1.6;float slope=length(fall);
   float shoulder=rf.b*2-1;
   float3 slopeN=normalize(float3(-fall.x,1,-fall.y));
   float flank=dot(slopeN,light.direction)-light.direction.y;
   // Exposed ribs follow the convex shoulders of the actual terrain. Low concave gullies retain snow.
   float windFace=dot(slopeN.xz,normalize(_KeyXZ.xz));
   float clefts=Noise(float2(dot(xz,float2(.090,.041)),dot(xz,float2(-.017,.025)))+Noise(xz*.027)*1.5);
   float rock=smoothstep(.18,.52,slope)*smoothstep(-.10,.22,windFace+shoulder*.27);
   rock*=smoothstep(.36,.73,clefts+(grain-.5)*.23)*.68;
   float3 relief=col*(1+clamp(flank*.72,-.16,.12)) + max(shoulder,0)*.014;
   float3 bedrock=_RidgeSchist.rgb*(.66+.40*saturate(dot(slopeN,light.direction)))*(.94+.12*grain);
   col=lerp(col,lerp(relief,bedrock,rock),rf.a*_RidgeStrength);
  #endif
  if (_TileReadability>0 && unity_OrthoParams.w>.5) {
   // Nearest centre of the published odd-row hex grid, including the half-offset rows.
   float2 pitch=max(_TileGrid.zw,.001), p=xz-_TileGrid.xy;
   float2 period=float2(pitch.x,2*pitch.y);
   float2 even=(frac(p/period+.5)-.5)*period;
   float2 odd=(frac((p-period*.5)/period+.5)-.5)*period;
   float2 local=dot(even,even)<dot(odd,odd)?even:odd;
   float2 q=abs(local);
   float edge=pitch.x*.5-max(q.x,dot(q,normalize(float2(.5*pitch.x,pitch.y))));
   float pixel=max(length(ddx(p)),length(ddy(p)));
   float resolved=smoothstep(5,13,pitch.x/max(pixel,.0001));
   float rim=1-smoothstep(.016,.034+pixel*.85,edge);
   col*=1-_TileReadability*resolved*rim*saturate(n.y);
  }
  float fog=smoothstep(_HazeStart,_HazeEnd,distance(_WorldSpaceCameraPos,i.world))*.78*(1-unity_OrthoParams.w);
  return half4(lerp(col,_HazeColor.rgb,fog),1);
 }
 ENDHLSL
 } } }
