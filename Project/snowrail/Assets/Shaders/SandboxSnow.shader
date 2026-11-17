Shader "Snowrail/SandboxSnow" {
 Properties {_BaseColor("Color",Color)=(1,1,1,1)}
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Pass {Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 float4 _SnowPatch,_SnowCamera;float _SnowEdge,_HasTexture;TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
 struct V {float4 vertex:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};struct O {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;float3 world:TEXCOORD1;};
 O Vert(V v){O o;o.world=TransformObjectToWorld(v.vertex.xyz);o.vertex=TransformWorldToHClip(o.world);o.uv=v.uv;o.color=v.color;return o;}
 half4 Frag(O i):SV_Target {float r=length(i.uv*2-1);
  clip(_SnowCamera.w-.5);clip(.01-distance(_WorldSpaceCameraPos,_SnowCamera.xyz));
  float2 inset=_SnowPatch.zw-abs(i.world.xz-_SnowPatch.xy);
  float edge=smoothstep(0,max(.01,_SnowEdge),min(inset.x,inset.y));
  float shape=lerp(1-smoothstep(.2,1,r),SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a,_HasTexture);
  return half4(i.color.rgb,i.color.a*shape*edge);}
 ENDHLSL
 }}
}
