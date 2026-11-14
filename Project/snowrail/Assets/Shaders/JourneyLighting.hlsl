#ifndef SNOWRAIL_JOURNEY_LIGHTING
#define SNOWRAIL_JOURNEY_LIGHTING
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
float JourneyHash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
float JourneyNoise(float2 p)
{
    float2 cell=floor(p),f=frac(p);f=f*f*(3-2*f);
    return lerp(lerp(JourneyHash(cell),JourneyHash(cell+float2(1,0)),f.x),lerp(JourneyHash(cell+float2(0,1)),JourneyHash(cell+1),f.x),f.y);
}
half3 JourneySurfaceLight(half3 albedo,half3 normalWS,float3 positionWS)
{
    Light light=GetMainLight();
    half diffuse=saturate(dot(normalize(normalWS),light.direction));
    half3 color=albedo*(half3(.36,.40,.44)+light.color*diffuse*.72);
    float snow=step(.6,min(albedo.r,min(albedo.g,albedo.b)));
    float wind=JourneyNoise(float2(positionWS.x*.04+positionWS.z*.016,positionWS.z*.3));
    return color*(1-snow*(.025+.065*wind));
}
#endif
