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
        [Header("林地内部的林团与空隙，随世界保存，不随地区边界重置")]
        public bool groupedWoodland=true;
        public AtlasForestPatchSettings patches=new AtlasForestPatchSettings();
        public AtlasWindEdgeProfile windEdge;
        [Header("运行时分批合并")]
        [Tooltip("每次原生网格合并的顶点预算；不改变树木数量、位置或材质。单个源网格不拆开。")]
        [Range(16000,120000)] public int combineVertexBudget=60000;
        [Tooltip("林带按此边长的格子片区合并，避免车窗看到一角就绘制整条树林；不改变树木摆放。")]
        [Range(4,16)] public int combineCellSpan=8;
        public int BatchRows=>Mathf.Clamp(combineCellSpan,4,16);

        public AtlasForestPatchSettings PatchSnapshot()=>enabledLayer&&groupedWoodland?JsonUtility.FromJson<AtlasForestPatchSettings>(JsonUtility.ToJson(patches)):null;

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
            if(groupedWoodland){if(patches==null)throw new InvalidOperationException("缺少林团配置。");patches.Validate(source.Count);}
            if(!windEdge)throw new InvalidOperationException("缺少迎风林缘配置。");windEdge.Validate(source.Count);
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
    [Serializable] public sealed class AtlasForestPatchSettings
    {
        [Tooltip("只调制这些林地群落；苔原、风口和冻沼不因此加密。")]
        public int[] biomes={4,5,6,7};
        [Tooltip("世界距离上的林团变化尺度；不改变自然格森林潜力。")]
        [Min(4)] public float length=30;
        [Tooltip("自然概率的疏林/密林倍率，最终仍经过水面、占地和铁路净空筛选。")]
        public Vector2 densityRange=new Vector2(.18f,2.25f);
        public float Factor(int seed,Vector3 position,int biome){
            if(Array.IndexOf(biomes,biome)<0)return 1;
            float noise=Mathf.PerlinNoise(position.x/length+seed%997+517,position.z/length+seed%1009+239);
            return Mathf.Lerp(densityRange.x,densityRange.y,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.3f,.7f,noise)));
        }
        public void Validate(int count){
            if(length<4||densityRange.x<0||densityRange.y<densityRange.x||densityRange.y>4||biomes==null||Array.Exists(biomes,b=>b<0||b>=count))
                throw new InvalidOperationException("林团尺度、密度倍率或群落编号无效。");
        }
    }
}
