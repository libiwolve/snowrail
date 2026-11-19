// =============================================================================
// CardCatalogEditor.cs - 「重建卡牌索引」菜单（Editor only，不进构建包）
//
// 【做什么】把全工程的 CardData 扫一遍，全量覆盖写入 CardCatalog.asset。
//
// 【★ 不自动创建资产】找不到 CardCatalog.asset 时**直接报错**，让人去手动 Create。
//   这类"没配就自动造一份"的兜底（旧代码里的 BuildAutoCatalog）看着省事，
//   实际会让"我明明没配却跑起来了"变成常态，排查时根本不知道数据从哪来的。
//
// 【用法】先手动创建：Assets → 右键 → Create → Snowrail/Card Catalog
//         放在 Assets/Resources/EventData/CardCatalog.asset
//         之后顶部菜单 Snowrail → 重建卡牌索引
// =============================================================================
using System.Collections.Generic;
using Snowrail.Core;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Events.EditorTools
{
    /// <summary>CardCatalog 的维护菜单。只做"扫全工程 → 覆盖写入"这一件事。</summary>
    public static class CardCatalogEditor
    {
        /// <summary>资产必须放在这个路径，运行时才会被 Resources.Load 找到。</summary>
        private const string CatalogAssetPath = "Assets/Resources/EventData/CardCatalog.asset";

        /// <summary>供批量导入/生成工具调用；行为和菜单「Snowrail/重建卡牌索引」完全一致。</summary>
        public static void RebuildCatalog() => Rebuild();

        [MenuItem("Snowrail/重建卡牌索引", false, 30)]
        private static void Rebuild()
        {
            CardCatalog catalog = AssetDatabase.LoadAssetAtPath<CardCatalog>(CatalogAssetPath);
            if (catalog == null)
            {
                Debug.LogError(
                    "[CardCatalog] 找不到 " + CatalogAssetPath + "\n" +
                    "请先手动创建：在 Project 窗口右键 → Create → Snowrail/Card Catalog，" +
                    "并把资产命名为 CardCatalog、放到 Assets/Resources/EventData/ 下。\n" +
                    "（这里刻意不做自动创建：数据从哪来的必须一眼能看见。）");
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:CardData");
            var cards = new List<CardData>(guids.Length);
            var idToPath = new Dictionary<string, string>(guids.Length);

            int skippedInvalid = 0;
            int skippedDuplicate = 0;

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                CardData card = AssetDatabase.LoadAssetAtPath<CardData>(path);
                if (card == null) continue;

                if (!card.IsValid)
                {
                    skippedInvalid++;
                    Debug.LogWarning($"[CardCatalog] 跳过（Id 为空）：{path}");
                    continue;
                }

                if (idToPath.TryGetValue(card.Id, out string firstPath))
                {
                    skippedDuplicate++;
                    Debug.LogError($"[CardCatalog] Id 重复：«{card.Id}»\n  已收录：{firstPath}\n  本次跳过：{path}\n" +
                                   "两张牌共用一个 id 时运行时只会拿到先出现的那张，必须改掉其中一个。");
                    continue;
                }

                idToPath.Add(card.Id, path);
                cards.Add(card);
            }

            // 按 id 排序：让资产内容和 diff 稳定，不会因为 FindAssets 的返回顺序而抖动。
            cards.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            catalog.SetCards(cards);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[CardCatalog] 已重建 {CatalogAssetPath}：收录 {cards.Count} 张" +
                      (skippedInvalid > 0 ? $"，跳过 Id 为空 {skippedInvalid} 张" : "") +
                      (skippedDuplicate > 0 ? $"，跳过重复 Id {skippedDuplicate} 张" : "") + "。");

            Selection.activeObject = catalog;
            EditorGUIUtility.PingObject(catalog);
        }
    }
}
