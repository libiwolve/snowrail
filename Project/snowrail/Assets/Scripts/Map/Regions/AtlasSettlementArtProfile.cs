using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasSettlementArtRule
    {
        public string scale,livelihood;
        public CompactSiteProfile[] variants;
    }
    [CreateAssetMenu(menuName="Snowrail/地区远征/聚落生计外观")]
    public sealed class AtlasSettlementArtProfile : ScriptableObject
    {
        [Tooltip("关闭后使用原有四级代表模型。外观不生成新的生计或资源。")]
        public bool enabledLayer=true;
        public AtlasSettlementArtRule[] rules;
        public CompactSiteProfile Resolve(string scale,string livelihood,int identity)
        {
            foreach(var rule in rules)if(rule.scale==scale&&rule.livelihood==livelihood){
                // Stable selection from the existing natural-cell identity, independent of load order.
                uint hash=unchecked((uint)identity*2654435761u);hash^=hash>>16;
                return rule.variants[hash%(uint)rule.variants.Length];
            }
            throw new InvalidOperationException("缺少聚落生计外观："+scale+" / "+livelihood);
        }
        public void Validate(RegionAtlasProfile profile)
        {
            if(!enabledLayer)return;
            if(rules==null)throw new InvalidOperationException("聚落生计外观规则为空。");
            var seen=new HashSet<string>();
            foreach(var rule in rules){
                if(rule==null||rule.variants==null||rule.variants.Length==0||!seen.Add(rule.scale+"/"+rule.livelihood))
                    throw new InvalidOperationException("聚落外观缺少变体或有重复规则。");
                foreach(var variant in rule.variants){
                    if(!variant)throw new InvalidOperationException("聚落外观引用缺失。");variant.Validate();
                    if(Mathf.Abs(variant.radius-profile.Template(rule.scale).radius)>.001f)
                        throw new InvalidOperationException("生计变体须沿用统一规模占地："+variant.name);
                }
            }
            foreach(string scale in new[]{"City","Town","Village","Dwelling"})
                foreach(string livelihood in new[]{"coal","fishing","forestry","shelter"})
                    if(!seen.Contains(scale+"/"+livelihood))throw new InvalidOperationException("聚落外观缺少组合："+scale+" / "+livelihood);
        }
    }
}
