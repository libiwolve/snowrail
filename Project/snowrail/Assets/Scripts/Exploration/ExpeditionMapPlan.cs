// =============================================================================
//  ExpeditionMapPlan.cs —— 一次生成的全部结果 + 报告（纯数据，供校验器/编辑器用）
//  归属：Scripts/Exploration/
//
//  ★ 这里不引用 UnityEngine：规划器 ExpeditionMapPlanner 只产出数据，
//    表现层（ExpeditionPCGGenerator）负责把它变成 GameObject / 贴图。
// =============================================================================
using System;
using System.Collections.Generic;
using System.Text;

namespace Snowrail.Exploration
{
    /// <summary>一条规则违规。RuleId 对应 Docs/探险地形生成规则.md 的编号。</summary>
    public sealed class ExpeditionRuleViolation
    {
        public string RuleId;
        public string Message;
        /// <summary>true = 硬约束（必须重试）；false = 软约束（只扣分）。</summary>
        public bool Hard;

        public ExpeditionRuleViolation(string ruleId, string message, bool hard = true)
        {
            RuleId = ruleId;
            Message = message;
            Hard = hard;
        }

        public override string ToString() => "[" + RuleId + "] " + Message + (Hard ? "" : "（软）");
    }

    public enum ExpeditionFeatureKind
    {
        None = 0,
        Mountain = 1,
        Lake = 2,
    }

    /// <summary>一块山体/湖泊（椭圆 + 旋转，视觉与规则都用它）。</summary>
    public struct ExpeditionFeatureSpec
    {
        public ExpeditionFeatureKind Kind;
        public float X;
        public float Z;
        public float RadiusX;
        public float RadiusZ;
        /// <summary>弧度；0 = 长轴沿 X。</summary>
        public float Rotation;

        // ---- 表现层摆放（2026-10-26：由规则层算好，生成器不再自己推）----
        /// <summary>用哪张贴图：山 0..2 = A/B/C；湖固定 0。</summary>
        public byte SpriteIndex;
        /// <summary>精灵 quad 高（含透明留白）。墨迹高 = QuadHeight × InkHeight。</summary>
        public float QuadHeight;
        /// <summary>精灵 quad 底边的本地 z（已经按墨迹底做过接地修正）。</summary>
        public float BaseZ;
        /// <summary>精灵水平中心（已经做过墨迹中心修正）。</summary>
        public float BaseX;
    }

    /// <summary>雪痕/雪堆（小地形）：只抬高高度场 + 烘焙时画轮廓，不参与规则阻挡。</summary>
    public struct ExpeditionDriftSpec
    {
        public float X;
        public float Z;
        public float RadiusX;
        public float RadiusZ;
        public float Rotation;
        /// <summary>高度场抬升（不是精灵高度）。</summary>
        public float Height;

        // ---- 表现层摆放 ----
        /// <summary>用哪张贴图：0..2 = TinySlope A/B/C（C 是云朵剪影，默认不用）。</summary>
        public byte SpriteIndex;
        public float QuadHeight;
        public float BaseX;
        public float BaseZ;
    }

    /// <summary>一张生成好的地图：节点 + biome 网格 + 高度/特征 + 道具。坐标是**地图本地坐标**（板中心为原点）。</summary>
    public sealed class ExpeditionMapPlan
    {
        public int Seed;
        public int Attempt;
        public float MapWidth;
        public float MapLength;
        public int GridW;
        public int GridH;

        public List<ExpeditionNodeSpec> Nodes = new List<ExpeditionNodeSpec>();
        public ExpeditionBiome[] NodeBiomes = new ExpeditionBiome[0];
        /// <summary>沙盘事实给出的主题地形（13 值，与 Grid 同分辨率）；seed-only 模式为空。</summary>
        public byte[] Theme = new byte[0];

        /// <summary>连线绕行的折线（纸面坐标 x,z 交替）；键 = (min&lt;&lt;32)|max 的节点下标。没有条目 = 直线。</summary>
        public Dictionary<long, float[]> LinkRoutes = new Dictionary<long, float[]>();
        /// <summary>本图是否由 PcgExplorationContext 驱动（false = 旧的随机预览）。</summary>
        public bool ContextDriven;
        public bool FreeWalking;
        public int[] SourceCellIds = new int[0];
        public float[] SourceHeights = new float[0];
        public bool[] HeightKnown = new bool[0];
        /// <summary>每颗节点的沙盘主题地形；seed-only 模式为空。</summary>
        public ExpeditionBiome[] NodeTheme = new ExpeditionBiome[0];
        /// <summary>每颗节点的 POI 种类（ExpeditionPoiKinds），表现层与禁放区共用。</summary>
        public byte[] NodePoi = new byte[0];
        /// <summary>按节点预先分配的事件。地图表现和到达后的发布共用这份结果。</summary>
        public string[] NodeEventStoryIds = new string[0];
        public string[] NodeEventNames = new string[0];
        public string[][] NodeEventCandidateStoryIds = new string[0][];
        public int NodeEventAssignmentVariant;
        public bool EventAssignmentValid = true;
        public string EventAssignmentError;
        /// <summary>节点地标占位（令牌 / POI 建筑墨迹 / 名牌），道具与山湖按它避让。</summary>
        public List<ExpeditionLandmarkSpec> Landmarks = new List<ExpeditionLandmarkSpec>();
        public byte[] Grid = new byte[0];
        /// <summary>0 无 / 1 山 / 2 湖（与 Grid 同分辨率）。</summary>
        public byte[] Feature = new byte[0];
        /// <summary>归一化高度 0..1（等高线的来源，与 Grid 同分辨率）。</summary>
        public float[] Height = new float[0];
        public List<ExpeditionFeatureSpec> Features = new List<ExpeditionFeatureSpec>();
        public List<ExpeditionDriftSpec> Drifts = new List<ExpeditionDriftSpec>();
        public List<ExpeditionPropSpec> Props = new List<ExpeditionPropSpec>();
        public ExpeditionTerrainRules Rules;

