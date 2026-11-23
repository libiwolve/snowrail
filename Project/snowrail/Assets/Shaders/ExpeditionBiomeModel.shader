Shader "Snowrail/ExpeditionBiomeModel"
{
    Properties
    {
        _BaseColor ("基础色", Color) = (1,1,1,1)
        _MainTex ("贴图（可留白）", 2D) = "white" {}
        _TextureSaturation ("贴图饱和度", Range(0,1)) = 0.35
        _ColdTint ("苔色冷调（不染白雪）", Color) = (0.72,0.89,1,1)
        _Cull ("Cull", Float) = 2
        _AmbientBoost ("环境光倍率", Range(0,2)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            ZWrite On
            Blend Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _MainTex_ST;
                float _Cull;
                float _AmbientBoost;
                float _TextureSaturation;
                float4 _ColdTint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float4 color      : COLOR;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS   = TransformObjectToWorldNormal(v.normalOS);
                o.uv         = TRANSFORM_TEX(v.uv, _MainTex);
                o.color      = v.color;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half3 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                // Texture detail remains; chromatic moss is cooled without tinting white snow.
                half chroma = max(tex.r, max(tex.g, tex.b)) - min(tex.r, min(tex.g, tex.b));
                half mask = smoothstep(0.015h, 0.16h, chroma);
                half gray = dot(tex, half3(0.2126h, 0.7152h, 0.0722h));
                tex = lerp(gray.xxx, tex, _TextureSaturation);
                half3 albedo = _BaseColor.rgb * tex * lerp(half3(1,1,1), _ColdTint.rgb, mask);

                half3 n = normalize(i.normalWS);
                Light mainLight = GetMainLight();
                half ndl = saturate(dot(n, mainLight.direction));
                half3 ambient = SampleSH(n) * _AmbientBoost;
                half3 col = albedo * (mainLight.color * ndl + ambient);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
        // The depth prepass must include miniature terrain and vegetation so
        // the shared atmosphere follows their silhouettes instead of the table.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            Cull [_Cull]
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _MainTex_ST;
                float _Cull;
                float _AmbientBoost;
                float _TextureSaturation;
                float4 _ColdTint;
            CBUFFER_END
            float4 DepthVert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma vertex NormalVert
            #pragma fragment NormalFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _MainTex_ST;
                float _Cull;
                float _AmbientBoost;
                float _TextureSaturation;
                float4 _ColdTint;
            CBUFFER_END
            struct NormalInput { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct NormalOutput { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            NormalOutput NormalVert(NormalInput i) {
                NormalOutput o; o.positionCS=TransformObjectToHClip(i.positionOS.xyz);
                o.normalWS=TransformObjectToWorldNormal(i.normalOS);return o;
            }
            half4 NormalFrag(NormalOutput i) : SV_Target {
                float3 n=normalize(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                n=PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5));
                #endif
                return half4(n,0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
