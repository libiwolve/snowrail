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
                // 墨 → 深针叶 → 冷灰 → 雪影 → 雪 → 纸亮
                half3 c0 = half3(0.11, 0.09, 0.08);
                half3 c1 = half3(0.13, 0.24, 0.27);
                half3 c2 = half3(0.33, 0.46, 0.47);
                half3 c3 = half3(0.66, 0.71, 0.68);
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

                // 1) 亮度量化成 N 档色块
                half ql = floor(lum * _Bands + 0.5) / max(_Bands, 1.0);
                half3 base = PaletteLUT(ql);

                // 2) 保留一点原色相（雪仍偏冷、针叶仍偏青）
                half mx = max(col.r, max(col.g, col.b));
                half mn = min(col.r, min(col.g, col.b));
                half sat = (mx - mn) / max(mx, 1e-4);
                half hk = saturate(sat * 1.6) * 0.45;
                half3 orig = col / max(mx, 1e-4);
                half3 tinted = base * (0.55 + 0.45 * orig);
                base = lerp(base, tinted, hk);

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
