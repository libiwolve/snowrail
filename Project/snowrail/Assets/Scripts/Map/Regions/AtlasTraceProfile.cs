using System;
using System.Collections.Generic;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/人为痕迹分布")]
    public sealed class AtlasTraceProfile : ScriptableObject
    {
        public bool enabled=true;
        [HideInInspector] public int generationRevision=2;
        [Tooltip("上限不是配额，不满足条件时允许整区没有痕迹。")]
        [Min(0)] public int maximumPerRegion=4;
        [Min(1)] public float minimumSpacing=58;
        public AtlasTraceRule[] rules=Array.Empty<AtlasTraceRule>();
        public void Validate(){
            if(maximumPerRegion<0||minimumSpacing<1||rules==null)throw new InvalidOperationException("痕迹分布配置无效。");
            var ids=new HashSet<string>();
            foreach(var rule in rules){if(!rule)throw new InvalidOperationException("痕迹规则为空。");rule.Validate();if(!ids.Add(rule.id))throw new InvalidOperationException("重复痕迹规则："+rule.id);}
        }
    }
    [Serializable] public sealed class AtlasTrace
    {
        public string id,ruleId,name,scenario,relatedSiteId;
        public string relatedLegId;
        public string[] explorationHooks;
        public int regionIndex,natureCell,variant,contentSeed,uphillSourceCell;
        public Vector3 position;
        public float radius,yaw,railDistance,settlementDistance,uphillRelief,altitude,slope;
        public int waterDistance,resourceSourceCell=-1,waterSourceCell=-1;
        public int[] footprintCells;
        public int[] tributarySourceCells=Array.Empty<int>();
    }
}
