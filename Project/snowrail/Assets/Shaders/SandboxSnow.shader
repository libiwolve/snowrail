Shader "Snowrail/SandboxSnow" {
 Properties {_BaseColor("Color",Color)=(1,1,1,1)}
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Pass {Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct V {float4 vertex:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};struct O {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
 O Vert(V v){O o;o.vertex=TransformObjectToHClip(v.vertex.xyz);o.uv=v.uv;o.color=v.color;return o;}
 half4 Frag(O i):SV_Target {float r=length(i.uv*2-1);return half4(i.color.rgb,i.color.a*(1-smoothstep(.2,1,r)));}
 ENDHLSL
 }}
}
