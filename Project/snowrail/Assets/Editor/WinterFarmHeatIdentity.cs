using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Snowrail.ArtTools
{
    /// <summary>Farm-local distribution station appearance; the existing natural source remains authoritative.</summary>
    public static class WinterFarmHeatIdentity
    {
        const string Farm = "Assets/Art/WinterGrainDepotV02/FarmWithGrainLoading.prefab";
        const string Source = "Assets/Art/WinterCityVariedV03/Modules/集中供热厂.prefab";
        const string Marker = "地热换热与保温供暖站外观";
        const string Folder = "Assets/Art/WinterFarmHeatIdentity";

        [MenuItem("Snowrail/聚落/更新桃花源换热供暖站外观")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑状态更新供暖站外观。");
            string backup = Path.GetFullPath("../../美术/主项目集成-2026-11-13/settlement-living/farm");
            Directory.CreateDirectory(backup);
            foreach (string source in new[] { Farm, Farm + ".meta" })
            {
                string destination = Path.Combine(backup, "BeforeHeat-" + Path.GetFileName(source));
                if (!File.Exists(destination)) File.Copy(source, destination);
            }
            var root = PrefabUtility.LoadPrefabContents(Farm);
            try
            {
                var host = root.GetComponentsInChildren<Transform>(true).SingleOrDefault(t => t.name == "heat/0");
                if (!host || !PrefabUtility.IsAnyPrefabInstanceRoot(host.gameObject)) throw new InvalidOperationException("缺少原农区 heat/0。");
                var source = PrefabUtility.GetCorrespondingObjectFromSource(host.gameObject);
                if (!source || AssetDatabase.GetAssetPath(source) != Source) throw new InvalidOperationException("农区供热厂来源改变，请先核对外观。");
                if (host.Find(Marker)) { Debug.Log("桃花源换热供暖站已接入，保留后续手工编辑。"); return; }
                // This is deliberately a renderer-only override on one nested prefab instance.
                var originals = host.GetComponentsInChildren<MeshRenderer>(true);
                if (originals.Length == 0) throw new InvalidOperationException("旧供热外观缺少模型。");
                var oldBounds = originals[0].bounds;
                foreach (var renderer in originals.Skip(1)) oldBounds.Encapsulate(renderer.bounds);
                var models = new WinterFarmHeatIdentityModels(Folder);
                var detail = (GameObject)PrefabUtility.InstantiatePrefab(models.Ensure(), host);
                detail.name = Marker;
                detail.transform.localPosition = Vector3.zero;
                detail.transform.localRotation = Quaternion.identity;
                detail.transform.localScale = Vector3.one;
                foreach (var renderer in detail.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var bounds = renderer.bounds;
                    if (bounds.min.x < oldBounds.min.x - .002f || bounds.max.x > oldBounds.max.x + .002f ||
                        bounds.min.z < oldBounds.min.z - .002f || bounds.max.z > oldBounds.max.z + .002f)
                        throw new InvalidOperationException("换热站外观超出原 heat/0 包围：" + renderer.name);
                }
                foreach (var renderer in originals)
                {
                    renderer.enabled = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
                if (!PrefabUtility.SaveAsPrefabAsset(root, Farm)) throw new IOException("农区换热站外观保存失败。");
                AssetDatabase.SaveAssets();
                Debug.Log("桃花源 heat/0 已改为低矮换热站：六角保温罐、板式换热器、供回水阀组和维护房。原地热井、白汽、NaturalHeat及备用锅炉语义保持。");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
