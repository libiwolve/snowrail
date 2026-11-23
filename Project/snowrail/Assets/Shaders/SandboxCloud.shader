Shader "Snowrail/Sandbox Block Cloud" {
 Properties { _CloudTint("天气受光色",Color)=(.5,.6,.7,1) _Density("云量",Range(0,1))=1 _MapOpacity("俯视透明度",Range(0,1))=.14 _CloudFar("云距离",Float)=128 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20"}
  Pass {
   Tags {"LightMode"="UniversalForward"}
   Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Back
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float4 _CloudTint,_CloudSky;float _Density,_MapOpacity,_CloudFar,_CloudFadeStart,_ViewOpacity;
   CBUFFER_END
   TEXTURE2D(_SandboxReliefDistance);SAMPLER(sampler_SandboxReliefDistance);
   float _SandboxUseReliefDistance;
   struct A{float4 positionOS:POSITION;float3 normalOS:NORMAL;};
   struct V{float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;float3 normalWS:TEXCOORD1;};
   V Vert(A a){V o;o.positionWS=TransformObjectToWorld(a.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.positionWS);o.normalWS=TransformObjectToWorldNormal(a.normalOS);
    // Only sky meshes can extend past ground far distance; opaque terrain still occludes them.
    #if UNITY_REVERSED_Z
     o.positionCS.z=max(o.positionCS.z,.00001*o.positionCS.w);
    #else
     o.positionCS.z=min(o.positionCS.z,.99999*o.positionCS.w);
    #endif
    return o;}
   half4 Frag(V i):SV_Target{
    if(unity_OrthoParams.w>.5){
     float sceneDepth=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS.xy));
     #if UNITY_REVERSED_Z
      clip(i.positionCS.z-sceneDepth);
     #else
      clip(sceneDepth-i.positionCS.z);
     #endif
    }
    float distanceToEye=distance(i.positionWS,_WorldSpaceCameraPos);
    if(_SandboxUseReliefDistance>.5){
     float reliefDistance=SAMPLE_TEXTURE2D(_SandboxReliefDistance,sampler_SandboxReliefDistance,GetNormalizedScreenSpaceUV(i.positionCS.xy)).r*1024;
     clip(reliefDistance+.05-distanceToEye);
    }
    // Orthographic rays start across a plane, not at the camera centre. Fade
    // before that plane cuts lateral clouds into flat strips while zooming.
    float nearDistance=lerp(distanceToEye,max(0,-TransformWorldToView(i.positionWS).z-_ProjectionParams.y),unity_OrthoParams.w);
    float nearFade=smoothstep(2,6,nearDistance);
    // Fade before the actual camera far plane; no cloud wall or near clip slice.
    float farFade=1-smoothstep(_CloudFar*.72,_CloudFar*.94,distanceToEye);
    float shade=.72+.22*saturate(i.normalWS.y)+.10*dot(i.normalWS,float3(.6,0,.8));
    float alpha=_Density*lerp(.94,_MapOpacity,unity_OrthoParams.w)*nearFade*farFade*_ViewOpacity;
    float distanceHaze=smoothstep(_CloudFadeStart,max(_CloudFadeStart+1,_CloudFar*.85),distanceToEye)*(1-unity_OrthoParams.w);
    return half4(lerp(_CloudTint.rgb*shade,_CloudSky.rgb,distanceHaze),alpha*(1-distanceHaze*.8));
   }
   ENDHLSL
  }
  // Project the same prefab's softened footprint onto paper; retain its texture and ink.
  Pass {
   Blend DstColor Zero ZWrite Off ZTest Always Cull Off
   HLSLPROGRAM
   #pragma vertex PaperVert
   #pragma fragment PaperFrag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 _PaperCloudTint,_PaperCloudRect;float _PaperCloudHeight,_Density;
   TEXTURE2D(_CloudFootprint);SAMPLER(sampler_CloudFootprint);
   struct A{float4 positionOS:POSITION;float2 uv:TEXCOORD0;};
   struct V{float4 positionCS:SV_POSITION;float2 world:TEXCOORD0;float2 uv:TEXCOORD1;};
   V PaperVert(A a){V o;float3 p=TransformObjectToWorld(a.positionOS.xyz);o.world=p.xz;p.y=_PaperCloudHeight;
    o.positionCS=TransformWorldToHClip(p);o.uv=a.uv;return o;}
   half4 PaperFrag(V i):SV_Target{
    clip(i.world-_PaperCloudRect.xy+40);clip(_PaperCloudRect.zw+40-i.world);
    float alpha=SAMPLE_TEXTURE2D(_CloudFootprint,sampler_CloudFootprint,i.uv).r*_PaperCloudTint.a*_Density;
    return half4(lerp(1,_PaperCloudTint.rgb,alpha),1);
   }
   ENDHLSL
  }
  // Cache world XZ transmittance once for both cameras. White means unobstructed sky.
  Pass {
   Blend DstColor Zero ZWrite Off ZTest Always Cull Off
   HLSLPROGRAM
   #pragma vertex ShadowVert
   #pragma fragment ShadowFrag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 _CloudShadowRect;float _Density;
   TEXTURE2D(_CloudFootprint);SAMPLER(sampler_CloudFootprint);
   struct A{float4 positionOS:POSITION;float2 uv:TEXCOORD0;};
   struct V{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
   V ShadowVert(A a){V o;float3 p=TransformObjectToWorld(a.positionOS.xyz);
    o.positionCS=float4((p.xz-_CloudShadowRect.xy)/_CloudShadowRect.z*2-1,0,1);
    #if UNITY_UV_STARTS_AT_TOP
     o.positionCS.y=-o.positionCS.y;
    #endif
    o.uv=a.uv;return o;}
   half4 ShadowFrag(V i):SV_Target{
    float through=1-SAMPLE_TEXTURE2D(_CloudFootprint,sampler_CloudFootprint,i.uv).r*_Density;
    return half4(through.xxx,1);
   }
   ENDHLSL
  }
 }
}
