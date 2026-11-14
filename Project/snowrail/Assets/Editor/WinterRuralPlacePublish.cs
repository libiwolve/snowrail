using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    /// <summary>Publishes only completed rural sites through the existing place transaction; scene delivery remains separate.</summary>
    public static class WinterRuralPlacePublish
    {
        [MenuItem("Snowrail/聚落/登记已落位村庄与散居")]
        public static void Apply()
        {
            var result=Publish();
            Debug.Log((result.Changed?"已登记村庄与散居：":"村庄与散居已登记：")+string.Join(", ",result.PlaceIds)+"；地点指纹 "+result.AfterFingerprint);
        }

        public static WinterRegionalPlacePublish.Result Publish()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请在编辑状态发布村庄与散居。");
            var selected=new List<WinterRegionalPlacePublish.Selection>();
            foreach(string key in WinterRuralTemplates.Keys)
            {
                string root=WinterRuralTemplates.Folder+"/"+key,site=root+"/Site";
                if(!Directory.Exists(site))continue;
                var appearance=Required<PcgSiteAppearance>(site+"/Appearance.asset");
                var definition=Required<SettlementDefinition>(root+"/Definition.asset");
                var composition=Required<SettlementComposition>(site+"/Composition.asset");
                definition.Validate();
                var expected=key.EndsWith("Village",StringComparison.Ordinal)?SettlementScale.Village:SettlementScale.Dwelling;
                if(definition.scale!=expected || definition.status!=SettlementDesignStatus.Proposed)
                    throw new InvalidDataException(key+" 的实际规模或提案状态不符。");
                if(EditorUtility.IsDirty(appearance)||EditorUtility.IsDirty(definition)||EditorUtility.IsDirty(composition))
                    throw new InvalidOperationException("请先保存农村选址与设定编辑："+key);
                string prefab=appearance.prefab?AssetDatabase.GetAssetPath(appearance.prefab):"";
                if(!prefab.StartsWith(site+"/",StringComparison.Ordinal)||!File.Exists(prefab)||EditorUtility.IsDirty(appearance.prefab)||
                    composition.centerCell!=appearance.centerCell||composition.modules==null||composition.modules.Length==0||composition.modules.Any(m=>m==null||!m.prefab))
                    throw new InvalidDataException(key+" 的已落位配方、外观中心格或本站预制体不完整一致。");
                if(string.IsNullOrWhiteSpace(composition.designNotes))throw new InvalidDataException(key+" 缺少选址配方说明。");
                selected.Add(new WinterRegionalPlacePublish.Selection{Key=key,Appearance=appearance,Definition=definition});
            }
            if(selected.Count==0)throw new InvalidOperationException("六类农村中尚无完整的 Site；先完成至少一处实际选址烘焙。");
            return WinterRegionalPlacePublish.Publish(selected.ToArray(),"rural-places");
        }
        static T Required<T>(string path)where T:UnityEngine.Object
        {
            var asset=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!asset)throw new FileNotFoundException("农村已有 Site 但缺少完整资产："+path);
            return asset;
        }
    }
}
