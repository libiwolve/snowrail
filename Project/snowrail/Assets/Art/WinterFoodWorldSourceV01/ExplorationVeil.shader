Shader "Snowrail/ExplorationVeil"
{
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Overlay" "RenderType"="Transparent"}
  Pass
  {
   Cull Off ZWrite Off ZTest Always
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma target 3.5
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   TEXTURE2D(_Known);
   float4 _Grid; // first local XZ, step XZ
   float4 _Size;
   float4 _Unknown;
   float4x4 _WorldToMap;
   TEXTURE2D(_Elevation); SAMPLER(sampler_Elevation);
   float4 _ElevGrid; // raster width/height and shared surface vertical interval
   struct Input { float4 positionOS:POSITION; };
   struct Output { float4 positionCS:SV_POSITION; };
   Output Vert(Input i){Output o;o.positionCS=float4(i.positionOS.xy,0.5,1);return o;}
   half4 Frag(Output i):SV_Target
   {
    float2 uv=i.positionCS.xy/_ScaledScreenParams.xy;
    float d=SampleSceneDepth(uv);
    #if !UNITY_REVERSED_Z
     d=lerp(UNITY_NEAR_CLIP_VALUE,1,d);
    #endif
    float3 p=mul(_WorldToMap,float4(ComputeWorldSpacePosition(uv,d,UNITY_MATRIX_I_VP),1)).xyz;
    #if UNITY_REVERSED_Z
     bool empty=d<0.000001;
    #else
     bool empty=d>0.999999;
    #endif
    if(empty){
     float3 a=mul(_WorldToMap,float4(ComputeWorldSpacePosition(uv,.5,UNITY_MATRIX_I_VP),1)).xyz;
     float3 ray=p-a;
     if(abs(ray.y)<.0001)discard;
     float3 top=a+ray*((_ElevGrid.w-a.y)/ray.y);
     float3 low=a+ray*((_ElevGrid.z-a.y)/ray.y);
     [unroll] for(int n=0;n<9;n++){
      float3 mid=(top+low)*.5;
      float2 tex=((mid.xz-_Grid.xy)/(_Grid.zw*2)+.5)/_ElevGrid.xy;
      float h=SAMPLE_TEXTURE2D_LOD(_Elevation,sampler_Elevation,tex,0).r;
      if(mid.y>h)top=mid;else low=mid;
     }
     p=(top+low)*.5;
    }
    float2 g=(p.xz-_Grid.xy)/_Grid.zw;
    int row=(int)floor(g.y+.5);
    float best=1e12;int2 cell=int2(0,0);
    [unroll] for(int dy=-1;dy<=1;dy++)
    {
     int y=row+dy;float offset=.5*(y&1);
     int x=(int)ceil(g.x-offset-.5);
     float2 diff=(g-float2(x+offset,y))*_Grid.zw;
     float dist=dot(diff,diff);
     if(dist<best){best=dist;cell=int2(x,y);}
    }
    if(any(cell<0)||any(cell>=int2(_Size.xy)))discard;
    if(LOAD_TEXTURE2D(_Known,cell).r>.5)discard;
    return half4(_Unknown.rgb*(.988+.012*frac(dot(float2(cell),float2(.137,.217)))),1);
   }
   ENDHLSL
  }
 }
}
