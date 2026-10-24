// =============================================================================
// EventStory.cs - 一份剧本（纯 POCO，从外部 JSON 载入）
//
// 【是什么】模块表 + 入口 + 剧情级状态表 + 上场筛选条件。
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
using System.Collections.Generic;
using Snowrail.Core;

namespace Snowrail.Events.Model
{
    /// <summary>一份剧本：模块平铺表 + 入口 + 剧情级状态 + 上场筛选。</summary>
    public sealed class EventStory
    {
        /// <summary>剧情 id（JSON 文件名一般与它一致）。</summary>
        public string StoryId;

        /// <summary>显示名（日志 / UI 用）。</summary>
        public string DisplayName;

        /// <summary>从哪个模块开始（必须是 Modules 里存在的 id）。</summary>
        public int EntryModuleId;

        /// <summary>
        /// 上场筛选：只在这些区域出现。空列表 = 不限。
        /// 对应旧模型卡牌上的 <c>CardData.AllowedRegions</c>。
        /// </summary>
        public List<RegionType> AllowedRegions = new List<RegionType>();

        /// <summary>上场筛选：只在这些地形出现。空列表 = 不限。</summary>
        public List<TerrainType> AllowedTerrains = new List<TerrainType>();

        /// <summary>
        /// 剧情级状态**初值**。运行期会复制一份到 EventRuntime.StoryVars，
        /// 这里永不写入（多条事件共用同一份剧情）。
        /// </summary>
        public VarSet Vars = new VarSet();

        /// <summary>模块平铺表，靠 <see cref="EventModule.Id"/> 互相引用，不靠下标。</summary>
        public List<EventModule> Modules = new List<EventModule>();

        // ── 运行时索引（载入后调一次 RebuildIndex）────────────────────────

        private Dictionary<int, EventModule> _byId;
        private bool _indexed;

        /// <summary>重建 id 索引。载入器填完 Modules 之后调一次；之后再改 Modules 必须重调。</summary>
        public void RebuildIndex()
        {
            _byId = new Dictionary<int, EventModule>(Modules != null ? Modules.Count : 0);
            if (Modules != null)
            {
                for (int i = 0; i < Modules.Count; i++)
                {
                    EventModule module = Modules[i];
                    if (module == null || module.Id <= 0) continue;

                    // 重复 id：先出现的赢。校验器负责报错，运行期不崩。
                    if (!_byId.ContainsKey(module.Id)) _byId.Add(module.Id, module);
                }
            }
            _indexed = true;
        }

        /// <summary>按 id 找模块。找不到返回 null（★ 不兜底成"第一个模块"）。</summary>
        public EventModule FindModule(int moduleId)
        {
            if (!_indexed) RebuildIndex();
            if (_byId == null) return null;
            return _byId.TryGetValue(moduleId, out EventModule module) ? module : null;
        }

        /// <summary>入口模块。找不到返回 null（配错，载入校验会报）。</summary>
        public EventModule Entry => FindModule(EntryModuleId);

        /// <summary>这个区域 + 地形能不能抽到本剧情。空列表 = 不限。</summary>
        public bool Allows(RegionType region, TerrainType terrain)
        {
            return AllowsValue(AllowedRegions, region) && AllowsValue(AllowedTerrains, terrain);
        }

        private static bool AllowsValue<T>(List<T> allowed, T value) where T : struct
        {
            if (allowed == null || allowed.Count == 0) return true;
            for (int i = 0; i < allowed.Count; i++)
            {
                if (allowed[i].Equals(value)) return true;
            }
            return false;
        }

        public string DisplayNameOrId =>
            !string.IsNullOrEmpty(DisplayName) ? DisplayName :
            !string.IsNullOrEmpty(StoryId) ? StoryId : "(未命名剧情)";
    }
}
