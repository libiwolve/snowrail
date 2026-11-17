using System;
using System.IO;
using System.Linq;
using Snowrail.Map.PCG;
using UnityEditor;
using UnityEngine;

namespace Snowrail.ArtTools
{
    // A small exterior batch; reuses the existing authoritative place and scene transactions.
    public static class WinterRemoteRuralBatch
    {
        const string PreviousPlaces="CA627E416CEAE6F15760BAD02328432F9DB90541A686631E43C35603A7EF8BF2";
        public static readonly string[] Keys={"HuntingVillage","LakeVillage","RidgeDwelling","TrapperDwelling"};
        static string Root(string key)=>WinterRuralTemplates.Folder+"/"+key;

        [MenuItem("Snowrail/聚落/登记偏远村庄与散居第二批")]
        public static void Publish()
        {
            var selections=Keys.Select(key=>
            {
                string root=Root(key),site=root+"/Site/";
                var a=Need<PcgSiteAppearance>(site+"Appearance.asset");
                var d=Need<SettlementDefinition>(root+"/Definition.asset");
                var c=Need<SettlementComposition>(site+"Composition.asset");
                d.Validate();
                var scale=key.EndsWith("Village",StringComparison.Ordinal)?SettlementScale.Village:SettlementScale.Dwelling;
                if(d.scale!=scale||d.status!=SettlementDesignStatus.Proposed||c.centerCell!=a.centerCell||
                    !a.prefab||AssetDatabase.GetAssetPath(a.prefab)!=site+"Settlement.prefab"||
                    c.modules==null||c.modules.Length==0||c.modules.Any(m=>m==null||!m.prefab))
                    throw new InvalidDataException("偏远聚落配方与已落位外观不一致："+key);
                if(EditorUtility.IsDirty(a)||EditorUtility.IsDirty(d)||EditorUtility.IsDirty(c)||EditorUtility.IsDirty(a.prefab))
                    throw new InvalidOperationException("请先保存偏远聚落源资产："+key);
                return new WinterRegionalPlacePublish.Selection{Key=key,Appearance=a,Definition=d};
            }).ToArray();
            var result=WinterRegionalPlacePublish.Publish(selections,"remote-rural");
            Debug.Log("偏远聚落已登记："+string.Join(", ",result.PlaceIds)+"；地点指纹 "+result.AfterFingerprint);
        }

        [MenuItem("Snowrail/聚落/接入偏远村庄与散居第二批（既有八场景）")]
        public static void ApplyScenes()=>WinterRegionalCityScenes.ApplySites(
            new[]{"Assets/LocalWinterFoodWorldV01","Assets/LocalWinterFoodRebuildV01"},
            Keys.Select(k=>Root(k)+"/Site/Appearance.asset").ToArray(),PreviousPlaces,"remote-rural");

        [MenuItem("Snowrail/聚落/查看偏远村庄与散居第二批")]
        public static void Capture()=>WinterRegionalCityViews.CaptureSites(
            Keys.Select(k=>(k,Root(k)+"/Site/Appearance.asset")).ToArray(),"remote-rural");

        static T Need<T>(string path)where T:UnityEngine.Object
        {
            var asset=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!asset)throw new FileNotFoundException("偏远聚落尚未完成模板或落位："+path);
            return asset;
        }
    }
}
