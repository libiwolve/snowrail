using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    /// <summary>City-only service details. Never changes shared building sources or scene objects.</summary>
    public static class WinterCityIdentity
    {
        const string Appearance = "Assets/Art/WinterSettlementVariedCityV04/CityAppearance.asset";
        const string City = "Assets/Art/WinterSettlementVariedCityV04/City.prefab";
        const string Sources = "Assets/Art/WinterCityVariedV03/Modules/";
        internal const string Folder = "Assets/Art/WinterCityIdentity";
        const string Marker = "城市公共设备细节";

        [MenuItem("Snowrail/聚落/补齐城市公共设备外观")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请退出运行状态再补齐城市外观。");
            var appearance = AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(Appearance);
            if (!appearance || !appearance.prefab || AssetDatabase.GetAssetPath(appearance.prefab) != City)
                throw new InvalidOperationException("城市外观引用已改变，请先核对现役 City.prefab。");
            string backup = Path.GetFullPath("../../美术/主项目集成-2026-11-13/settlement-identity/city");
            Directory.CreateDirectory(backup);
            CopyOnce(City, backup + "/City-before.prefab");
            CopyOnce(City + ".meta", backup + "/City-before.prefab.meta");
            CopyOnce(Appearance, backup + "/CityAppearance-before.asset");
            var root = PrefabUtility.LoadPrefabContents(City);
            try
            {
                var buildings = root.GetComponentsInChildren<Transform>(true)
                    .Where(t => t != root.transform && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
                    .Where(t => Kind(t) >= 0).ToArray();
                if (buildings.Length != 10 || buildings.Count(t => Kind(t) == 0) != 2 ||
                    buildings.Count(t => Kind(t) == 1) != 4 || buildings.Count(t => Kind(t) == 2) != 2 ||
                    buildings.Count(t => Kind(t) == 3) != 2)
                    throw new InvalidOperationException("现役城市公共设施结构不符，未保存城市修改。");
                int existing = buildings.Count(t => t.Find(Marker));
                if (existing == buildings.Length) { Debug.Log("城市公共设备已接入；保留可编辑细节。"); return; }
                if (existing != 0) throw new InvalidOperationException("城市只有部分设备细节，请检查已有编辑后再接入。");
                var models = new WinterCityIdentityModels(Folder);
                var additions = new[] { models.Ensure(0), models.Ensure(1), models.Ensure(2), models.Ensure(3) };
                var beforeCity = BoundsOf(root);
                foreach (var building in buildings)
                {
                    var before = BoundsOf(building.gameObject);
                    var detail = (GameObject)PrefabUtility.InstantiatePrefab(additions[Kind(building)], building);
                    detail.name = Marker;
                    detail.transform.localPosition = Vector3.zero;
                    detail.transform.localRotation = Quaternion.identity;
                    detail.transform.localScale = Vector3.one;
                    RequireSameFootprint(before, BoundsOf(building.gameObject), building.name);
                }
                RequireSameFootprint(beforeCity, BoundsOf(root), "城市整体");
                if (!PrefabUtility.SaveAsPrefabAsset(root, City)) throw new IOException("城市设备细节保存失败。");
                AssetDatabase.SaveAssets();
                Debug.Log("城市公共设备已接入：2处双筒换热平台、4处维修天窗/作业屋顶、2处发电冷却组、2处水塔检修设备。建筑位置、道路、地基和XZ包围保持。");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static int Kind(Transform t)
        {
            var source = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
            string path = source ? AssetDatabase.GetAssetPath(source) : "";
            if (path == Sources + "集中供热厂.prefab") return 0;
            if (path == Sources + "维修与生产库.prefab") return 1;
            if (path == Sources + "独立发电房.prefab") return 2;
            if (path == Sources + "保温水塔.prefab") return 3;
            return -1;
        }

        static Bounds BoundsOf(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("建筑缺少可见模型。");
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        static void RequireSameFootprint(Bounds before, Bounds after, string name)
        {
            const float epsilon = .002f;
            if (Mathf.Abs(before.min.x - after.min.x) > epsilon || Mathf.Abs(before.max.x - after.max.x) > epsilon ||
                Mathf.Abs(before.min.z - after.min.z) > epsilon || Mathf.Abs(before.max.z - after.max.z) > epsilon)
                throw new InvalidOperationException("新增细节超出原建筑XZ包围：" + name);
        }

        static void CopyOnce(string source, string destination)
        {
            if (!File.Exists(destination)) File.Copy(source, destination);
        }
    }
}
