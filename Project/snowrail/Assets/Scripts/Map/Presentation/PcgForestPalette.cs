using System;
using UnityEngine;
using Snowrail.Map.PCG;
namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/森林群落配色")]
    public sealed class PcgForestPalette:ScriptableObject
    {
        [Serializable]public sealed class Entry{public int biome;public string label;public Color crown;public Mesh[] models;public bool accent;}
        public PcgBiomeSettings source;
        public bool useBiomeShapes;
        public PcgBiomeTreeTemplate[] templates=new PcgBiomeTreeTemplate[0];
        public Entry[] entries=new Entry[0];
        public int Pick(int biome,float sample){
            if(templates.Length>0){
                for(int i=0;i<entries.Length;i++)if(entries[i].biome==biome)return i+1;
                throw new InvalidOperationException("群落没有已烘焙模板："+biome);
            }
            if(useBiomeShapes){
                var shapeRule=source?source.RuleOf(biome):null;
                if(shapeRule==null)throw new InvalidOperationException("群落树形没有同源规则");
                bool accent=shapeRule.useTreeColor&&sample<Mathf.Clamp01(shapeRule.treeColorMix);
                for(int i=0;i<entries.Length;i++)if(entries[i].biome==biome&&entries[i].accent==accent)return i+1;
                throw new InvalidOperationException("群落树形尚未烘焙："+shapeRule.name);
            }
            var rule=source?source.RuleOf(biome):null;if(rule==null||!rule.useTreeColor||sample>=Mathf.Clamp01(rule.treeColorMix))return 0;
            for(int i=0;i<entries.Length;i++)if(entries[i].biome==biome)return i+1;
            throw new InvalidOperationException("森林配色尚未烘焙："+rule.name);
        }
        public Mesh Model(int palette,int variant,Mesh[] original){
            if(palette==0)return original[variant];
            if(palette<1||palette>entries.Length||entries[palette-1].models==null||entries[palette-1].models.Length!=3||!entries[palette-1].models[variant])throw new InvalidOperationException("森林配色模型缺失");
            return entries[palette-1].models[variant];
        }
        public Vector3 Weights(int biome,Vector3 fallback){
            if(templates.Length==0)return fallback;
            foreach(var template in templates)if(template&&template.biome==biome){template.Validate();return template.weights;}
            throw new InvalidOperationException("群落缺少树木模板："+biome);
        }
    }
}
