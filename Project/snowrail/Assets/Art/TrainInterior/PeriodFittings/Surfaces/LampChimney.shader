Shader "Snowrail/Carriages/Lamp Chimney"
{
    Properties
    {
        _Glass("玻璃色与透光底色", Color) = (.53, .66, .75, .10)
        _Rim("掠射边缘色与不透明度", Color) = (.73, .80, .85, .44)
        _Roughness("反射粗糙度", Range(0,1)) = .18
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Chimney"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Glass, _Rim;
                half _Roughness;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
            };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half edge = pow(1.0h - saturate(dot(n, view)), 2.4h);
                half3 reflected = GlossyEnvironmentReflection(reflect(-view, n), input.positionWS, _Roughness, 1);
                // The wick is a separate emissive mesh inside this shell. Glass
                // reflects the surroundings without diffusing its own point light.
                half3 color = _Glass.rgb * (.15h + SampleSH(n)) + min(reflected, 2.0h) * .45h;
                color = lerp(color, _Rim.rgb + reflected * .15h, edge);
                return half4(MixFog(color, input.fog), lerp(_Glass.a, _Rim.a, edge));
            }
            ENDHLSL
        }
    }
}
