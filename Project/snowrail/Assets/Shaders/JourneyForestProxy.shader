Shader "Snowrail/Journey Forest Proxy"
{
    Properties { _MainTex("Tree atlas: front / top",2D)="white"{} }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct A { float4 positionOS:POSITION; float2 uv:TEXCOORD0; float2 size:TEXCOORD1; half4 color:COLOR; };
            struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float visibility:TEXCOORD1; float distance:TEXCOORD2; };
            V Vert(A a)
            {
                V o;float3 center=TransformObjectToWorld(a.positionOS.xyz);
                float3 toCamera=_WorldSpaceCameraPos-center;
                float3 direction=lerp(normalize(toCamera),normalize(UNITY_MATRIX_V[2].xyz),unity_OrthoParams.w);
                float top=smoothstep(.42,.72,direction.y);
                float mode=step(.5,a.color.r);
                float3 right=normalize(float3(direction.z,0,-direction.x)+float3(.0001,0,0));
                float3 front=center+right*(a.uv.x-.5)*a.size.y+float3(0,a.uv.y*a.size.y,0);
                float3 overhead=center+float3((a.uv.x-.5)*a.size.x,.12,(a.uv.y-.5)*a.size.x);
                o.positionCS=TransformWorldToHClip(lerp(front,overhead,mode));
                o.uv=float2((a.uv.x+a.color.g*255)/3,(a.uv.y+mode)/2);
                o.visibility=lerp(1-top,top,mode);o.distance=length(toCamera);return o;
            }
            half4 Frag(V i):SV_Target
            {
                // Ordered stochastic cutout fades between silhouette and overhead without sorting.
                float noise=frac(52.9829189*frac(dot(floor(i.positionCS.xy),float2(.06711056,.00583715))));
                clip(i.visibility-noise-.001);
                half4 color=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);clip(color.a-.3);
                float haze=smoothstep(140,1000,i.distance)*.78*(1-unity_OrthoParams.w);
                return half4(lerp(color.rgb,half3(.67,.75,.80),haze),1);
            }
            ENDHLSL
        }
    }
}
