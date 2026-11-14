using System;
using System.IO;
using System.Linq;
using Snowrail.Map.PCG;
using UnityEditor;
using UnityEngine;

namespace Snowrail.ArtTools
{
    // Publishes only fitted town exteriors; operational stations and routes remain separate.
    public static class WinterAdditionalTownPublish
    {
        const string Root="Assets/Art/WinterAdditionalTowns/";
        const string PreviousPlaces="AF567D9243723C52CAD206EFB9C0A59B9FE6A5136C841820791E9FF70FE67550";
        static readonly string[] Keys={"Timber","Supply"};

        [MenuItem("Snowrail/聚落/登记已落位的新增城镇")]
        public static void Publish()
        {
            var selections=Keys.Where(k=>Directory.Exists(Root+k+"/Site")).Select(k=>
            {
                string site=Root+k+"/Site/";
                var a=Need<PcgSiteAppearance>(site+"Appearance.asset");
                var d=Need<SettlementDefinition>(Root+k+"/Definition.asset");
                var c=Need<SettlementComposition>(site+"Composition.asset");
                d.Validate();
                if(d.scale!=SettlementScale.Town||d.status!=SettlementDesignStatus.Proposed||
                    c.centerCell!=a.centerCell||!a.prefab||AssetDatabase.GetAssetPath(a.prefab)!=site+"Settlement.prefab"||
                    c.modules==null||c.modules.Length==0||c.modules.Any(m=>m==null||!m.prefab))
                    throw new InvalidDataException("城镇配方、规模或已落位外观不一致："+k);
                if(EditorUtility.IsDirty(a)||EditorUtility.IsDirty(d)||EditorUtility.IsDirty(c)||EditorUtility.IsDirty(a.prefab))
                    throw new InvalidOperationException("请先保存城镇源资产："+k);
                return new WinterRegionalPlacePublish.Selection{Key=k,Appearance=a,Definition=d};
            }).ToArray();
            var result=WinterRegionalPlacePublish.Publish(selections,"additional-towns");
            Debug.Log("城镇外观登记："+string.Join(", ",result.PlaceIds)+"；地点指纹 "+result.AfterFingerprint+"；未新增运营站点。");
        }

        [MenuItem("Snowrail/聚落/增量接入新增城镇（既有八场景）")]
        public static void ApplyScenes()
        {
            var appearances=Keys.Select(k=>Root+k+"/Site/Appearance.asset").Where(File.Exists).ToArray();
            if(appearances.Length==0)throw new InvalidOperationException("尚无已落位城镇，不会为凑数添加。");
            WinterRegionalCityScenes.ApplySites(new[]{"Assets/LocalWinterFoodWorldV01","Assets/LocalWinterFoodRebuildV01"},
                appearances,PreviousPlaces,"additional-towns");
        }
        static T Need<T>(string path)where T:UnityEngine.Object
        {
            var asset=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!asset)throw new FileNotFoundException("城镇 Site 缺少完整资产："+path);
            return asset;
        }
    }
}
