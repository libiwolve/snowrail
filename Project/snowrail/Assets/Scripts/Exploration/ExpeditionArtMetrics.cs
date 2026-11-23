// =============================================================================
//  ExpeditionArtMetrics.cs —— 美术资产的「实际墨迹尺寸表」（纯数据，不引用 UnityEngine）
//  归属：Scripts/Exploration/
//
//  为什么需要这张表（2026-10-26 第四轮：按现用美术重排约束）：
//    以前摆放只看**画布**宽高比（AspectOf），但画布里有大块透明留白，墨迹并不占满：
//      · Pine_A  画布 512×768，墨迹只有 310 宽（60%）——按画布算间距，树与树之间空一大截；
//      · ForestClump_A 画布 1024×768，墨迹只有 658 宽（64%）——按画布算，树丛之间缝隙过大；
//      · Prop_Cabin 墨迹底边离画布底 9%，Prop_Mountain_C 离 23%——按画布底对齐，
//        小屋/山体会**浮在地面上方**一截（视觉最刺眼的「贴上去」感）。
//    这张表把每个资产的「墨迹包围盒」量出来，摆放/占位/接地都按墨迹算，而不是按画布。
//
//  数值口径（对 PNG 的 alpha 做 >0.35 阈值后的墨迹包围盒，单位都除以 quad 高）：
//    CanvasAspect      画布宽 / 画布高          → quad 宽度 = quad 高 × CanvasAspect
//    InkWidthPerHeight 墨迹宽 / quad 高          → 墨迹占位宽 = quad 高 × InkWidthPerHeight
//    InkHeight         墨迹高 / quad 高          → 墨迹高 = quad 高 × InkHeight
//    GroundPad         墨迹底到画布底 / quad 高  → 摆放时精灵沿「北」下移，墨迹底才踩地
//    CenterOffsetX     墨迹中心 - 画布中心 / 画布宽
//    Contact           底缘 4% 带内的墨迹宽 / 画布宽 → ≥0.35 说明原图自带落地投影
//
//  ★ 换美术资产后必须重量一遍再改这张表；编辑器菜单
//    「Tools/Snowrail/探险/核对美术尺寸表」会直接量场景里绑定的贴图并报差异。
//    测量脚本：工具/美术迭代/pcg_check/measure_art.py
// =============================================================================

namespace Snowrail.Exploration
{
    /// <summary>一张贴图的墨迹尺寸（全部是相对 quad 高的比例，换分辨率不影响）。</summary>
    public struct ExpeditionArtInfo
    {
        public float CanvasAspect;
        public float InkWidthPerHeight;
        public float InkHeight;
        public float GroundPad;
        public float CenterOffsetX;
        public float Contact;

        public ExpeditionArtInfo(float canvasAspect, float inkWidthPerHeight, float inkHeight,
                                 float groundPad, float centerOffsetX, float contact)
        {
            CanvasAspect = canvasAspect;
            InkWidthPerHeight = inkWidthPerHeight;
            InkHeight = inkHeight;
            GroundPad = groundPad;
            CenterOffsetX = centerOffsetX;
            Contact = contact;
        }

        /// <summary>原图已经画了落地投影 ⇒ 不要再叠一张程序阴影（会一深一浅两团）。</summary>
        public bool BakedShadow { get { return Contact >= 0.35f; } }

        /// <summary>墨迹占位半宽（树冠 / 石头 / 屋子的实际可见宽度）。</summary>
        public float FootprintHalfWidth(float quadHeight)
        {
            return quadHeight * InkWidthPerHeight * 0.5f;
        }

        /// <summary>墨迹高度（可见高度，不是画布高度）。</summary>
        public float InkWorldHeight(float quadHeight)
        {
            return quadHeight * InkHeight;
        }

        /// <summary>让墨迹底踩在地面锚点上时，精灵要沿「北」方向退多少（负值）。</summary>
        public float GroundShift(float quadHeight)
        {
            return -GroundPad * quadHeight;
        }

        /// <summary>让墨迹水平中心对齐锚点时，精灵要左右挪多少。</summary>
        public float CenterShift(float quadHeight)
        {
            return -CenterOffsetX * quadHeight * CanvasAspect;
        }
    }

    /// <summary>当前 Terrain_D 套图的墨迹尺寸表。</summary>
    public static class ExpeditionArtMetrics
    {
        public const int PoiCount = 11;     // Camp / Tower / Ruins / Chapel / Depot / Beacon / event-specific landmarks
        public const int MountainCount = 3; // A / B / C
        public const int DriftCount = 3;    // A / B / C

