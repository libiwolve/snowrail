Shader "Snowrail/Thermal Water" {
 Properties {
  _Deep("Deep warm water",Color)=(.055,.16,.18,1)
  _Glint("Flow reflections",Color)=(.32,.57,.59,1)
  _Speed("Surface flow speed",Float)=.32
  _Scale("Ripple scale",Float)=1.8
  _FlowContrast("Flow highlight strength",Range(0,1))=.28
  _EddyStrength("Local current variation",Range(0,2))=.65
 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent"}
  Pass {
   Tags {"LightMode"="UniversalForward"}
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off
   Cull Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    half4 _Deep,_Glint;float _Speed,_Scale,_FlowContrast,_EddyStrength;
   CBUFFER_END
   struct A {float4 positionOS:POSITION;half4 color:COLOR;};
   struct V {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;half mask:TEXCOORD1;};
   float Hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
   float Noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);}
   V Vert(A a){V v;v.world=TransformObjectToWorld(a.positionOS.xyz);v.positionCS=TransformWorldToHClip(v.world);v.mask=a.color.a;return v;}
   half4 Frag(V v):SV_Target {
    float2 p=v.world.xz;float t=_Time.y*_Speed;
    float across=p.x*.23+p.y*.97;
    float along=p.x*.97-p.y*.23;
    float2 flow=float2(along*.42-t*.16,across*.62-t*.28);
    float localCurrent=Noise(p*.17+float2(t*.035,-t*.045));
    float warp=Noise(flow*.35)*4.4+Noise(flow*.73+11)*1.6
      +(Noise(flow*1.1+29)-.5)*_EddyStrength*3;
    float phase=across*_Scale-t*1.7+warp;
    float breakup=smoothstep(.46,.72,Noise(flow*1.6+float2(0,t*.08)));
    float waveDistance=abs(sin(phase));
    float width=max(.065,fwidth(phase)*.7);
    float streak=(1-smoothstep(.03,.03+width,waveDistance))*breakup;
    // Short crossing ripples break up the regular bands of the main current.
    float crossPhase=(along*.56+across*.38)*_Scale+t*.65+warp*1.3;
    float crossWidth=max(.07,fwidth(crossPhase)*.7);
    float crossRipple=(1-smoothstep(.03,.03+crossWidth,abs(sin(crossPhase))))
      *smoothstep(.53,.77,Noise(flow*.9+53))*_EddyStrength;
    float swell=Noise(flow*.24+37);
    half3 color=lerp(_Deep.rgb,_Glint.rgb,saturate(.10+swell*.10+localCurrent*.06
      +(streak+crossRipple*.55)*_FlowContrast));
    return half4(color,smoothstep(0,1,v.mask)*.94);
   }
   ENDHLSL
  }
 }
}
