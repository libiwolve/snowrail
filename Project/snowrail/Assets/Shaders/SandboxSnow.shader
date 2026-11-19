Shader "Snowrail/SandboxSnow" {
 Properties {_BaseColor("Color",Color)=(1,1,1,1)}
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 float _SnowLocalLightResponse,_SnowWidth;
 float4 _SnowPatch,_SnowCamera,_SnowVertical,_SnowTint;float _SnowEdge,_HasTexture,_SnowAfterChart,_SnowChartFade;TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
 float4x4 _SnowDrySpaces[16];int _SnowDryCount;float _SnowNearFade,_Hail;
 struct V {float4 vertex:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};struct O {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;float3 world:TEXCOORD1;};
 O Vert(V v){O o;o.world=TransformObjectToWorld(v.vertex.xyz);o.vertex=TransformWorldToHClip(o.world);o.uv=v.uv;o.color=v.color;return o;}
 half4 Flake(O i) {float r=length(i.uv*2-1);
  [loop] for(int space=0;space<_SnowDryCount;space++){
   float3 local=abs(mul(_SnowDrySpaces[space],float4(i.world,1)).xyz)-1;clip(max(local.x,max(local.y,local.z)));
  }
  clip(_SnowCamera.w-.5);clip(.01-distance(_WorldSpaceCameraPos,_SnowCamera.xyz));
  float2 inset=_SnowPatch.zw-abs(i.world.xz-_SnowPatch.xy);
  float edge=smoothstep(0,max(.01,_SnowEdge),min(inset.x,inset.y));
  if(_SnowVertical.z>0)edge*=smoothstep(0,_SnowVertical.z,min(i.world.y-_SnowVertical.x,_SnowVertical.y-i.world.y));
  if(_SnowNearFade>0)edge*=smoothstep(.12,_SnowNearFade,distance(i.world,_WorldSpaceCameraPos));
  float shape=lerp(1-smoothstep(.2,1,r),SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a,_HasTexture);
  shape=lerp(shape,1-smoothstep(.55,.9,r),_Hail);
  // Stretch particles run along V; narrow the crosswind silhouette without shortening the trail.
  if(_SnowWidth>0&&_SnowWidth<1)shape*=1-smoothstep(_SnowWidth*.4,_SnowWidth,abs(i.uv.x*2-1));
  half3 illumination=0;
  #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
   uint count=GetAdditionalLightsCount();
   for(uint lightIndex=0;lightIndex<count;lightIndex++){
    Light light=GetAdditionalLight(lightIndex,i.world,half4(1,1,1,1));
    illumination+=light.color*light.distanceAttenuation*light.shadowAttenuation;
   }
  #endif
  // Scatter local incident light; an unlit flake retains only the shared ambient snow colour.
  half3 local=illumination*_SnowLocalLightResponse;
  half3 tint=_SnowTint.rgb+(1-_SnowTint.rgb)*local/(1+local);
  return half4(tint,i.color.a*shape*edge);}
 ENDHLSL
 Pass {Tags {"LightMode"="UniversalForward"} Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma target 3.5
 #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
 #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 half4 Frag(O i):SV_Target{clip(.5-_SnowAfterChart);return Flake(i);}
 ENDHLSL
 }
 // Only weather is added after exploration concealment. Still depth-test against opaque scenery.
 Pass {Blend SrcAlpha OneMinusSrcAlpha ZWrite Off ZTest Always Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment SnowAfterChart
 #pragma target 3.5
 #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
 #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 half4 SnowAfterChart(O i):SV_Target{
  float scene=SampleSceneDepth(i.vertex.xy/_ScaledScreenParams.xy);
  #if UNITY_REVERSED_Z
   float separation=i.vertex.z-scene;
  #else
   float separation=scene-i.vertex.z;
  #endif
  clip(separation);
  half4 color=Flake(i);color.a*=_SnowChartFade;return color;
 }
 ENDHLSL
 }
 }
}
