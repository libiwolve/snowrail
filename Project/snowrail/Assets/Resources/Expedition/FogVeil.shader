// 与沙盘「未知地区遮挡」同语言的战争迷雾：整块冷雾覆盖未探索区域，不画云团。
Shader "Snowrail/ExpeditionFogVeil"
{
    Properties
    {
        _FogTex ("Coverage (R)", 2D) = "white" {}
        _FogColor ("Fog Color", Color) = (0.58, 0.66, 0.72, 1)
        _Opacity ("Opacity", Range(0,1)) = 0.97
        _Softness ("Softness", Range(0.001,0.5)) = 0.18
        _MapRect ("MapRect (x, z, w, h)", Vector) = (0,0,1,1)
        _NoiseScale ("Noise Scale", Float) = 0.35
        _NoiseStrength ("Noise Strength", Range(0,0.5)) = 0.08
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+30" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FogTex); SAMPLER(sampler_FogTex);
            float4 _FogColor; float _Opacity; float _Softness;
            float4 _MapRect; float _NoiseScale; float _NoiseStrength;

            struct A { float4 vertex : POSITION; };
            struct V { float4 vertex : SV_POSITION; float3 world : TEXCOORD0; };

            V vert (A v)
            {
                V o;
                o.vertex = TransformObjectToHClip(v.vertex.xyz);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            half4 frag (V i) : SV_Target
            {
                float2 uv = (i.world.xz - _MapRect.xy) / max(_MapRect.zw, 0.001);
                float outside = (uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1) ? 1.0 : 0.0;
                float cov = SAMPLE_TEXTURE2D(_FogTex, sampler_FogTex, saturate(uv)).r;
                float reveal = smoothstep(0.10, 0.10 + _Softness, cov);
                float alpha = (1.0 - reveal) * _Opacity;

                float n = hash(floor(i.world.xz / max(_NoiseScale, 0.01)));
                alpha *= 1.0 - (n - 0.5) * _NoiseStrength;

                return half4(_FogColor.rgb, saturate(max(alpha, outside)));
            }
            ENDHLSL
        }
    }
}