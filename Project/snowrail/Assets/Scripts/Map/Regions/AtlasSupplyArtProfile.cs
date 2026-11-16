using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasSupplyArtEntry
    {public GameObject operating,suspended;}
    [CreateAssetMenu(menuName="Snowrail/地区远征/停止补给外观")]
    public sealed class AtlasSupplyArtProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Tooltip("仅替换供给失效地点的指定生产模块；不推断住宅人口。")]
        public AtlasSupplyArtEntry[] replacements;
        public GameObject Resolve(RegionAtlasPlan plan,AtlasSite site,GameObject original){
            if(enabledLayer&&AtlasFalloutRules.Closure(plan,site.id)!=null)
                foreach(var entry in replacements)if(entry.operating==original)return entry.suspended;
            return original;
        }
        public void Validate(){
            if(!enabledLayer)return;
            if(replacements==null||replacements.Length==0)throw new InvalidOperationException("停止补给外观没有配置替换模型");
            foreach(var e in replacements)if(e==null||!e.operating||!e.suspended)throw new InvalidOperationException("停止补给外观缺少原模型或替换模型");
        }
    }
}
