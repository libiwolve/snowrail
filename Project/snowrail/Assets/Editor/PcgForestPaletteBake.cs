using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Snowrail.Map.Presentation;
namespace Snowrail.ArtTools
{
    public static class PcgForestPaletteBake
    {
        public static PcgForestPalette Build(PcgWorldPresentation world,string folder){
            var palette=ScriptableObject.CreateInstance<PcgForestPalette>();palette.name="BiomeForestPalette";
            palette.source=world.world.settings.biome;var entries=new List<PcgForestPalette.Entry>();
            for(int i=0;i<palette.source.rules.Length;i++){
                var rule=palette.source.rules[i];if(!rule.enabled||!rule.useTreeColor)continue;
                var entry=new PcgForestPalette.Entry{biome=i,label=rule.name,crown=rule.treeColor,models=new Mesh[3]};
                for(int v=0;v<3;v++){
                    var original=world.vegetation.variants[v];var mesh=UnityEngine.Object.Instantiate(original);mesh.name="Biome"+i+"Tree"+v;
                    var colors=mesh.colors;
                    for(int k=0;k<colors.Length;k++){
                        var color=colors[k];
                        // Only chromatic green foliage changes: pale snow and brown wood remain intact.
                        if(color.g>color.r*1.2f && color.g>color.b*1.04f){
                            float shade=Mathf.Clamp(color.g/.24f,.7f,1.2f);
                            colors[k]=new Color(rule.treeColor.r*shade,rule.treeColor.g*shade,rule.treeColor.b*shade,color.a);
                        }
                    }
                    mesh.colors=colors;entry.models[v]=mesh;AssetDatabase.CreateAsset(mesh,folder+"/"+mesh.name+".asset");
                }
                entries.Add(entry);
            }
            if(entries.Count==0||entries.Count>254)throw new Exception("No usable biome palette");
            palette.entries=entries.ToArray();AssetDatabase.CreateAsset(palette,folder+"/BiomeForestPalette.asset");return palette;
        }
    }
}
