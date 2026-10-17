// =============================================================================
//  HexTreeBillboard.shader —— 沙盘装饰树用的「手绘面片」着色器
//
//  用途：把一张带 alpha 的树贴图贴在十字交叉的两块面片上，做成不会转动、
//        任何角度看都是同一棵树的手绘风装饰。
//
//  为什么不用 Standard / 光照材质：
//    饥荒那种手绘感靠的是「贴图本身的色块 + 描边」，被灯光再照一遍反而脏。
//    所以这里是 unlit：颜色 = 贴图 × 顶点色（顶点色给每棵树一点明暗差）。
// =============================================================================
Shader "Snowrail/TreeBillboard"
{
    Properties
    {
        [MainTexture] _MainTex ("树贴图", 2D) = "white" {}
        _Color ("整体染色", Color) = (1,1,1,1)
        _Cutoff ("Alpha 裁掉阈值", Range(0,1)) = 0.5
    }

    SubShader
    {
        Tags
        {
            "Queue" = "AlphaTest"
            "RenderType" = "TransparentCutout"
            "IgnoreProjector" = "True"
        }

        Cull Off        // 双面：从背后看不能是空洞
        Lighting Off
        ZWrite On

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _Cutoff;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                clip(tex.a - _Cutoff);          // 裁掉透明区，不留半透明边缘
                fixed3 rgb = tex.rgb * _Color.rgb * i.color.rgb;
                return fixed4(rgb, 1);
            }
            ENDCG
        }
    }

    Fallback Off
}
