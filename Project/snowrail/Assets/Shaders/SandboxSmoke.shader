Shader "Snowrail/Sandbox Smoke" {
 Properties {_Tint("烟色",Color)=(.3,.34,.38,.28)}
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Pass {Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 float4 _Tint;
 struct A {float4 positionOS:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
 struct V {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
 V Vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.uv=a.uv;o.color=a.color;return o;}
 half4 Frag(V i):SV_Target{float2 p=i.uv*2-1;float r=length(p);float feather=1-smoothstep(.15,1,r);float lobes=.8+.2*sin(p.x*8+sin(p.y*7));return half4(_Tint.rgb,_Tint.a*i.color.a*feather*feather*lobes);}
 ENDHLSL
 }
 }
}
