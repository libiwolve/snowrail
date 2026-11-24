Shader "Snowrail/Sandbox Aurora Curtain" {
 Properties {_AuroraLow("Lower tint",Color)=(.16,.68,.48,1) _AuroraHigh("Upper tint",Color)=(.34,.30,.65,1)}
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-30"}
 Pass { Blend SrcAlpha One ZWrite Off ZTest Always Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 float4 _AuroraLow,_AuroraHigh,_AuroraMotion;float _AuroraOpacity,_AuroraTime;
 TEXTURE2D(_SandboxReliefDistance);SAMPLER(sampler_SandboxReliefDistance);float _SandboxUseReliefDistance;
 struct A{float3 position:POSITION;float2 uv:TEXCOORD0;};
 struct V{float4 position:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;};
 V Vert(A a){V o;float3 p=a.position;
  float t=_AuroraTime;
  float wave=sin(a.uv.x*17-t*.8+sin(a.uv.x*7+t*.37))*_AuroraMotion.x
      +sin(a.uv.x*39+t*.65)*_AuroraMotion.y;
  p.z+=wave*(.3+a.uv.y);p.y+=sin(a.uv.x*21-t*.55)*_AuroraMotion.z;
  o.world=TransformObjectToWorld(p);o.position=TransformWorldToHClip(o.world);o.uv=a.uv;
  // Orthographic cartography has a short ground-detail near plane. The high
  // world-space curtain may sit above that plane; extend only its draw range,
  // preserving the terrain camera, shadow cascades and perspective cabin lens.
  if(unity_OrthoParams.w>.5)o.position.z=clamp(o.position.z,.00001*o.position.w,.99999*o.position.w);
  #if UNITY_REVERSED_Z
   o.position.z=max(o.position.z,.00001*o.position.w);
  #else
   o.position.z=min(o.position.z,.99999*o.position.w);
  #endif
  return o;}
 half4 Frag(V i):SV_Target{
  float2 uv=GetNormalizedScreenSpaceUV(i.position.xy);float depth=SampleSceneDepth(uv);
  #if UNITY_REVERSED_Z
   clip(i.position.z-depth);
  #else
   clip(depth-i.position.z);
  #endif
  float distanceToEye=distance(i.world,_WorldSpaceCameraPos);
  if(_SandboxUseReliefDistance>.5)clip(SAMPLE_TEXTURE2D(_SandboxReliefDistance,sampler_SandboxReliefDistance,uv).r*1024+.1-distanceToEye);
  float x=i.uv.x;
  float drift=x+sin(x*13-_AuroraTime*.7)*.006;
  float lower=.025+.035*(.5+.5*sin(x*41+sin(x*19+_AuroraTime)));
  float y=i.uv.y-lower;
  float edge=smoothstep(0,.08,x)*(1-smoothstep(.92,1,x));
  float height=smoothstep(0,.045,y)*(1-smoothstep(.30,.98,y));
  float folds=.65+.35*sin(x*25-_AuroraTime*.8+sin(x*53+_AuroraTime*.55));
  float ribs=.55+.45*pow(.5+.5*sin(drift*480-_AuroraTime*2+sin(x*60+_AuroraTime*.4)*3),2);
  float nearFade=unity_OrthoParams.w>.5?1:smoothstep(8,24,-TransformWorldToView(i.world).z);
  float3 tint=lerp(_AuroraLow.rgb,_AuroraHigh.rgb,smoothstep(.18,.72,y));
  return half4(tint,edge*height*folds*ribs*nearFade*_AuroraOpacity);
 }
 ENDHLSL
 }
 }
}
