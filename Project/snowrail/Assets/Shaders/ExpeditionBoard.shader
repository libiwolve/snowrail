Shader "Snowrail/Expedition Winter Board"
{
 Properties {
  _BaseColor("Color",Color)=(1,1,1,1)
  _BaseMap("Texture",2D)="white"{}
  _FogTex("Known area",2D)="white"{}
  _Unknown("Unexplored slate",Color)=(.24,.32,.38,1)
  _MapRect("Map rect",Vector)=(0,0,1,1)
  _HasFog("Use knowledge",Float)=0
  _Piece("Hide unknown pieces",Float)=0
  _VertexColor("Vertex color",Float)=0
  _RevealPoint("Piece discovery point",Vector)=(0,0,0,0)
  _GridRect("Hex centres and spacing",Vector)=(0,0,1,1)
 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass {
   Tags {"LightMode"="UniversalForward"}
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   TEXTURE2D(_FogTex); SAMPLER(sampler_FogTex);
   CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor,_Unknown; float4 _MapRect,_RevealPoint,_GridRect; float _HasFog,_Piece,_VertexColor;
   CBUFFER_END
   struct A {float4 pos:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;half4 color:COLOR;};
   struct V {float4 pos:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;float2 uv:TEXCOORD2;half4 color:COLOR;};
   V Vert(A a) {V o;o.world=TransformObjectToWorld(a.pos.xyz);o.pos=TransformWorldToHClip(o.world);o.normal=TransformObjectToWorldNormal(a.normal);o.uv=a.uv;o.color=lerp(half4(1,1,1,1),a.color,_VertexColor);return o;}
   half4 Frag(V i):SV_Target {
    half4 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor*i.color;clip(base.a-.15);
    float2 samplePoint=_Piece>1.5?i.world.xz:_RevealPoint.xy;
    if(_Piece<.5){
     float row=round((i.world.z-_GridRect.y)/_GridRect.w),best=1e10;
     [unroll] for(int k=-1;k<=1;k++){
      float r=row+k,offset=fmod(abs(r),2)*.5*_GridRect.z;
      float col=round((i.world.x-_GridRect.x-offset)/_GridRect.z);
      float2 candidate=float2(_GridRect.x+offset+col*_GridRect.z,_GridRect.y+r*_GridRect.w);
      float2 delta=i.world.xz-candidate;float d=dot(delta,delta);
      if(d<best){best=d;samplePoint=candidate;}
     }
    }
    float2 uv=(samplePoint-_MapRect.xy)/_MapRect.zw;
    float known=lerp(1,SAMPLE_TEXTURE2D(_FogTex,sampler_FogTex,uv).r,_HasFog);
    if(_Piece>.5){clip(known-.45);known=1;}
    Light sun=GetMainLight();float3 n=normalize(i.normal);float light=.63+.25*saturate(dot(n,sun.direction));
    half3 color=base.rgb*light*lerp(half3(1,1,1),sun.color,.20);
    float edgeShade=.88+.12*saturate(n.y);
    return half4(lerp(_Unknown.rgb*edgeShade,color,smoothstep(.05,.95,known)),1);
   }
   ENDHLSL
  }
 }
}
