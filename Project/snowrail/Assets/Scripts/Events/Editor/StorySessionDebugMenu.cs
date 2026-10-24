// =============================================================================
// StorySessionDebugMenu.cs - 在 Unity 里手动跑一条新模型的剧情（Editor only）
//
// 【为什么需要】P0-6 要动 EventSystem 的核心状态，风险很大。
//   在动它之前，先在 Unity 里**真跑一遍**新引擎（Loader -> Validator -> StoryEngine），
//   确认"进模块 / 回应 / 加权选出口 / 视图"都对，再换引擎不迟。
//   这套东西只在编辑器里活着，不进构建包 —— 换完引擎后可以直接删掉。
//
// 【用法】顶部菜单 Snowrail → 剧情自检 →
//   ① 开启第一份剧情      （载入 StoryLibrary，从入口模块开始）
//   ② 完成当前模块（空放） （事件节点 = 点继续；回应需求 = 空回应）
//   ③ 推进到下一模块      （求出口 → 加权随机 → 走过去）
//   ④ 打印当前模块        （模块类型 / 出口、可不可走、为什么不可走）
//   ⑤ 关闭
//
// ⚠️ 条件求值（P1）与效果执行（P1）还没接：
//   带 when 的出口会显示成"条件求值未接入（P1）"，剧情只会走无条件出口。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Core;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Events.EditorTools
{
    /// <summary>手动跑一条剧情的调试会话（Editor only，状态是静态的）。</summary>
    public static class StorySessionDebugMenu
    {
        private const string Root = "Snowrail/剧情自检/";

        private static StoryRuntime _runtime;
        private static StoryEngine _engine;
        private static CardCatalog _cards;
        private static StoryLibrary _library;

        // ------------------------------------------------------------------

        [MenuItem(Root + "开启第一份剧情", false, 10)]
        private static void OpenFirst()
        {
            _cards = Resources.Load<CardCatalog>(CardCatalog.DefaultResourcePath);
            if (_cards == null)
            {
                Debug.LogError($"[StorySelfTest] 找不到 Resources/{CardCatalog.DefaultResourcePath}，先创建 CardCatalog 并重建索引。");
                return;
            }

            _library = StoryLibrary.LoadFromResources(StoryLibrary.DefaultResourceFolder, _cards);
            for (int i = 0; i < _library.Errors.Count; i++)
                Debug.LogError("[StorySelfTest] " + _library.Errors[i]);

            if (_library.Count == 0)
            {
                Debug.LogError("[StorySelfTest] 没有可用剧情（看上面的错误）。");
                return;
            }

            EventStory story = _library.Stories[0];

            _engine = new StoryEngine();
            _runtime = new StoryRuntime("selftest_001", story, "selftest_node");

            if (!_engine.Start(_runtime, 12f, out string error))
            {
                Debug.LogError("[StorySelfTest] 开启失败：" + error);
                _runtime = null;
                return;
            }

            Debug.Log($"[StorySelfTest] 已开启《{story.DisplayNameOrId}》（{story.StoryId}），" +
                      $"maxSteps = {StoryEngine.MaxStepsOf(_runtime)}。");
            PrintCurrent();
        }

        [MenuItem(Root + "完成当前模块（空放）", false, 11)]
        private static void RespondEmpty()
        {
            if (!RequireRuntime()) return;

            StoryRespondResult result = _engine.Respond(_runtime, null, LookupCard, out string reason);
            if (result != StoryRespondResult.Accepted)
            {
                Debug.LogWarning($"[StorySelfTest] 完成失败（{result}）：{reason}");
                return;
            }

            Debug.Log("[StorySelfTest] 本模块已完成（空回应 / 点继续）。");
        }

        [MenuItem(Root + "推进到下一模块", false, 12)]
        private static void Advance()
        {
            if (!RequireRuntime()) return;

            float random01 = Random.value;
            StoryAdvanceResult result = _engine.Advance(_runtime, random01, 12f, out ModuleExit taken, out string info);

            switch (result)
            {
                case StoryAdvanceResult.Moved:
                    Debug.Log($"[StorySelfTest] 走了出口「{taken?.Label}」→ 模块 {_runtime.CurrentModuleId}" +
                              $"（random01 = {random01:0.000}）。路径：{_runtime.Describe()}");
                    PrintCurrent();
                    break;

                case StoryAdvanceResult.Finished:
                    Debug.Log($"[StorySelfTest] 剧情结束：{info}　路径：{_runtime.Describe()}");
                    break;

                case StoryAdvanceResult.TooDeep:
                    Debug.LogWarning($"[StorySelfTest] 步数超限：{info}");
                    break;

                default:
                    Debug.LogWarning($"[StorySelfTest] 没能推进（{result}）：{info}");
                    break;
            }
        }

        [MenuItem(Root + "结算：每栏各领第一张", false, 14)]
        private static void SettleFirstOfEachOffer()
        {
            if (!RequireRuntime()) return;

            var settlement = _runtime.CurrentModule as Settlement;
            if (settlement == null)
            {
                Debug.LogWarning($"[StorySelfTest] 当前模块 {_runtime.CurrentModuleId} 不是结算模块（{_runtime.CurrentModule?.Kind}）。");
                return;
            }

            var picks = new List<string>();
            for (int i = 0; i < settlement.Offers.Count; i++)
            {
                SettlementOffer offer = settlement.Offers[i];
                if (offer == null || offer.CardCount == 0) continue;

                int need = Mathf.Max(offer.MinPick, 1);          // 至少要 1 张才好验发牌
                for (int k = 0; k < need && k < offer.CardCount; k++) picks.Add(offer.Cards[k]);
            }

            StoryRespondResult result = _engine.Settle(_runtime, picks, out string reason);
            if (result != StoryRespondResult.Accepted)
            {
                Debug.LogWarning($"[StorySelfTest] 结算被拒绝（{result}）：{reason}");
                return;
            }

            Debug.Log($"[StorySelfTest] 结算已受理：选了 {picks.Count} 张（{string.Join(",", picks)}），" +
                      $"Picks 现在 = {_runtime.Picks.Count}。接下来请点「推进到下一模块」。");
        }

        [MenuItem(Root + "打印当前模块", false, 13)]
        private static void Print()
        {
            if (!RequireRuntime()) return;
            PrintCurrent();
        }

        [MenuItem(Root + "关闭", false, 30)]
        private static void Close()
        {
            _runtime = null;
            _engine = null;
            Debug.Log("[StorySelfTest] 会话已关闭。");
        }

        // ------------------------------------------------------------------

        private static bool RequireRuntime()
        {
            if (_runtime != null) return true;
            Debug.LogWarning("[StorySelfTest] 还没有开启剧情，先点「开启第一份剧情」。");
            return false;
        }

        private static CardData LookupCard(string cardId)
        {
            return _cards != null ? _cards.Find(cardId) : null;
        }

        private static void PrintCurrent()
        {
            StoryGraphView view = _engine.BuildView(_runtime, LookupCard);
            if (view == null)
            {
                Debug.LogWarning("[StorySelfTest] 视图为空。");
                return;
            }

            var lines = new List<string>
            {
                $"[StorySelfTest] 当前 模块 {view.ModuleId} [{view.Kind}]「{view.ModuleLabel}」" +
                $"  已完成={view.ResponseLocked}  末端={view.IsTerminal}  步数={view.StepCount}",
            };

            if (!string.IsNullOrEmpty(view.CardId))
            {
                CardData card = LookupCard(view.CardId);
                lines.Add($"    card = {view.CardId}（{(card != null ? card.DisplayName : "找不到卡牌")}）");
            }

            if (view.Slots != null && view.Slots.Count > 0)
            {
                for (int i = 0; i < view.Slots.Count; i++)
                {
                    StorySlotView s = view.Slots[i];
                    lines.Add($"    slot[{s.Index}] {s.Label} 要求={s.Requirement} 可选={s.Optional} 已放={s.FilledCardDataId ?? "-"}");
                }
            }

            if (view.Offers != null && view.Offers.Count > 0)
            {
                for (int i = 0; i < view.Offers.Count; i++)
                {
                    StoryOfferView o = view.Offers[i];
                    lines.Add($"    offer[{i}] {o.Kind} 候选={string.Join(",", o.CardIds)} 选 {o.MinPick}~{o.MaxPick}");
                }
            }

            if (view.Exits != null && view.Exits.Count > 0)
            {
                for (int i = 0; i < view.Exits.Count; i++)
                {
                    StoryExitView e = view.Exits[i];
                    lines.Add($"    exit[{i}] → {e.ToModuleId}「{e.Label}」w={e.Weight} 兜底={e.IsFallback} " +
                              (e.Available ? "可走" : $"不可走（{e.BlockedReason}）"));
                }
            }
            else
            {
                lines.Add("    （没有出口 = 剧情末端）");
            }

            Debug.Log(string.Join("\n", lines));
        }
    }
}
