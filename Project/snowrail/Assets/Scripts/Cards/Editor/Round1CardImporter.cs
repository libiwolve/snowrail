// =============================================================================
//  Round1CardImporter.cs —— 第一轮 92 张卡面导入 + CardData + Prefab + 索引 + 牌池
//  归属：Cards/Editor
//
//  用法：
//    Tools/Snowrail/卡牌/第一轮：导入 92 张卡面并生成卡牌
//    或 batchmode:
//    -executeMethod Snowrail.Cards.EditorTools.Round1CardImporter.ImportRound1Cards
//
//  数据源（都在游戏工程内，不依赖工程外的 Docs）：
//    A. Assets/Cards/Import/manifest.json + *_face.png —— 美术交付包，导入后可删
//    B. Assets/Cards/Textures/Faces/manifest.json + 已有 *_face.png —— 直接用现状重生成
//
//  manifest.json 包含 id / kind / displayName / description。
//  本工具只做“落到 Unity 资产”，不改剧情 JSON，也不改卡面内容。
// =============================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Snowrail.Core;
using Snowrail.Events;
using Snowrail.Events.EditorTools;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Cards.EditorTools
{
    public static class Round1CardImporter
    {
        private const string CardDataFolder = "Assets/Data/Cards";
        private const string FaceFolder = "Assets/Cards/Textures/Faces";
        private const string PrefabFolder = "Assets/Prefabs/Cards";
        private const string CatalogPath = "Assets/Resources/EventData/CardCatalog.asset";
        private const string DeckPath = "Assets/Resources/EventData/EventDeck.asset";

        // 美术交付包放游戏工程内，导入后可删；不依赖工程外的 Docs。
        private const string ImportFolder = "Assets/Cards/Import";
        private const string ManifestName = "manifest.json";
        private const string FaceManifestPath = FaceFolder + "/" + ManifestName;
        private const string ImportManifestPath = ImportFolder + "/" + ManifestName;

        [Serializable]
        public sealed class CardManifest
        {
            public CardEntry[] cards;
        }

        [Serializable]
        public sealed class CardEntry
        {
            public string id;
            public string kind;
            public string displayName;
            public string description;
        }

        [MenuItem("Tools/Snowrail/卡牌/第一轮：导入 92 张卡面并生成卡牌", false, 59)]
        public static void ImportRound1Cards()
        {
            // 优先读 Assets/Cards/Import（可连同卡面一起重新交付）；
            // 没有交付包时，直接用 Assets/Cards/Textures/Faces 里已有的卡面和清单。
            bool fromImport = File.Exists(ImportManifestPath);
            string manifestPath = fromImport ? ImportManifestPath : FaceManifestPath;
            string sourceFolder = fromImport ? ImportFolder : FaceFolder;

            if (!File.Exists(manifestPath))
            {
                Debug.LogError(
                    "[Round1Cards] 找不到卡牌清单。\n" +
                    "  方式 A：把美术交付包放到 Assets/Cards/Import/（manifest.json + *_face.png）后重跑。\n" +
                    "  方式 B：把 manifest.json 放到 Assets/Cards/Textures/Faces/，直接复用现有卡面。");
                return;
            }
            if (fromImport && !Directory.Exists(sourceFolder))
            {
                Debug.LogError($"[Round1Cards] 找不到导入目录：{sourceFolder}");
                return;
            }

            CardManifest manifest = JsonUtility.FromJson<CardManifest>(File.ReadAllText(manifestPath));
            if (manifest == null || manifest.cards == null || manifest.cards.Length == 0)
            {
                Debug.LogError("[Round1Cards] manifest.json 解析为空。");
                return;
            }

            ValidateManifest(manifest);

            EnsureFolder(FaceFolder);
            EnsureFolder(CardDataFolder);

            int copied = fromImport ? CopyFaces(sourceFolder) : 0;
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ApplyFaceImportSettings(manifest);

            int created = CreateOrUpdateCardData(manifest);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 生成 per-card Prefab / 正面材质，并把 CardData.ModelPrefab 接上。
            CardModelPrefabBuilder.BuildCommonModelCards();

            // 全量重建 id → CardData 索引。
            CardCatalogEditor.RebuildCatalog();

            PopulateEventDeck(manifest);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            ValidateResult(manifest, copied, created);
        }

        // ------------------------------------------------------------------ manifest

        private static void ValidateManifest(CardManifest manifest)
        {
            var ids = new HashSet<string>();
            var bad = new List<string>();

            foreach (CardEntry entry in manifest.cards)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.id))
                {
                    bad.Add("空 id");
                    continue;
                }
                if (!ids.Add(entry.id))
                    bad.Add($"重复 id: {entry.id}");

                if (!Enum.TryParse(entry.kind, true, out CardKind parsedKind) ||
                    !Enum.IsDefined(typeof(CardKind), parsedKind))
                    bad.Add($"未知 kind: {entry.id} -> {entry.kind}");

                if (string.IsNullOrWhiteSpace(entry.displayName))
                    bad.Add($"空 displayName: {entry.id}");

                if (string.IsNullOrWhiteSpace(entry.description))
                    bad.Add($"空 description: {entry.id}");
            }

            if (bad.Count > 0)
                throw new InvalidOperationException("[Round1Cards] manifest 校验失败：\n" + string.Join("\n", bad));
        }

        // ------------------------------------------------------------------ faces

        private static int CopyFaces(string sourceFolder)
        {
            int copied = 0;
            foreach (string source in Directory.GetFiles(sourceFolder, "*_face.png"))
            {
                string target = Path.Combine(FaceFolder, Path.GetFileName(source));
                File.Copy(source, target, true);
                copied++;
            }
            return copied;
        }

        private static void ApplyFaceImportSettings(CardManifest manifest)
        {
            var wanted = new HashSet<string>(
                manifest.cards.Select(e => $"{FaceFolder}/{e.id}_face.png"));

            foreach (string path in wanted)
            {
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"[Round1Cards] 清单里的卡没有卡面：{path}");
                    continue;
                }

                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    Debug.LogWarning($"[Round1Cards] 不是 TextureImporter：{path}");
                    continue;
                }

                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.alphaIsTransparency = false;
                importer.mipmapEnabled = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.compressionQuality = 50;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.isReadable = false;
                importer.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------------ CardData

        private static int CreateOrUpdateCardData(CardManifest manifest)
        {
            int touched = 0;

            foreach (CardEntry entry in manifest.cards)
            {
                if (!Enum.TryParse(entry.kind, true, out CardKind kind))
                    throw new InvalidOperationException($"未知 kind: {entry.id} -> {entry.kind}");

                string path = $"{CardDataFolder}/{entry.id}.asset";
                CardData data = AssetDatabase.LoadAssetAtPath<CardData>(path);
                if (data == null)
                {
                    data = ScriptableObject.CreateInstance<CardData>();
                    AssetDatabase.CreateAsset(data, path);
                }

                data.Id = entry.id;
                data.DisplayName = entry.displayName;
                data.Description = entry.description;
                data.Kind = kind;
                data.AllowDisembark = true;
                data.Cost = 0;
                data.Value = 0;

                EditorUtility.SetDirty(data);
                touched++;
            }

            return touched;
        }

        // ------------------------------------------------------------------ EventDeck

        private static void PopulateEventDeck(CardManifest manifest)
        {
            EventDeckConfig deck = AssetDatabase.LoadAssetAtPath<EventDeckConfig>(DeckPath);
            if (deck == null)
            {
                Debug.LogError($"[Round1Cards] 找不到牌库：{DeckPath}");
                return;
            }

            var events = new List<CardData>();
            var actions = new List<CardData>();
            var items = new List<CardData>();

            foreach (CardEntry entry in manifest.cards.OrderBy(e => e.id))
            {
                CardData data = AssetDatabase.LoadAssetAtPath<CardData>($"{CardDataFolder}/{entry.id}.asset");
                if (data == null)
                {
                    Debug.LogError($"[Round1Cards] 找不到 CardData：{entry.id}");
                    continue;
                }

                switch (data.Kind)
                {
                    case CardKind.Event: events.Add(data); break;
                    case CardKind.Action: actions.Add(data); break;
                    case CardKind.Item: items.Add(data); break;
                }
            }

            var so = new SerializedObject(deck);
            SetArray(so, "_eventCards", events);
            SetArray(so, "_stopActionCards", actions);
            SetArray(so, "_rewardCards", items);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(deck);
        }

        private static void SetArray(SerializedObject so, string field, IReadOnlyList<CardData> cards)
        {
            SerializedProperty prop = so.FindProperty(field);
            if (prop == null)
            {
                Debug.LogError($"[Round1Cards] EventDeck 字段不存在：{field}");
                return;
            }

            prop.arraySize = cards.Count;
            for (int i = 0; i < cards.Count; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = cards[i];
        }

        // ------------------------------------------------------------------ validate

        private static void ValidateResult(CardManifest manifest, int copied, int created)
        {
            var missingCards = new List<string>();
            var missingPrefabs = new List<string>();
            int faceCount = Directory.GetFiles(FaceFolder, "*_face.png").Length;

            foreach (CardEntry entry in manifest.cards)
            {
                CardData data = AssetDatabase.LoadAssetAtPath<CardData>($"{CardDataFolder}/{entry.id}.asset");
                if (data == null)
                {
                    missingCards.Add(entry.id);
                    continue;
                }

                if (data.ModelPrefab == null)
                    missingPrefabs.Add(entry.id);
            }

            CardCatalog catalog = AssetDatabase.LoadAssetAtPath<CardCatalog>(CatalogPath);
            EventDeckConfig deck = AssetDatabase.LoadAssetAtPath<EventDeckConfig>(DeckPath);

            Debug.Log(
                $"[Round1Cards] 完成：manifest {manifest.cards.Length} 张；复制卡面 {copied} 张；" +
                $"写入 CardData {created} 张；Faces 目录共 {faceCount} 张；" +
                $"CardCatalog {catalog?.Count ?? -1} 张；" +
                $"牌库 事件 {deck?.EventCards.Count ?? -1} / 动作 {deck?.StopActionCards.Count ?? -1} / 奖励 {deck?.RewardCards.Count ?? -1}。" +
                (missingCards.Count > 0 ? $"\n★ 缺 CardData：{string.Join(", ", missingCards)}" : "") +
                (missingPrefabs.Count > 0 ? $"\n★ 缺 Prefab：{string.Join(", ", missingPrefabs)}" : ""));

            if (missingCards.Count > 0 || missingPrefabs.Count > 0)
                throw new InvalidOperationException("[Round1Cards] 有卡牌未完成，见上方日志。");
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;

            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);

            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
