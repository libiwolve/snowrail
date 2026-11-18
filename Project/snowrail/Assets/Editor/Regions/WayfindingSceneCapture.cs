using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class WayfindingSceneCapture
    {
        public static bool OnlyWayfinding{get;private set;}
        public static void InstallAndBuild(){
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            const string folder=RegionAtlasScene.Art+"/Turnouts";
            Material Mat(string id,Color c){string path=folder+"/"+id+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m)return m;
                m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",c);AssetDatabase.CreateAsset(m,path);return m;}
            p.turnouts.markerBoard=Mat("OldDirectionBoard",new Color(.39f,.29f,.17f));
            p.turnouts.markerPaint=Mat("OldDirectionPaint",new Color(.82f,.79f,.63f));p.turnouts.showWaymarkers=true;p.turnouts.markerLength=.64f;
            EditorUtility.SetDirty(p.turnouts);AssetDatabase.SaveAssets();
            OnlyWayfinding=true;try{RegionAtlasScene.Build();}finally{OnlyWayfinding=false;}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            string folder="../../美术/地区远征-岔路方向牌/"+plan.worldId;Directory.CreateDirectory(folder);
            var lines=new List<string>{plan.worldId};
            foreach(var t in plan.turnouts){
                var arms=AtlasRouteWayfinding.Arms(plan,t);if(arms.Length<2)throw new InvalidDataException("岔口不足两个实际分轨方向："+t.id);
                var choices=arms.SelectMany(a=>a.choices).ToArray();if(choices.Distinct().Count()!=choices.Length)throw new InvalidDataException("方向牌重复编号");
                foreach(var a in arms)foreach(int choice in a.choices){
                    var target=AtlasRailGeometry.At(plan.legs[t.legIndex].Branch(choice),t.sharedApproach+8);var d=target-t.split;d.y=0;
                    if(Vector3.Angle(d,a.direction)>2)throw new InvalidDataException("方向牌与实际出轨方向不符");
                }
                lines.Add(t.id+": "+string.Join(" / ",arms.Select(a=>string.Join("+",a.choices.Select(c=>c+1)))));
            }
            var initial=plan.turnouts.Where(t=>world.initialRegions.Any(r=>r.index==t.regionIndex)).OrderBy(t=>t.sharedApproach).ToArray();
            int n=0;
            foreach(var t in initial.Take(2)){
                var block=world.initialRegions.Single(r=>r.index==t.regionIndex);
                var holder=block.visual.transform.Find("岔路方向牌 ["+t.id+"]");if(!holder)throw new InvalidDataException("实际场景没有方向牌");
                foreach(var filter in holder.GetComponentsInChildren<MeshFilter>())foreach(var v in filter.sharedMesh.vertices){
                    var p=filter.transform.TransformPoint(v);if(new Vector2(p.x-t.position.x,p.z-t.position.z).magnitude>plan.hexRadius*.866f)
                        throw new InvalidDataException("方向牌超出原单格内切圆");
                }
                var focus=t.position+Vector3.up*1.1f;var look=t.split-t.position;look.y=0;look.Normalize();
                camera.orthographic=true;camera.aspect=16f/9;camera.orthographicSize=2.2f;
                camera.transform.position=focus-look*5+Vector3.up*7+Vector3.Cross(Vector3.up,look)*2;camera.transform.LookAt(focus);
                RegionSceneCapture.Capture(camera,Path.Combine(folder,(++n)+"-岔口旧方向牌.png"));
                if(n==1){RegionSceneCapture.Frame(camera,t.split,13);RegionSceneCapture.Capture(camera,Path.Combine(folder,"主岔口与方向牌.png"));}
            }
            var first=plan.turnouts.Where(t=>t.legIndex==0).OrderBy(t=>t.sharedApproach).First();
            if(!AtlasRouteWayfinding.Arms(plan,first).Any(a=>a.choices.SequenceEqual(new[]{1,2})))throw new InvalidDataException("首岔口应保留2+3共轨");
            foreach(var report in plan.reports){string expected=AtlasRouteWayfinding.ChoiceName(plan,report.legIndex,report.choice);
                if(!AtlasRouteIntel.Text(plan,report).Contains(expected))throw new InvalidDataException("路况记录与选路编号不一致");}
            lines.Add("PASS actual arrows / shared 2+3 approach / one-cell extents / report-choice labels. No movement, route knowledge or passability changes; no full-trip/performance run.");
            File.WriteAllLines(Path.Combine(folder,"result.txt"),lines);
        }
    }
}