        private static readonly ExpeditionArtInfo Generic =
            new ExpeditionArtInfo(1f, 1f, 1f, 0f, 0f, 0f);

        // ------------------------------------------------------------------
        //  单棵树 / 树丛 / 岩石 / 小屋（ExpeditionPropKind）
        // ------------------------------------------------------------------
        public static ExpeditionArtInfo Prop(ExpeditionPropKind kind)
        {
            switch (kind)
            {
                // 512×768；墨迹 310×733，瘦高、没有自带投影（A/E 是「林缘孤树」的剪影）
                case ExpeditionPropKind.PineA:
                    return new ExpeditionArtInfo(0.6667f, 0.4036f, 0.9544f, 0.0039f, 0.0098f, 0.0469f);
                // 512×768；墨迹满画布，标准冷杉
                case ExpeditionPropKind.PineB:
                    return new ExpeditionArtInfo(0.6667f, 0.6667f, 1.0000f, 0.0000f, 0.0000f, 0.1055f);
                // 512×768；墨迹 512×764，底缘整条是压雪+投影（Contact=1.0）
                case ExpeditionPropKind.PineC:
                    return new ExpeditionArtInfo(0.6667f, 0.6667f, 0.9948f, 0.0052f, 0.0000f, 1.0000f);
                // 840×920 三棵一组（旧图，仅作整片树丛缺失时的兜底）
                case ExpeditionPropKind.PineCluster:
                    return new ExpeditionArtInfo(0.9130f, 0.8522f, 0.7293f, 0.0000f, -0.0310f, 0.8286f);
                // 440×340；墨迹 311×268，底边留 9% 空白 → 必须下移才不会浮
                case ExpeditionPropKind.Rock:
                    return new ExpeditionArtInfo(1.2941f, 0.9147f, 0.7882f, 0.0912f, -0.0011f, 0.1636f);
                // 600×520；墨迹 417×337，底边留 9% → 小屋以前是浮着的
                case ExpeditionPropKind.Cabin:
                    return new ExpeditionArtInfo(1.1538f, 0.8019f, 0.6481f, 0.0923f, 0.0075f, 0.0183f);
                // 640×884；墨迹 543×803，宽冠、自带雪地投影（Contact=0.58）
                case ExpeditionPropKind.PineD:
                    return new ExpeditionArtInfo(0.7240f, 0.6143f, 0.9084f, 0.0023f, 0.0008f, 0.5797f);
                // 640×884；墨迹 357×843，细长孤树
                case ExpeditionPropKind.PineE:
                    return new ExpeditionArtInfo(0.7240f, 0.4038f, 0.9536f, 0.0045f, -0.0102f, 0.0437f);
                // 640×559；墨迹满画布，水彩大石、自带投影
                case ExpeditionPropKind.RockB:
                    return new ExpeditionArtInfo(1.1449f, 1.1449f, 1.0000f, 0.0000f, 0.0000f, 0.5406f);
                // 1024×768；三棵稀疏树，墨迹只有 658 宽 → 实际很窄，适合林缘
                case ExpeditionPropKind.ClumpA:
                    return new ExpeditionArtInfo(1.3333f, 0.8568f, 0.9271f, 0.0039f, -0.0010f, 0.4609f);
                // 1024×768；密林一排 ~8 棵，墨迹 848 宽 → 林心用这张
                case ExpeditionPropKind.ClumpB:
                    return new ExpeditionArtInfo(1.3333f, 1.1042f, 0.9310f, 0.0039f, -0.0020f, 0.8242f);
                // ClumpA 的镜像
                case ExpeditionPropKind.ClumpC:
                    return new ExpeditionArtInfo(1.3333f, 0.8568f, 0.9271f, 0.0039f, 0.0010f, 0.4609f);
                default:
                    return Generic;
            }
        }

