using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
namespace Snowrail.ArtTools {
    // Read-only evidence for the next design phase. Components are prospects, never published sites.
    public static class WinterSiteSurvey {
        [Serializable] public sealed class Patch { public int size,representative;public float geo;public int waterDistance,coalAmount; }
        [Serializable] public sealed class Group { public string basis;public int cells,components; public Patch[] largest; }
        [Serializable] public sealed class Report {public string revision,scope;public Group springs,coal;}
        public static void Survey(string output){
            var p=PcgWinterWorldGeneration.Load();var m=p.world.LoadMapData();int coal=m.ResourceIndexOf("coal");
            if(coal<0)throw new InvalidOperationException("No coal data");
            bool IsSpring(MapCell c)=>p.world.settings.biome.RuleOf(c.Biome)?.steamPerCell>0;
            Group Measure(string basis,Func<MapCell,bool> accepts){
                var used=new bool[m.Cells.Length];var regions=new List<Patch>();var q=new Queue<int>();int count=0;
                foreach(var seed in m.Cells){
                    if(used[seed.Index]||!accepts(seed))continue;used[seed.Index]=true;q.Enqueue(seed.Index);int size=0;var best=seed;
                    while(q.Count!=0){var c=m.Cells[q.Dequeue()];size++;if(c.Geo>best.Geo||(c.Geo==best.Geo&&c.Index<best.Index))best=c;
                        foreach(int id in c.Neighbours){if(used[id]||!accepts(m.Cells[id]))continue;used[id]=true;q.Enqueue(id);}
                    }
                    count+=size;regions.Add(new Patch{size=size,representative=best.Index,geo=best.Geo,waterDistance=best.WaterDist,coalAmount=PcgResource.AmountOf(best,coal)});
                }
                return new Group{basis=basis,cells=count,components=regions.Count,largest=regions.OrderByDescending(x=>x.size).ThenBy(x=>x.representative).Take(6).ToArray()};
            }
            var report=new Report{revision=p.world.mapSource.Revision,scope="Six-neighbour natural evidence only, no reserve, approach, capacity or mine entrance certified.",
                springs=Measure("Existing resolved thermal biome (steamPerCell > 0)",IsSpring),
                coal=Measure("Actual dry cells flagged coal; coal outcrop is not evidence of an excavated tunnel",c=>!c.HasWater&&PcgResource.Has(c,coal))};
            File.WriteAllText(Path.Combine(output,"site-survey.json"),JsonUtility.ToJson(report,true));
        }
        public static void Drive(){
            var file="Assets/LocalWinterFringe/G1cClassroomDemo.unity";PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(file));EditorApplication.EnterPlaymode();
        }
    }
}
