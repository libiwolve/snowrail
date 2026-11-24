// =============================================================================
//  SandboxSpriteTint.shader —— 带「饱和度 / 亮度」的 UI 贴图 shader
//  用途：沙盘扇形油门的 4 张图（底座/指针/拉杆/握把），
//        让美术交付图的纯度能和状态 UI 对齐，不用改 PNG。
//
//  属性：
//    _Saturation  0 = 灰度，1 = 原图，>1 更艳
//    _Brightness  1 = 原图，<1 变暗，>1 变亮
//  仍然保留 Image.color 的乘法染色（顶点色 × _Color），所以握把的状态染色照常工作。
// =============================================================================
Shader "Snowrail/UI/SpriteTint"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Saturation ("Saturation", Range(0, 2)) = 1
        _Brightness ("Brightness", Range(0, 2)) = 1

        // UI 需要的（Mask / 裁剪）
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color  : COLOR;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv    : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _Saturation;
            float _Brightness;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;

                // 亮度（Rec.601）→ 在原色与灰度之间插值
                float lum = dot(c.rgb, float3(0.299, 0.587, 0.114));
                float3 rgb = lerp(lum.xxx, c.rgb, _Saturation) * _Brightness;

                return fixed4(saturate(rgb), c.a);
            }
            ENDCG
        }
    }
}
