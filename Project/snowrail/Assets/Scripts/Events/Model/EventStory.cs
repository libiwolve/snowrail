// =============================================================================
// EventStory.cs - 一份剧本（纯 POCO，从外部 JSON 载入）
//
// 【是什么】模块表 + 入口 + 剧情级状态表 + 出现权重。
//   一个 JSON 文件 = 一份剧本 = 一个 EventStory 实例。
//
// 【为什么不是 ScriptableObject】
//   剧情写在外部 JSON 里（Git diff 干净、外部工具可校验），
//   .asset 的价值是"让 Unity 用 GUID 跟踪引用"，而这里引用已经退化成 id 了
//   （设计文档 §2.1）。
//
// 【★ 只读共享】同一份 EventStory 可以同时跑出多条事件（理由：玩家可以反复触发）。
//   所以这里**绝不存运行期状态**：Vars 只是模板，运行期从它复制一份到 EventRuntime。
//
// 【入口只有一个】EntryModuleId。旧模型靠"入口节点 + IsEntry 标记"可以有多个入口，
//   新模型一个剧情一条链，只有一个入口。
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>某份剧情可出现的地图与现场事实约束。</summary>
    [Serializable]
    public sealed class EventGeographyConstraint
    {
        public string MapType;
        public string[] AllowedBiomes = Array.Empty<string>();
        public string[] AllowedLandmarkKinds = Array.Empty<string>();
        public string[] RequiredPropKinds = Array.Empty<string>();
        public string RequiredFeature;
        public float RequiredPropRadius = 2.5f;
        public bool RequiresContext;

        public bool AllowsMapType(string mapType)
        {
            return !string.IsNullOrWhiteSpace(MapType) &&
                   string.Equals(MapType, mapType, StringComparison.OrdinalIgnoreCase);
        }

        public bool Matches(string mapType, string biome, string landmarkKind, string feature,
                            IList<string> nearbyProps, bool contextDriven, out string reason)
        {
            reason = null;
            if (!AllowsMapType(mapType))
            {
                reason = "MapTypeMismatch";
                return false;
            }
            if (RequiresContext && !contextDriven)
            {
                reason = "RequiresSandboxContext";
                return false;
            }
            if (string.IsNullOrWhiteSpace(biome) ||
                string.Equals(biome, "Unknown", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(biome, "Water", StringComparison.OrdinalIgnoreCase))
            {
                reason = "UnsupportedNodeBiome";
                return false;
            }
            if (AllowedBiomes != null && AllowedBiomes.Length > 0 && !Contains(AllowedBiomes, biome))
            {
                reason = "BiomeMismatch";
                return false;
            }
            if (AllowedLandmarkKinds != null && AllowedLandmarkKinds.Length > 0 &&
                !Contains(AllowedLandmarkKinds, landmarkKind))
            {
                reason = "LandmarkMismatch";
                return false;
            }
            if (!string.IsNullOrEmpty(RequiredFeature) &&
                !string.Equals(RequiredFeature, feature, StringComparison.OrdinalIgnoreCase))
            {
                reason = "FeatureMismatch";
                return false;
            }
            if (RequiredPropKinds != null && RequiredPropKinds.Length > 0 && !Intersects(RequiredPropKinds, nearbyProps))
            {
                reason = "RequiredPropMissing";
                return false;
            }
            return true;
        }

        private static bool Contains(string[] values, string value)
        {
            if (values == null || string.IsNullOrEmpty(value)) return false;
            for (int i = 0; i < values.Length; i++)
                if (string.Equals(values[i], value, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static bool Intersects(string[] required, IList<string> actual)
        {
            if (actual == null) return false;
            for (int i = 0; i < actual.Count; i++)
                if (Contains(required, actual[i])) return true;
            return false;
        }
    }

    /// <summary>一份剧本：模块平铺表 + 入口 + 剧情级状态 + 上场筛选。</summary>
    public enum EventStorySource
    {
        Common = 0,
        Exploration = 1,
        Sandbox = 2,
        Tutorial = 3,
    }

    public sealed class EventStory
    {
        /// <summary>剧情 id（JSON 文件名一般与它一致）。</summary>
        public EventStorySource Source = EventStorySource.Common;

        public string StoryId;
        public bool SkipRewardSummary;
        public string RoomBackdrop;

        /// <summary>显示名（日志 / UI 用）。</summary>
        public string DisplayName;

        /// <summary>从哪个模块开始（必须是 Modules 里存在的 id，如 <c>NOD-bush-find</c>）。</summary>
        public string EntryModuleId;

        /// <summary>
        /// 出现倾向：权重 = Base × 区域 × 时段 × 天气。
        /// ★ 这是**唯一**的筛选/权重配置；旧的 allowedRegions / allowedTerrains 已删除。
        /// </summary>
        public EventRollingWeight RollingWeight = new EventRollingWeight();

        /// <summary>缺省时不参与按探险节点抽取，旧剧情仍可由原入口运行。</summary>
        public EventGeographyConstraint Geography;

        /// <summary>
        /// 剧情级状态**初值**。运行期会复制一份到 EventRuntime.StoryVars，
        /// 这里永不写入（多条事件共用同一份剧情）。
        /// </summary>
        public VarSet Vars = new VarSet();

        /// <summary>模块平铺表，靠 <see cref="EventModule.Id"/> 互相引用，不靠下标。</summary>
        public List<EventModule> Modules = new List<EventModule>();

        /// <summary>
        /// 本剧情允许播放的音效 cue 列表；effect 的 SfxIndex 只能指向这里。
        /// 纯 POCO 不持有 AudioClip，实际 clip 由 AudioCueCatalog 解析。
        /// </summary>
        public List<string> Sfx = new List<string>();

        /// <summary>按 index 读取本剧情的 cue id；越界/空项返回 false。</summary>
        public bool TryGetSfx(int index, out string cueId)
        {
            cueId = null;
            if (index < 0 || Sfx == null || index >= Sfx.Count) return false;
            cueId = Sfx[index];
            return !string.IsNullOrEmpty(cueId);
        }

        // ── 运行时索引（载入后调一次 RebuildIndex）────────────────────────

        private Dictionary<string, EventModule> _byId;
        private bool _indexed;

        /// <summary>重建 id 索引。载入器填完 Modules 之后调一次；之后再改 Modules 必须重调。</summary>
        public void RebuildIndex()
        {
            _byId = new Dictionary<string, EventModule>(Modules != null ? Modules.Count : 0);
            if (Modules != null)
            {
                for (int i = 0; i < Modules.Count; i++)
                {
                    EventModule module = Modules[i];
                    if (module == null || string.IsNullOrEmpty(module.Id)) continue;

                    // 重复 id：先出现的赢。校验器负责报错，运行期不崩。
                    if (!_byId.ContainsKey(module.Id)) _byId.Add(module.Id, module);
                }
            }
            _indexed = true;
        }

        /// <summary>按 id 找模块。找不到返回 null（★ 不兜底成“第一个模块”）。</summary>
        public EventModule FindModule(string moduleId)
        {
            if (!_indexed) RebuildIndex();
            if (_byId == null || string.IsNullOrEmpty(moduleId)) return null;
            return _byId.TryGetValue(moduleId, out EventModule module) ? module : null;
        }

        /// <summary>入口模块。找不到返回 null（配错，载入校验会报）。</summary>
        public EventModule Entry => FindModule(EntryModuleId);

        public string DisplayNameOrId =>
            !string.IsNullOrEmpty(DisplayName) ? DisplayName :
            !string.IsNullOrEmpty(StoryId) ? StoryId : "(未命名剧情)";
    }
}
