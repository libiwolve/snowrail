// 雪国列车 —— 渐变天空盒（三段色 + 太阳光晕）
// 不用贴图：颜色全在材质参数里，能在 Inspector 里直接拖，跟着相机实时变。
// 用法：Assets/Settings/SandboxSetDriver 上的「⑧ 天空：渐变天空盒」按钮会自动建材质并挂到 RenderSettings.skybox。
Shader "Snowrail/SkyGradient"
{
    Properties
    {
        _Zenith ("天顶色", Color) = (0.145, 0.245, 0.400, 1)
        _Horizon ("地平线色", Color) = (0.620, 0.660, 0.700, 1)
        _Ground ("地面色（地平线以下）", Color) = (0.185, 0.190, 0.210, 1)
        _GlowColor ("太阳光晕色", Color) = (1.000, 0.920, 0.800, 1)
        _GlowPower ("光晕收紧（越大越小）", Range(1, 64)) = 10
        _GlowStrength ("光晕强度", Range(0, 3)) = 0.55
        _HorizonSoft ("地平线过渡（越大越硬）", Range(0.2, 3)) = 0.9
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            fixed4 _Zenith;
            fixed4 _Horizon;
            fixed4 _Ground;
            fixed4 _GlowColor;
            float _GlowPower;
            float _GlowStrength;
            float _HorizonSoft;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = d.y;

                // 地平线以上：地平线色 → 天顶色；以下：地平线色 → 地面色。
                // 指数压一下，让过渡集中在地平线附近（真实天空就是这样，天顶大片是纯色）。
                fixed3 col;
                if (up >= 0)
                {
                    col = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(up), _HorizonSoft));
                }
                else
                {
                    col = lerp(_Horizon.rgb, _Ground.rgb, pow(saturate(-up), 0.45));
                }

                // 太阳方向的光晕：_WorldSpaceLightPos0 指向光源，方向光时就是太阳方位。
                float3 sunDir = normalize(_WorldSpaceLightPos0.xyz);
                float glow = pow(saturate(dot(d, sunDir)), _GlowPower) * _GlowStrength;
                col += _GlowColor.rgb * glow;

                return fixed4(col, 1);
            }
            ENDCG
        }
    }

    Fallback Off
}
