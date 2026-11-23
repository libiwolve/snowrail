Shader "Snowrail/ParchmentPost"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ParchmentPost"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            // ★ 必须先引 URP 的 Core.hlsl：TEXTURE2D_X / SAMPLE_TEXTURE2D_X 是在它里面定义的
            //   （ShaderLibrary/Core.hlsl:44），Blit.hlsl 自己只"用"不"定义"，单独 include 会报
            //   unrecognized identifier 'TEXTURE2D_X'。
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half _Bands;
            half _InkAmount;
            half _InkThreshold;
            half _PaperAmount;
            half _Vignette;
            half4 _WarmColor;

            half3 PaletteLUT(half l)
            {
                // 这条色板现在只负责「12% 的色温统一」，不再替换颜色。
                // 墨 → 深针叶 → 林地橄榄 → 雪影 → 雪 → 纸亮
                half3 c0 = half3(0.11, 0.09, 0.08);
                half3 c1 = half3(0.15, 0.25, 0.21);
                half3 c2 = half3(0.36, 0.45, 0.34);
                half3 c3 = half3(0.68, 0.71, 0.64);
                half3 c4 = half3(0.90, 0.88, 0.77);
                half3 c5 = half3(0.97, 0.92, 0.79);

                half t = saturate(l) * 5.0;
                if (t < 1.0) return lerp(c0, c1, t);
                if (t < 2.0) return lerp(c1, c2, t - 1.0);
                if (t < 3.0) return lerp(c2, c3, t - 2.0);
                if (t < 4.0) return lerp(c3, c4, t - 3.0);
                return lerp(c4, c5, t - 4.0);
            }

            half Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                half a = Hash21(i);
                half b = Hash21(i + float2(1.0, 0.0));
                half c = Hash21(i + float2(0.0, 1.0));
                half d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half LumAt(float2 uv)
            {
                half3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                return dot(c, half3(0.299, 0.587, 0.114));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half3 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                half lum = dot(col, half3(0.299, 0.587, 0.114));

                // 1) 只压亮度阶，不换颜色 —— 色相/饱和度 100% 由材质自己决定。
                //    这样以后加湖水（蓝）、灯火（暖橙）、极光（青紫）都不会撞调色板的墙，
                //    出来永远是「原色 × N 档平涂」而不是「被查表替换成某格」。
                half ql = floor(lum * _Bands + 0.5) / max(_Bands, 1.0);
                half ratio = ql / max(lum, 1e-3);
                ratio = clamp(ratio, 0.35, 2.20);
                half3 base = saturate(col * ratio);

                // 2) 发光体豁免：亮到接近自发光的东西不压阶（火光/车灯/极光才亮得起来）
                half emissive = saturate((lum - 0.88) / 0.12);
                base = lerp(base, col, emissive);

                // 2.5) 极轻的纸调统一（12%）：只把整幅画的色温往纸/针叶那一档拉一点点。
                //      不想统一就改成 0.0；它不会替换颜色，只是混一点点。
                half3 paperTone = PaletteLUT(ql);
                base = lerp(base, base * 0.70 + paperTone * 0.30, 0.12);

                // 3) 墨线（邻域亮度差）
                // SRP 里的 Texture2D 不会自动带 _TexelSize（那是 UnityCG 的旧机制），
                // 用屏幕参数反算一个像素的 uv 步长即可（我们是全分辨率 blit，一比一）。
                float2 ts = 1.0 / _ScreenParams.xy;
                half lx0 = LumAt(uv - float2(ts.x, 0.0));
                half lx1 = LumAt(uv + float2(ts.x, 0.0));
                half ly0 = LumAt(uv - float2(0.0, ts.y));
                half ly1 = LumAt(uv + float2(0.0, ts.y));
                half grad = abs(lx1 - lx0) + abs(ly1 - ly0);
                half edge = saturate((grad - _InkThreshold) / 0.25);
                edge = saturate(edge * 1.4);
                base = lerp(base, half3(0.10, 0.08, 0.07), edge * _InkAmount);

                // 4) 纸纤维（只在亮部显现）
                half fib = Noise(uv * 260.0) * 0.55 + Noise(uv * 70.0) * 0.45;
                half bright = saturate((lum - 0.55) / 0.45);
                base *= 1.0 + (fib - 0.5) * 0.30 * _PaperAmount * bright;

                // 5) 暖纸偏色 + 暗角
                base = lerp(base, base * _WarmColor * 1.06, 0.25);

                float2 d = uv - 0.5;
                half r = length(d * 1.9);
                half v = saturate(1.0 - _Vignette * pow(saturate((r - 0.42) / 1.1), 1.35));
                base *= v;

                return half4(saturate(base), 1.0);
            }
            ENDHLSL
        }
    }
}
