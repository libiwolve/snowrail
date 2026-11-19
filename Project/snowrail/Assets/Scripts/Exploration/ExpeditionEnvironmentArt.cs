using System;
using UnityEngine;

namespace Snowrail.Exploration
{
    [CreateAssetMenu(menuName="Snowrail/探险/各地区环境地物素材")]
    public sealed class ExpeditionEnvironmentArt : ScriptableObject
    {
        [Serializable] public sealed class Entry
        {
            public string id;
            public string displayName;
            public ExpeditionBiome biome;
            public ExpeditionEnvironmentHabitat habitat;
            public Texture2D texture;
            [Min(.1f)] public float height=1;
            [Min(0)] public float weight=1;
            [Tooltip("每平方地图单位的数量上限；按该地区实际面积计算。") ]
            [Range(0,1)] public float density=.25f;
            public bool enabled=true;
        }
        [Tooltip("低丘/冰脊为插画地物，不改变沙盘高程。Shore 仅岸边；Reserve 不参与自动散布。")]
        public Entry[] entries=new Entry[0];
        [Range(100,5000)] public int attempts=1800;
        [Range(0,250)] public int maximum=100;
        [Min(0)] public float gap=.16f;

        public ExpeditionEnvironmentRule[] Rules()
        {
            var rules=new ExpeditionEnvironmentRule[entries.Length];
            var ids=new System.Collections.Generic.HashSet<string>();
            for(int i=0;i<entries.Length;i++)
            {
                var e=entries[i];
                if(e==null || string.IsNullOrEmpty(e.id) || !ids.Add(e.id)) throw new InvalidOperationException("环境素材标识缺失/重复");
                if(!e.texture || e.height<=0 || e.density<0 || e.density>1 || e.weight<0)
                    throw new InvalidOperationException("环境素材或尺寸无效："+e.id);
                rules[i]=new ExpeditionEnvironmentRule { Biome=e.biome,Habitat=e.habitat,Height=e.height,
                    Aspect=(float)e.texture.width/e.texture.height,Weight=e.enabled?e.weight:0,Density=e.density };
            }
            return rules;
        }
    }
}
