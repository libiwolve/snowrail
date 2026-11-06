// =============================================================================
//  CardDataTestBuilder.cs —— 把 8 张原型建成测试用 CardData（Editor only）
//  归属：Cards/Editor
//  设计文档：Assets/Scripts/UI/Plan/2026-11-06-手牌3D化设计.md（三·九 路线 A）
//
//  ★ 为什么需要
//    原型的 id 是 event-rock-pile / item-stone…，现有 18 张 CardData 是
//    event_geothermal_ice / item_warm_drink…，**两边一个都不重合**。
//    手牌只认 CardData.ModelPrefab，所以想让手牌长出真卡面，就必须有「id 能对上
//    原型 Prefab」的 CardData —— 这个菜单批量造这 8 张。
//
//  ★ 注意
//    造出来的是**测试卡**（文件名带 Test3D_），会进 CardCatalog。
//    正式内容应该等美术给现有 18 张卡出模型（三·九 路线 B），到时候把这 8 个删掉即可。
//
//  ★ 怎么用
//    先跑「① 生成 8 张原型的 Prefab」，再跑本菜单。
// =============================================================================
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Snowrail.Core;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Cards.EditorTools
{
    public static class CardDataTestBuilder
    {
        private const string SourceRoot = "Assets/卡牌原型";
        private const string PrefabFolder = "Assets/Prefabs/Cards";
        private const string DataFolder = "Assets/Data/Cards";
        private const string CatalogMenu = "Snowrail/重建卡牌索引";

        [MenuItem("Tools/Snowrail/卡牌 3D：⑤ 把 8 张原型建成测试 CardData", false, 64)]
        public static void Build()
        {
            EnsureFolder(DataFolder);

            var made = 0;
            foreach (var dir in Directory.GetDirectories(SourceRoot))
            {
                var jsonPath = SingleFile(dir, "card.*.json");
                if (jsonPath == null) continue;

                var json = File.ReadAllText(jsonPath, Encoding.UTF8);
                var id = ReadString(json, "id");
                if (string.IsNullOrEmpty(id))
                {
                    Debug.LogWarning($"[CardData3D] {dir} 的 json 里没有 id，跳过。");
                    continue;
                }

                var prefabPath = $"{PrefabFolder}/Card_{id}.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null)
                {
                    Debug.LogWarning($"[CardData3D] 找不到 {prefabPath} —— 先跑「① 生成 8 张原型的 Prefab」。");
                    continue;
                }

                var assetPath = $"{DataFolder}/Test3D_{id}.asset";
                var data = AssetDatabase.LoadAssetAtPath<CardData>(assetPath);
                if (data == null)
                {
                    data = ScriptableObject.CreateInstance<CardData>();
                    AssetDatabase.CreateAsset(data, assetPath);
                }

                data.Id = id;
                data.DisplayName = ReadString(json, "title") ?? id;
                data.Description = ReadString(json, "description") ?? string.Empty;

                // ★ 一律用 Item：HandCardSystem.CanAdd() 明确拒绝 CardKind.Event 进 Hand，
                //   照着原型 json 里的 "event" 建会变成“发了 8 张只到 2 张”（item 那两张）。
                data.Kind = CardKind.Item;
                data.ModelPrefab = prefab;

                EditorUtility.SetDirty(data);
                made++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[CardData3D] 已生成/更新 {made} 张测试卡（{DataFolder}/Test3D_*.asset）。");

            // 把新卡收录进运行时索引（那个菜单会全工程重扫，所以不用手改 catalog）
            if (!EditorApplication.ExecuteMenuItem(CatalogMenu))
                Debug.LogWarning($"[CardData3D] 自动执行「{CatalogMenu}」失败，请手动点一次。");
            else
                Debug.Log($"[CardData3D] 已执行「{CatalogMenu}」。现在把 Test3D_*.asset 拖进发牌器的 Starting Cards 即可。");
        }

        // ------------------------------------------------------------------ 工具

        /// <summary>
        /// 临时给现有 18 张卡挂上同一张原型模型，只为验证链路（事件牌堆、牌桌用它们）。
        /// ★ 卡面会是错的（都是同一张图），正式内容要等美术按文案出模型（设计文档三·九 路线 B）。
        /// </summary>
        [MenuItem("Tools/Snowrail/卡牌 3D：⑦ 给现有卡临时挂原型模型（测试用）", false, 66)]
        public static void AttachTemporaryModel()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TempModelPath);
            if (prefab == null)
            {
                Debug.LogError($"[CardData3D] 找不到 {TempModelPath}，先跑「①」。");
                return;
            }

            int changed = 0;
            foreach (var data in AllNonTestCards())
            {
                if (data.ModelPrefab == prefab) continue;
                data.ModelPrefab = prefab;
                EditorUtility.SetDirty(data);
                changed++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[CardData3D] 已给 {changed} 张现有卡临时挂上 {prefab.name}（卡面是错的，仅验证链路）。");
        }

        /// <summary>把 ⑦ 临时挂上的模型清回 null（不会动 ⑤ 建的 Test3D_* 卡）。</summary>
        [MenuItem("Tools/Snowrail/卡牌 3D：⑧ 清除临时挂的模型", false, 67)]
        public static void DetachTemporaryModel()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TempModelPath);

            int changed = 0;
            foreach (var data in AllNonTestCards())
            {
                if (data.ModelPrefab == null || data.ModelPrefab != prefab) continue;
                data.ModelPrefab = null;
                EditorUtility.SetDirty(data);
                changed++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[CardData3D] 已清除 {changed} 张卡上的临时模型。");
        }

        private const string TempModelPath = PrefabFolder + "/Card_event-rock-pile.prefab";

        private static IEnumerable<CardData> AllNonTestCards()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:CardData", new[] { DataFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileName(path).StartsWith("Test3D_")) continue;   // 测试卡有自己正确的模型

                var data = AssetDatabase.LoadAssetAtPath<CardData>(path);
                if (data != null) yield return data;
            }
        }

        /// <summary>
        /// Play 模式下一键把 8 张测试卡发进手牌 —— 不用改场景、不用配发牌器。
        /// </summary>
        [MenuItem("Tools/Snowrail/卡牌 3D：⑥ 发 8 张测试卡到手牌（Play 模式）", false, 65)]
        public static void DealToHand()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[CardData3D] 先进入 Play 模式。");
                return;
            }

            var hand = Services.Hand;
            if (hand == null)
            {
                Debug.LogError("[CardData3D] Services.Hand 还没注册（等一帧再点）。");
                return;
            }

            var dealt = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:CardData", new[] { DataFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!Path.GetFileName(path).StartsWith("Test3D_")) continue;

                var data = AssetDatabase.LoadAssetAtPath<CardData>(path);
                if (data == null) continue;

                // Event 牌进不了手牌（HandCardSystem.CanAdd）。测试卡直接当场改成 Item，
                // 免得还要回去重跑一次「⑤」。
                if (data.Kind == CardKind.Event)
                {
                    data.Kind = CardKind.Item;
                    EditorUtility.SetDirty(data);
                }

                if (hand.Add(data, CardZone.Hand, null) == null)
                {
                    Debug.LogWarning($"[CardData3D] «{data.Id}» 没进手牌（Kind={data.Kind}）。");
                    continue;
                }
                dealt++;
            }

            Debug.Log($"[CardData3D] 已发 {dealt} 张测试卡到手牌。");
        }

        private static string SingleFile(string dir, string pattern)
        {
            var files = Directory.GetFiles(dir, pattern);
            return files.Length > 0 ? files[0].Replace('\\', '/') : null;
        }

        /// <summary>这些 json 是外部工具生成的（含中文、可能有 BOM），所以不用 JsonUtility。</summary>
        private static string ReadString(string json, string field)
        {
            var m = Regex.Match(json, "\"" + field + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            return m.Success ? Regex.Unescape(m.Groups[1].Value) : null;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;

            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);

            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
