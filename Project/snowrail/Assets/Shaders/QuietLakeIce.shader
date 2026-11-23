Shader "Snowrail/Quiet Lake Ice"
{
 Properties {
  _IceColor("Gray blue ice",Color)=(.54,.64,.68,1)
  _FrostColor("Embedded pale frost",Color)=(.72,.78,.79,1)
  _CloudScale("Cloud size in world units",Float)=24
  _DriftAmount("Wind frost coverage",Range(0,1))=0
  _DriftBearing("Wind frost bearing",Float)=25
  _DriftLength("Wind frost length",Float)=20
  _DriftWidth("Wind frost width",Float)=4
  _FrostAmount("Frost contrast",Range(0,1))=.45
 }
 SubShader {
  Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
  Pass {
   Tags {"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half4 _IceColor,_FrostColor;float _CloudScale,_FrostAmount,_DriftAmount,_DriftBearing,_DriftLength,_DriftWidth;
   CBUFFER_END
   struct A {float4 p:POSITION;float3 normal:NORMAL;};
   struct V {float4 clip:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;};
   V Vert(A a){V o;o.world=TransformObjectToWorld(a.p.xyz);o.clip=TransformWorldToHClip(o.world);o.normal=TransformObjectToWorldNormal(a.normal);return o;}
   float Hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
   float Noise(float2 p){float2 n=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(Hash(n),Hash(n+float2(1,0)),f.x),lerp(Hash(n+float2(0,1)),Hash(n+1),f.x),f.y);}
   half4 Frag(V i):SV_Target {
    float2 p=i.world.xz/max(1,_CloudScale);
    float cloud=Noise(p+float2(Noise(p*.7+19),Noise(p*.7+43))*.7);
    float frost=smoothstep(.30,.72,cloud)*_FrostAmount;
    half3 ice=lerp(_IceColor.rgb,_FrostColor.rgb,frost);
    // Broad cloudy ice, not repeated opaque snow decals or animated open water.
    ice*=.985+.03*Noise(p*3.7+7);
    // Stable wind-shaped frost embedded in the ice; no scrolling water or extra decals.
    float angle=radians(_DriftBearing);float2 along=float2(cos(angle),sin(angle)),across=float2(-along.y,along.x);
    float2 wind=float2(dot(i.world.xz,along)/max(1,_DriftLength),dot(i.world.xz,across)/max(.5,_DriftWidth));
    float driftNoise=Noise(wind+float2(0,Noise(wind*.31+43)*1.5));
    float drift=smoothstep(.38,.67,driftNoise)*_DriftAmount;
    ice=lerp(ice,_FrostColor.rgb,drift);
    // Incomplete fractures in the ice. Irregular cells in world space avoid tiled decals.
    float2 q=i.world.xz/14, cell=floor(q), local=frac(q);float nearest=10, second=10;
    for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++){
     float2 id=cell+float2(x,z);
     float2 site=float2(x,z)+.16+.68*float2(Hash(id+71),Hash(id+143));
     float d=length(site-local);
     if(d<nearest){second=nearest;nearest=d;}else second=min(second,d);
    }
    float edge=second-nearest, aa=max(.002,fwidth(edge));
    float seam=(1-smoothstep(.002,.005+aa,edge))*smoothstep(.54,.76,Noise(q*.47+31));
    ice=lerp(ice,_FrostColor.rgb,seam*.48);
    Light light=GetMainLight(TransformWorldToShadowCoord(i.world));
    half3 color=ice*(SampleSH(normalize(i.normal))*.55+light.color*(.22+.55*saturate(dot(normalize(i.normal),light.direction)))*light.shadowAttenuation);
    return half4(color,1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 }
}
