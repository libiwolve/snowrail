using System;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/群落林相")]
    public sealed class AtlasForestProfile : ScriptableObject
    {
        [Tooltip("关闭后使用地区基础树组，保留原有自然位置与净空。")]
        public bool enabledLayer=true;
        [Tooltip("使用自然群落的树密度系数；不改变水系、资源或聚落选址。")]
        public bool useBiomeDensity=true;
        public PcgBiomeTreeTemplate[] templates;
        [Tooltip("仅用于没有命中任何群落的自然格，不替代缺失配置。")]
        public PcgBiomeTreeTemplate unclassified;
        [Tooltip("每株高度相对于群落模板参考高度的变化范围。")]
        public Vector2 heightRange=new Vector2(.82f,1.25f);

        public PcgBiomeTreeTemplate Template(int biome)
        {
            if(biome<0)return unclassified;
            foreach(var template in templates)if(template.biome==biome)return template;
            throw new InvalidOperationException("缺少地区群落树模板："+biome);
        }
        public float Density(PcgBiomeSettings source,int biome)
        {
            return enabledLayer&&useBiomeDensity?(source.RuleOf(biome)?.treeDensity??1):1;
        }
        public void Validate(PcgBiomeSettings source)
        {
            if(!enabledLayer)return;
            if(!source||templates==null||!unclassified||heightRange.x<=0||heightRange.y<heightRange.x)
                throw new InvalidOperationException("地区群落林相缺少配置或高度范围无效。");
            var assigned=new bool[source.Count];
            foreach(var template in templates){
                if(!template)throw new InvalidOperationException("地区群落树模板引用为空。");
                template.Validate();
                if(template.source!=source||template.biome<0||template.biome>=assigned.Length||assigned[template.biome])
                    throw new InvalidOperationException("地区树模板来源、编号或重复配置错误："+template.name);
                assigned[template.biome]=true;
            }
            foreach(bool found in assigned)if(!found)throw new InvalidOperationException("请为每个自然群落配置树模板。");
            unclassified.Validate();
            if(unclassified.source!=source)throw new InvalidOperationException("未分类树模板须使用同一自然群落来源。");
        }
    }
}
