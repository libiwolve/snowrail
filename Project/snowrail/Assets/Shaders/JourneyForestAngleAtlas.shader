Shader "Snowrail/Journey Forest Angle Atlas"
{
 Properties { _Views("Tree views",2DArray)=""{} _Depths("Tree surface depths",2DArray)=""{} _Normals("Tree normals",2DArray)=""{} _Relight("Scene lighting",Float)=0 _Cutoff("Silhouette cutoff",Range(.15,.7))=.4 _PaletteDepths("Per biome geometry depths",Float)=0 _TreeTintEnabled("Fixed per tree tint",Float)=0 _ForestLodNearWeight("Forest near coverage",Range(0,1))=0 }
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout"}
 Pass { Cull Off
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "JourneyLighting.hlsl"
 TEXTURE2D_ARRAY(_Views); SAMPLER(sampler_Views); TEXTURE2D_ARRAY(_Depths); SAMPLER(sampler_Depths);
 TEXTURE2D_ARRAY(_Normals); SAMPLER(sampler_Normals);
 float _Cutoff,_PaletteDepths,_TreeTintEnabled,_ForestLodNearWeight,_Relight;
 struct A{float4 pos:POSITION;float2 uv:TEXCOORD0;float2 size:TEXCOORD1;float2 ground:TEXCOORD2;float2 jitter:TEXCOORD3;half4 color:COLOR;};
 struct V{float4 cs:SV_POSITION;float2 uv:TEXCOORD0;float4 slices:TEXCOORD1;float4 weights:TEXCOORD2;float3 plane:TEXCOORD3;float3 rayHeight:TEXCOORD4;float3 tint:TEXCOORD5;};
 V Vert(A a){
    V o=(V)0;
    o.tint=1;
    if(_TreeTintEnabled>.5)o.tint=(1+a.jitter.x)*float3(1+a.jitter.y,1,1-a.jitter.y);
    // The ground fans belong to the previous representation. Collapsing them costs no fragments.
    if(a.ground.x>.5){o.cs=float4(0,0,0,1);return o;}
    float h=a.size.y;float3 center=TransformObjectToWorld(a.pos.xyz)+float3(0,.5*h,0);
    float3 eye=normalize(lerp(_WorldSpaceCameraPos-center,UNITY_MATRIX_V[2].xyz,unity_OrthoParams.w));
    float2 xz=eye.xz;float2 horizontal=dot(xz,xz)>1e-7?normalize(xz):float2(UNITY_MATRIX_V[0].z,-UNITY_MATRIX_V[0].x);
    float3 right=float3(-horizontal.y,0,horizontal.x);float3 up=normalize(cross(-eye,right));
    o.plane=center+(right*(a.uv.x-.5)+up*(a.uv.y-.5))*h*1.30;
    o.rayHeight=eye*h*1.30;o.cs=TransformWorldToHClip(o.plane);o.uv=a.uv;
    float pitch=clamp(asin(clamp(eye.y,-1,1))*3.819719,0,6);
    float yaw=frac(atan2(horizontal.x,-horizontal.y)*.1591549431+1)*8;
    float p=floor(pitch),q=min(6.,p+1),i=floor(yaw),j=fmod(i+1,8.);
    float offset=round(a.color.g*255)*56+round(255-a.color.b*255)*168;
    o.slices=offset+float4(p*8+i,p*8+j,q*8+i,q*8+j);
    float f=frac(yaw),g=frac(pitch);o.weights=float4((1-f)*(1-g),f*(1-g),(1-f)*g,f*g);
    return o;
 }
 struct O{half4 color:SV_Target;float depth:SV_Depth;};
 O Frag(V i){
    float coverage=frac(52.9829189*frac(dot(floor(i.cs.xy),float2(.06711056,.00583715))));
    clip(coverage-_ForestLodNearWeight);
    float4 col=0;float depth=0;float3 normal=0;
    [unroll] for(int k=0;k<4;k++){col+=i.weights[k]*SAMPLE_TEXTURE2D_ARRAY(_Views,sampler_Views,i.uv,i.slices[k]);float ds=_PaletteDepths>.5?i.slices[k]:fmod(i.slices[k],168.);depth+=i.weights[k]*SAMPLE_TEXTURE2D_ARRAY(_Depths,sampler_Depths,i.uv,ds).r;if(_Relight>.5)normal+=i.weights[k]*SAMPLE_TEXTURE2D_ARRAY(_Normals,sampler_Normals,i.uv,i.slices[k]).rgb;}
    clip(col.a-_Cutoff);
    float3 surfaceWS=i.plane+i.rayHeight*(depth/col.a-.5);
    float4 cs=TransformWorldToHClip(surfaceWS);O o;o.depth=cs.z/cs.w;
    #if !UNITY_REVERSED_Z
    o.depth=(o.depth-UNITY_NEAR_CLIP_VALUE)/(1.0-UNITY_NEAR_CLIP_VALUE);
    #endif
    float haze=smoothstep(140,1000,length(_WorldSpaceCameraPos-surfaceWS))*.78*(1-unity_OrthoParams.w);
    half3 color=col.rgb/col.a;
    if(_Relight>.5)color=JourneySurfaceLight(color,TransformObjectToWorldNormal(normal/col.a*2-1),surfaceWS);
    o.color=half4(lerp(color*i.tint,half3(.67,.75,.80),haze),1);return o;
 }
 ENDHLSL
 } }
}


