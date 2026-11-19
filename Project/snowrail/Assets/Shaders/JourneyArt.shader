Shader "Snowrail/Journey Art"
{
    Properties
    {
        _HazeColor ("Haze", Color) = (.67,.75,.80,1)
        _HazeStart ("Haze start", Float) = 140
        _HazeEnd ("Haze end", Float) = 1000
        _TreeTintEnabled ("Fixed per tree tint in UV0", Float) = 0
        _TreeInstancesEnabled ("Shared tree instance tint", Float) = 0
        _ForestLodNearWeight ("Forest near coverage", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "JourneyLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _HazeColor;
                float _HazeStart, _HazeEnd, _TreeTintEnabled, _TreeInstancesEnabled, _ForestLodNearWeight;
            CBUFFER_END
            UNITY_INSTANCING_BUFFER_START(TreeInstanceData)
                UNITY_DEFINE_INSTANCED_PROP(float4, _TreeInstanceTint)
            UNITY_INSTANCING_BUFFER_END(TreeInstanceData)
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; float2 jitter:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; half4 color:COLOR; float2 jitter:TEXCOORD2; };
            V Vert(A a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                V o; o.positionWS=TransformObjectToWorld(a.positionOS.xyz);
                o.positionCS=TransformWorldToHClip(o.positionWS);
                o.normalWS=TransformObjectToWorldNormal(a.normalOS);o.color=a.color;
                o.jitter=_TreeInstancesEnabled>.5?UNITY_ACCESS_INSTANCED_PROP(TreeInstanceData,_TreeInstanceTint).xy:a.jitter;return o;
            }
            half4 Frag(V i):SV_Target
            {
                float coverage=frac(52.9829189*frac(dot(floor(i.positionCS.xy),float2(.06711056,.00583715))));
                clip(_ForestLodNearWeight-coverage);
                half3 color=JourneySurfaceLight(i.color.rgb,i.normalWS,i.positionWS);
                if(_TreeTintEnabled>.5)color*=(1+i.jitter.x)*half3(1+i.jitter.y,1,1-i.jitter.y);
                float haze=smoothstep(_HazeStart,_HazeEnd,distance(_WorldSpaceCameraPos,i.positionWS));
                haze*=.78*(1-unity_OrthoParams.w);
                return half4(lerp(color,_HazeColor.rgb,haze),1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex NormalVert
            #pragma fragment NormalFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _HazeColor;
                float _HazeStart, _HazeEnd, _TreeTintEnabled, _TreeInstancesEnabled, _ForestLodNearWeight;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; };
            V NormalVert(A a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.normalWS=TransformObjectToWorldNormal(a.normalOS);return o;
            }
            half4 NormalFrag(V i):SV_Target
            {
                float coverage=frac(52.9829189*frac(dot(floor(i.positionCS.xy),float2(.06711056,.00583715))));
                clip(_ForestLodNearWeight-coverage);
                float3 normal=normalize(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                normal=PackFloat2To888(saturate(PackNormalOctQuadEncode(normal)*.5+.5));
                #endif
                return half4(normal,0);
            }
            ENDHLSL
        }
        // Weather and distance effects must read the tree surface, not terrain behind it.
        // Match the visible pass's instancing and LOD coverage in the URP depth prepass.
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _HazeColor;
                float _HazeStart, _HazeEnd, _TreeTintEnabled, _TreeInstancesEnabled, _ForestLodNearWeight;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS:SV_POSITION; };
            V DepthVert(A a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);return o;
            }
            half4 DepthFrag(V i):SV_Target
            {
                float coverage=frac(52.9829189*frac(dot(floor(i.positionCS.xy),float2(.06711056,.00583715))));
                clip(_ForestLodNearWeight-coverage);
                return 0;
            }
            ENDHLSL
        }
    }
}