        /// <summary>POI 地标（512×512 方形画布；Camp/Depot 的墨迹只有 60% 高、底边留 19%）。</summary>
        public static ExpeditionArtInfo Poi(int kind)
        {
            switch (kind)
            {
                case ExpeditionPoiKinds.Camp:      // 帐篷 + 篝火
                    return new ExpeditionArtInfo(1.0000f, 0.8906f, 0.6074f, 0.1934f, 0.0000f, 0.3887f);
                case ExpeditionPoiKinds.Tower:     // 木塔
                    return new ExpeditionArtInfo(1.0000f, 0.8828f, 0.9043f, 0.0566f, -0.0332f, 0.2168f);
                case ExpeditionPoiKinds.Ruins:     // 石拱废墟
                    return new ExpeditionArtInfo(1.0000f, 0.9375f, 0.9062f, 0.0430f, 0.0000f, 0.3125f);
                case ExpeditionPoiKinds.Chapel:    // 雪顶教堂
                    return new ExpeditionArtInfo(1.0000f, 0.8184f, 0.9336f, 0.0312f, 0.0107f, 0.3984f);
                case ExpeditionPoiKinds.Depot:     // 油罐补给站
                    return new ExpeditionArtInfo(1.0000f, 0.8926f, 0.6133f, 0.1914f, 0.0010f, 0.3594f);
                case ExpeditionPoiKinds.HotSpringCamp:
                    return new ExpeditionArtInfo(1.2000f, 1.1000f, 0.8200f, 0.0200f, 0.0000f, 0.3000f);
                case ExpeditionPoiKinds.AbandonedRailcar:
                    return new ExpeditionArtInfo(0.3084f / 1.4f, 0.3084f / 1.4f,
                        1.1558f / 1.4f, 0f, 0f, 0.58f);
                case ExpeditionPoiKinds.AvalancheDeposit:
                    return new ExpeditionArtInfo(1f, 0.843f, 0.686f, 0f, 0f, 0.3f);
                case ExpeditionPoiKinds.IceCave:
                    return new ExpeditionArtInfo(1f, 0.93f, 0.629f, 0f, 0f, 0.3f);
                case ExpeditionPoiKinds.BunkerEntrance:
                    return new ExpeditionArtInfo(1f, 0.964f, 0.7f, 0f, 0f, 0.3f);
                default:                            // Beacon 灯塔（瘦高）
                    return new ExpeditionArtInfo(1.0000f, 0.3711f, 0.9609f, 0.0195f, 0.0000f, 0.1172f);
            }
        }

        /// <summary>山体贴图（1000×640；C 是横向矮山脊，墨迹只占画布 44% 高、底边留 23%）。</summary>
        public static ExpeditionArtInfo Mountain(int index)
        {
            switch (((index % MountainCount) + MountainCount) % MountainCount)
            {
                case 0:   // 单峰
                    return new ExpeditionArtInfo(1.5625f, 1.3438f, 0.8000f, 0.1000f, 0.0000f, 0.4450f);
                case 1:   // 双峰 + 林脚
                    return new ExpeditionArtInfo(1.5625f, 1.2766f, 0.8109f, 0.0938f, -0.0005f, 0.3940f);
                default:  // 横向雪脊
                    return new ExpeditionArtInfo(1.5625f, 1.3844f, 0.4437f, 0.2313f, 0.0010f, 0.4350f);
            }
        }

        /// <summary>湖泊（1000×640；墨迹 828×447，底边留 14%）。</summary>
        public static ExpeditionArtInfo Lake()
        {
            return new ExpeditionArtInfo(1.5625f, 1.2937f, 0.6984f, 0.1422f, 0.0020f, 0.2310f);
        }

        /// <summary>小雪坡 / 雪痕（360×200；底边都留 11–20%，不接地就会像浮在雪上的白团）。</summary>
        public static ExpeditionArtInfo Drift(int index)
        {
            switch (((index % DriftCount) + DriftCount) % DriftCount)
            {
                case 0:   // 淡淡的山脊线（适合开阔雪原）
                    return new ExpeditionArtInfo(1.8000f, 1.2700f, 0.5500f, 0.2000f, 0.0000f, 0.0028f);
                case 1:   // 雪堆 / 石块（适合林缘、山脚）
                    return new ExpeditionArtInfo(1.8000f, 1.4350f, 0.5400f, 0.1850f, 0.0042f, 0.1000f);
                default:  // 云朵状白团：不做地面雪堆
                    return new ExpeditionArtInfo(1.8000f, 1.1650f, 0.7050f, 0.1100f, 0.0014f, 0.1028f);
            }
        }

        /// <summary>
        /// C 的剪影是一团白色云朵（没有地面接触线），当雪堆摆在雪原上会变成「飘着的云」，
        /// 2026-10-26 起不再参与雪堆轮换。
        /// </summary>
        public static bool IsDriftUsable(int index)
        {
            return ((index % DriftCount) + DriftCount) % DriftCount != 2;
        }
    }
}
