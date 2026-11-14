using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Import existing biome width, tier shape and mixed crown colour into the long-world models.
    public static class PcgBiomeForestShapes
    {
        public static PcgForestPalette Build(PcgWorldPresentation world,string folder){
            var palette=ScriptableObject.CreateInstance<PcgForestPalette>();
            palette.source=world.world.settings.biome;palette.useBiomeShapes=true;
            var entries=new List<PcgForestPalette.Entry>();
            for(int i=0;i<palette.source.rules.Length;i++){
                var rule=palette.source.rules[i];
                if(!rule.enabled||rule.treeDensity<=0||rule.steamPerCell>0)continue;
                Add(i,rule,false);
                if(rule.useTreeColor)Add(i,rule,true);
            }
            palette.entries=entries.ToArray();
            if((entries.Count+1)*168>SystemInfo.maxTextureArraySlices)throw new InvalidOperationException("Biome atlas exceeds supported array slices");
            AssetDatabase.CreateAsset(palette,folder+"/BiomePalette.asset");return palette;
            void Add(int biome,BiomeRule rule,bool accent){
                var entry=new PcgForestPalette.Entry{biome=biome,label=rule.name+(accent?" · 群落色":" · 原针叶色"),accent=accent,crown=accent?rule.treeColor:new Color(.13f,.24f,.22f),models=new Mesh[3]};
                for(int v=0;v<3;v++){
                    string name="Biome"+biome+(accent?"Accent":"Base")+"Tree"+v;
                    var mesh=rule.treeShape==1&&v!=2?Larch(v,entry.crown,name):Object.Instantiate(world.vegetation.variants[v]);
                    mesh.name=name;
                    if(rule.treeShape!=1&&accent){
                        var colors=mesh.colors;
                        for(int k=0;k<colors.Length;k++)if(colors[k].g>colors[k].r*1.2f&&colors[k].g>colors[k].b*1.04f){
                            float shade=Mathf.Clamp(colors[k].g/.24f,.7f,1.2f);colors[k]=entry.crown*shade;colors[k].a=1;
                        }
                        mesh.colors=colors;
                    }
                    var vertices=mesh.vertices;float width=Mathf.Max(.05f,rule.treeCrown);
                    for(int k=0;k<vertices.Length;k++){vertices[k].x*=width;vertices[k].z*=width;}
                    mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();
                    AssetDatabase.CreateAsset(mesh,folder+"/"+name+".asset");entry.models[v]=mesh;
                }
                entries.Add(entry);
            }
        }
        static Mesh Larch(int variant,Color crown,string name){
            var b=new JourneyArtGeometry.Builder();var origin=new Vector3(0,-.06f,0);
            b.Beam(origin,origin+Vector3.up*3.75f,.112f,new Color(.26f,.23f,.20f));
            for(int tier=0;tier<6;tier++){
                float bottom=.48f+tier*.56f,top=bottom+.38f,radius=1.22f-tier*.185f;
                for(int side=0;side<7;side++){
                    float a=side*Mathf.PI*2/7,n=(side+1)*Mathf.PI*2/7;
                    var u=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));var v=new Vector3(Mathf.Cos(n),0,Mathf.Sin(n));
                    var p0=origin+Vector3.up*bottom+u*radius;var p1=origin+Vector3.up*bottom+v*radius;
                    var p2=origin+Vector3.up*top+v*radius*.16f;var p3=origin+Vector3.up*top+u*radius*.16f;
                    b.Triangle(p0,p2,p1,crown);b.Triangle(p0,p3,p2,crown);b.Triangle(origin+Vector3.up*top,p2,p3,crown);
                    if(variant==1&&side%3!=1){
                        var q0=Vector3.Lerp(p0,p3,.72f)+Vector3.up*.018f;var q1=Vector3.Lerp(p1,p2,.72f)+Vector3.up*.018f;
                        var snow=new Color(.79f,.85f,.84f);b.Triangle(q0,p2+Vector3.up*.02f,q1,snow);b.Triangle(q0,p3+Vector3.up*.02f,p2+Vector3.up*.02f,snow);
                    }
                }
            }
            return b.Mesh(name);
        }
    }
}
