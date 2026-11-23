using System.IO;
using Snowrail.Exploration;
using UnityEditor;
using UnityEngine;

namespace Snowrail.EditorTools
{
    /// <summary>把 hy3d 生成的 FBX 转成 Resources 预制体，并刷新群落主景配置。</summary>
    public static class ExpeditionBiomeHeroArtBuilder
    {
        public const string ArtPath = "Assets/Resources/Expedition/BiomeHeroes.asset";
        const string PrefabFolder = "Assets/Resources/Expedition/BiomeHeroes";
        const string ModelRoot = "Assets/Art/ExpeditionBiomes/Models";

        [MenuItem("Snowrail/探险/重建群落主景素材表")]
        public static void Build()
        {
            Directory.CreateDirectory(PrefabFolder);
            var ice = MakePrefab(ModelRoot + "/IcePillar/IcePillar.fbx", "IcePillar");
            var moss = MakePrefab(ModelRoot + "/MossMound/MossMound.fbx", "MossMound");
            var sinter = MakePrefab(ModelRoot + "/SinterTerrace/SinterTerrace.fbx", "SinterTerrace");
            var larch = MakePrefab(ModelRoot + "/DeadLarch/DeadLarch.fbx", "DeadLarch");
            var peat = MakePrefab(ModelRoot + "/PeatHummock/PeatHummock.fbx", "PeatHummock");

            var art = AssetDatabase.LoadAssetAtPath<ExpeditionBiomeHeroArt>(ArtPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<ExpeditionBiomeHeroArt>();
                AssetDatabase.CreateAsset(art, ArtPath);
            }
            art.glacier = ice != null ? new[] { ice } : new GameObject[0];
            art.tundra = moss != null ? new[] { moss } : new GameObject[0];
            art.geothermal = sinter != null ? new[] { sinter } : new GameObject[0];
            art.deadLarch = larch != null ? new[] { larch } : new GameObject[0];
            art.peatBog = peat != null ? new[] { peat } : new GameObject[0];
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            Debug.Log("[探险世界] 群落主景素材表已更新：" + ArtPath);
        }

        static GameObject MakePrefab(string fbxPath, string name)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null)
            {
                Debug.LogWarning("[探险世界] 缺少模型：" + fbxPath);
                return null;
            }
            string prefabPath = PrefabFolder + "/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null) AssetDatabase.DeleteAsset(prefabPath);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            var prefab = PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
            Object.DestroyImmediate(inst);
            return prefab;
        }
    }
}
