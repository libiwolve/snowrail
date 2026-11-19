Shader "Snowrail/Packed Snow Lane"
{
    Properties
    {
        _SnowColor ("Snow edge", Color) = (.87,.91,.92,1)
        _PackedColor ("Packed snow", Color) = (.82,.86,.88,1)
        _TrackColor ("Worn sled tracks", Color) = (.64,.71,.74,1)
        _HalfWidth ("Lane half width (m)", Float) = .65
        _TrackOffset ("Track offset from center (m)", Float) = .27
        _TrackWidth ("Track width (m)", Float) = .095
        _EdgeWidth ("Snow edge width (m)", Float) = .22
        _HazeColor ("Haze", Color) = (.67,.75,.80,1)
        _HazeStart ("Haze start", Float) = 140
        _HazeEnd ("Haze end", Float) = 1000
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "JourneyLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _SnowColor, _PackedColor, _TrackColor, _HazeColor;
                float _HalfWidth, _TrackOffset, _TrackWidth, _EdgeWidth, _HazeStart, _HazeEnd;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 lane:TEXCOORD0; };
            struct V { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; float2 lane:TEXCOORD2; };
            V Vert(A a)
            {
                V o; o.positionWS=TransformObjectToWorld(a.positionOS.xyz);
                o.positionCS=TransformWorldToHClip(o.positionWS);
                o.normalWS=TransformObjectToWorldNormal(a.normalOS);o.lane=a.lane;return o;
            }
            half4 Frag(V i):SV_Target
            {
                // Stable, broad wear variation: no animated noise or change to the road footprint.
                float drift=.035*sin(i.lane.y*.73)+.02*sin(i.lane.y*1.91);
                float side=abs(i.lane.x);
                float edge=smoothstep(_HalfWidth-max(.01,_EdgeWidth)+drift,_HalfWidth-.02,side);
                float aa=max(.012,fwidth(i.lane.x));
                float track=1-smoothstep(_TrackWidth*.5,_TrackWidth*.5+aa,abs(side-_TrackOffset));
                float wear=.62+.18*sin(i.lane.y*.41)+.12*sin(i.lane.y*1.37);
                half3 base=lerp(_PackedColor.rgb,_TrackColor.rgb,track*wear);
                base=lerp(base,_SnowColor.rgb,edge);
                half3 color=JourneySurfaceLight(base,i.normalWS,i.positionWS);
                float haze=smoothstep(_HazeStart,_HazeEnd,distance(_WorldSpaceCameraPos,i.positionWS));
                haze*=.78*(1-unity_OrthoParams.w);
                return half4(lerp(color,_HazeColor.rgb,haze),1);
            }
            ENDHLSL
        }
    }
}
