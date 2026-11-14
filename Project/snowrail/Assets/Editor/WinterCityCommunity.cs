using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    /// <summary>Two city-local frontage additions; no changes to settlement identity or shared housing.</summary>
    public static class WinterCityCommunity
    {
        const string City = "Assets/Art/WinterSettlementVariedCityV04/City.prefab";
        const string Appearance = "Assets/Art/WinterSettlementVariedCityV04/CityAppearance.asset";
        const string Housing = "Assets/Art/WinterCityVariedV03/Modules/2层寒地住宅.prefab";
        const string Marker = "城市公共生活门面";
        const string Folder = "Assets/Art/WinterCityCommunity";

        [MenuItem("Snowrail/聚落/补齐城市诊疗与配给门面")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑状态补齐城市门面。");
            var appearance = AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(Appearance);
            if (!appearance || !appearance.prefab || AssetDatabase.GetAssetPath(appearance.prefab) != City)
                throw new InvalidOperationException("现役城市外观引用已改变。");
            string output = Path.GetFullPath("../../美术/主项目集成-2026-11-13/settlement-community/city");
            Directory.CreateDirectory(output);
            foreach (string source in new[] { City, City + ".meta", Appearance })
            {
                string target = Path.Combine(output, Path.GetFileName(source));
                if (!File.Exists(target)) File.Copy(source, target);
            }
            var root = PrefabUtility.LoadPrefabContents(City);
            try
            {
                var hosts = new[] { Host(root, "ward0_0_2/0"), Host(root, "ward0_0_3/0") };
                int existing = hosts.Count(t => t.Find(Marker));
                if (existing == 2) { Debug.Log("城市两处公共门面已接入；保留后续手工编辑。"); return; }
                if (existing != 0) throw new InvalidOperationException("城市门面只接入了一部分，请核对已有编辑。");
                var models = new WinterCityCommunityModels(Folder);
                for (int i = 0; i < hosts.Length; i++)
                {
                    var host = hosts[i];
                    var before = BoundsOf(host.gameObject);
                    var detail = (GameObject)PrefabUtility.InstantiatePrefab(models.Ensure(i == 0), host);
                    detail.name = Marker;
                    detail.transform.localPosition = Vector3.zero;
                    detail.transform.localRotation = Quaternion.identity;
                    detail.transform.localScale = Vector3.one;
                    var after = BoundsOf(host.gameObject);
                    const float tolerance = .002f;
                    if (Mathf.Abs(before.min.x - after.min.x) > tolerance || Mathf.Abs(before.max.x - after.max.x) > tolerance ||
                        Mathf.Abs(before.min.z - after.min.z) > tolerance || Mathf.Abs(before.max.z - after.max.z) > tolerance)
                        throw new InvalidOperationException("公共门面超出原建筑XZ包围：" + host.name);
                }
                if (!PrefabUtility.SaveAsPrefabAsset(root, City)) throw new IOException("城市公共门面保存失败。");
                AssetDatabase.SaveAssets();
                Debug.Log("城市公共门面已接入南侧旧街：ward0_0_2/0 诊疗，ward0_0_3/0 配给厨房。外观不赋予地点或交互功能。");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static Transform Host(GameObject root, string name)
        {
            var host = root.GetComponentsInChildren<Transform>(true).SingleOrDefault(t => t.name == name);
            if (!host || !PrefabUtility.IsAnyPrefabInstanceRoot(host.gameObject))
                throw new InvalidOperationException("未找到指定城市住宅：" + name);
            var source = PrefabUtility.GetCorrespondingObjectFromSource(host.gameObject);
            if (!source || AssetDatabase.GetAssetPath(source) != Housing)
                throw new InvalidOperationException("指定门面住宅不再使用原2层模块：" + name);
            return host;
        }

        static Bounds BoundsOf(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("住宅缺少模型。");
            var result = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) result.Encapsulate(renderer.bounds);
            return result;
        }
    }
}