        public ExpeditionBiome BiomeAt(float x, float z)
        {
            if (Grid == null || Grid.Length == 0) return ExpeditionBiome.Snow;
            int gx = (int)((x + MapWidth * 0.5f) / MapWidth * GridW);
            int gy = (int)((z + MapLength * 0.5f) / MapLength * GridH);
            if (gx < 0 || gx >= GridW || gy < 0 || gy >= GridH) return ExpeditionBiome.Snow;
            return Grid[gy * GridW + gx] == 0 ? ExpeditionBiome.Snow : ExpeditionBiome.Forest;
        }

        public bool IsForest(float x, float z) => BiomeAt(x, z) == ExpeditionBiome.Forest;

        /// <summary>沙盘主题地形；没有上下文时退回结构 biome。</summary>
        public ExpeditionBiome ThemeAt(float x, float z)
        {
            if (Theme == null || Theme.Length == 0 || GridW <= 0 || GridH <= 0) return BiomeAt(x, z);
            int gx = (int)((x + MapWidth * 0.5f) / MapWidth * GridW);
            int gy = (int)((z + MapLength * 0.5f) / MapLength * GridH);
            if (x < -MapWidth/2 || z < -MapLength/2 || gx < 0 || gx >= GridW || gy < 0 || gy >= GridH) return ExpeditionBiome.Unknown;
            return (ExpeditionBiome)Theme[gy * GridW + gx];
        }

        public ExpeditionFeatureKind FeatureAt(float x, float z)
        {
            if (Feature == null || Feature.Length == 0) return ExpeditionFeatureKind.None;
            int gx = (int)((x + MapWidth * 0.5f) / MapWidth * GridW);
            int gy = (int)((z + MapLength * 0.5f) / MapLength * GridH);
            if (gx < 0 || gx >= GridW || gy < 0 || gy >= GridH) return ExpeditionFeatureKind.None;
            byte v = Feature[gy * GridW + gx];
            return v == 1 ? ExpeditionFeatureKind.Mountain : v == 2 ? ExpeditionFeatureKind.Lake : ExpeditionFeatureKind.None;
        }

        public float HeightAt(float x, float z)
        {
            if (Height == null || Height.Length == 0) return 0f;
            int gx = (int)((x + MapWidth * 0.5f) / MapWidth * GridW);
            int gy = (int)((z + MapLength * 0.5f) / MapLength * GridH);
            if (gx < 0 || gx >= GridW || gy < 0 || gy >= GridH) return 0f;
            return Height[gy * GridW + gx];
        }

        public float ForestShare()
        {
            if (Grid == null || Grid.Length == 0) return 0f;
            int f = 0;
            for (int i = 0; i < Grid.Length; i++) if (Grid[i] != 0) f++;
            return (float)f / Grid.Length;
        }

        public int IndexOfStart()
        {
            for (int i = 0; i < Nodes.Count; i++) if (Nodes[i].IsStart) return i;
            return -1;
        }

        public int IndexOfGoal()
        {
            for (int i = 0; i < Nodes.Count; i++) if (Nodes[i].IsGoal) return i;
            return -1;
        }
    }

    /// <summary>一次规划的报告：第几次尝试、过没过、违反了哪些规则、软约束得分。</summary>
    public sealed class ExpeditionMapReport
    {
        public int Seed;
        public int Attempt;
        /// <summary>生成档位：strict / degrade-1..3（沙盘上下文装不下时逐级放宽）。</summary>
        public string Profile = "strict";
        public bool Passed;
        /// <summary>本次尝试实际生成的节点数（0 = 节点阶段就失败）。</summary>
        public int NodeCount;
        public float Score = float.MaxValue;
        public float ForestShare;
        public int ForestPatches;
        public int SnowPatches;
        public int TreeCount;
        public int RockCount;
        public bool HasCabin;
        public readonly List<ExpeditionRuleViolation> Violations = new List<ExpeditionRuleViolation>();

        public int HardViolationCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Violations.Count; i++) if (Violations[i].Hard) n++;
                return n;
            }
        }

        /// <summary>给日志用的一行摘要。</summary>
        public string Summary()
        {
            var sb = new StringBuilder(160);
            sb.Append("seed=").Append(Seed)
              .Append(" attempt=").Append(Attempt + 1)
              .Append(" 档=").Append(Profile)
              .Append(Passed ? " PASS" : " FAIL")
              .Append(" 林地=").Append((ForestShare * 100f).ToString("F1")).Append('%')
              .Append(" 斑块=").Append(ForestPatches).Append('/').Append(SnowPatches)
              .Append(" 树=").Append(TreeCount)
              .Append(" 石=").Append(RockCount)
              .Append(" 屋=").Append(HasCabin ? "1" : "0")
              .Append(" 分=").Append(Score.ToString("F2"));
            if (Violations.Count > 0)
            {
                sb.Append(" 违规=").Append(Violations.Count).Append("：");
                for (int i = 0; i < Violations.Count && i < 4; i++)
                {
                    if (i > 0) sb.Append("；");
                    sb.Append(Violations[i]);
                }
            }
            return sb.ToString();
        }
    }
}
