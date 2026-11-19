#ifndef SNOWRAIL_JOURNEY_LIGHTING
#define SNOWRAIL_JOURNEY_LIGHTING
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
// Sandbox supplies its changing environment; other scenes retain their authored fill.
half4 _JourneyAmbient;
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
    half3 ambient=lerp(half3(.36,.40,.44),_JourneyAmbient.rgb,saturate(_JourneyAmbient.a));
    half3 color=albedo*(ambient+light.color*diffuse*.72);
    #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
    uint count=GetAdditionalLightsCount();
    for(uint index=0;index<count;index++){
        Light local=GetAdditionalLight(index,positionWS,half4(1,1,1,1));
        color+=albedo*local.color*saturate(dot(normalize(normalWS),local.direction))*local.distanceAttenuation*local.shadowAttenuation;
    }
    #endif
    float snow=step(.6,min(albedo.r,min(albedo.g,albedo.b)));
    float wind=JourneyNoise(float2(positionWS.x*.04+positionWS.z*.016,positionWS.z*.3));
    return color*(1-snow*(.025+.065*wind));
}
#endif
