Shader "Snowrail/Expedition/War Cloud Volume"
{
    Properties
    {
        _FogTex("揭雾覆盖度", 2D) = "black" {}
        _HeightTex("地表高度", 2D) = "black" {}
        [HideInInspector] _HasHeightTex("使用地表高度", Float) = 0
        _CloudTex("云面纹理", 2D) = "gray" {}
        _ErosionTex("消散噪声", 2D) = "gray" {}
        _MapRect("地图 XZ 范围", Vector) = (-12.73, -9.73, 25.46, 16.26)
        _FogColor("云顶颜色", Color) = (0.97, 0.98, 1, 1)
        _FogShadow("云底颜色", Color) = (0.68, 0.75, 0.84, 1)
        _FogOpacity("迷雾强度", Range(0, 1)) = 1
        _CloudTiling("云纹理平铺", Float) = 0.35
        _DriftSpeed("云雾漂移速度", Float) = 0.015
        _ErosionTiling("消散噪声平铺", Float) = 0.55
        _EdgeSoftness("消散边缘柔和", Range(0.01, 0.5)) = 0.14
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+30" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "CloudVolume"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FogTex);
            SAMPLER(sampler_FogTex);
            TEXTURE2D(_HeightTex);
            SAMPLER(sampler_HeightTex);
            TEXTURE2D(_CloudTex);
            SAMPLER(sampler_CloudTex);
            TEXTURE2D(_ErosionTex);
            SAMPLER(sampler_ErosionTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MapRect;
                float4 _FogColor;
                float4 _FogShadow;
                float _FogOpacity;
                float _HasHeightTex;
                float _CloudTiling;
                float _DriftSpeed;
                float _ErosionTiling;
                float _EdgeSoftness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // 云层高于地图：沿当前视线投到真实地表高度，再采样揭雾范围。
                float3 ray = input.positionWS - _WorldSpaceCameraPos;
                if (unity_OrthoParams.w > 0.5)
                    ray = -UNITY_MATRIX_V._m02_m12_m22;
                float down = max(0.05, -ray.y);
                float2 groundXZ = input.positionWS.xz + ray.xz * (input.positionWS.y / down);
                if (_HasHeightTex > 0.5)
                {
                    float2 heightUV = saturate((groundXZ - _MapRect.xy) / _MapRect.zw);
                    float groundY = SAMPLE_TEXTURE2D(_HeightTex, sampler_HeightTex, heightUV).r;
                    groundXZ = input.positionWS.xz + ray.xz * ((input.positionWS.y - groundY) / down);
                    heightUV = saturate((groundXZ - _MapRect.xy) / _MapRect.zw);
                    groundY = SAMPLE_TEXTURE2D(_HeightTex, sampler_HeightTex, heightUV).r;
                    groundXZ = input.positionWS.xz + ray.xz * ((input.positionWS.y - groundY) / down);
                }
                float2 fogUV = (groundXZ - _MapRect.xy) / _MapRect.zw;
                float coverage = SAMPLE_TEXTURE2D(_FogTex, sampler_FogTex, fogUV).r;

                // 云面纹理：世界 XZ 平铺 + 缓慢漂移，云层有纸墨絮状质感，不是纯色块。
                float2 cloudUV = groundXZ * _CloudTiling + _Time.y * _DriftSpeed * float2(0.42, 0.19);
                float cloud = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, cloudUV).r;

                // 消散：用絮状噪声把覆盖度边缘揉碎；雾边界随覆盖度缓动 + 噪声漂移一起变化。
                float2 erosionUV = groundXZ * _ErosionTiling + _Time.y * _DriftSpeed * 0.6;
                float erosion = SAMPLE_TEXTURE2D(_ErosionTex, sampler_ErosionTex, erosionUV).r;
                float noisyCoverage = coverage + (erosion - 0.5) * _EdgeSoftness;
                float revealed = smoothstep(0.10, 0.10 + _EdgeSoftness, noisyCoverage);

                // 噪声只塑造揭雾边缘，完全揭开的地面不会残留薄雾。
                float visible = (1.0 - revealed) * _FogOpacity;
                clip(visible - 0.003);

                float3 normalWS = normalize(input.normalWS);
                float key = saturate(dot(normalWS, normalize(float3(-0.35, 0.85, 0.42))));
                float up = saturate(normalWS.y * 0.5 + 0.5);
                float shade = saturate(0.22 + key * 0.62 + up * 0.16);
                // 云纹理给明暗加絮状起伏：亮处更亮、凹处偏灰蓝。
                float grain = lerp(0.82, 1.12, cloud);
                float3 color = lerp(_FogShadow.rgb, _FogColor.rgb, saturate(shade * grain));
                float3 viewDir = normalize(_WorldSpaceCameraPos - input.positionWS);
                float rim = pow(1.0 - saturate(dot(normalWS, viewDir)), 3.0);
                color += rim * 0.035;
                return half4(color, visible);
            }
            ENDHLSL
        }
    }
}
