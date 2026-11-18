using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor.SceneManagement;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class LaterJourneyCapture
    {
        public static bool OnlyLater{get;private set;}
        static bool edgeReview;
        public static void Edges(){edgeReview=true;try{Latest();}finally{edgeReview=false;}}
        public static void Build(){OnlyLater=true;try{RegionAtlasScene.Build();}finally{OnlyLater=false;}}
        public static void Watershed(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/WatershedStudy/latest.txt").Trim());
            Capture(Object.FindObjectOfType<RegionAtlasWorld>(),Camera.main);
        }
        public static void Latest(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            Capture(Object.FindObjectOfType<RegionAtlasWorld>(),Camera.main);
        }
        internal static void Capture(RegionAtlasWorld world,Camera camera){
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var field=new RegionAtlasField(plan,world.profile);
            string folder="../../美术/地区远征-后半程风貌/"+plan.worldId;Directory.CreateDirectory(folder);
            var roots=new Dictionary<int,GameObject>();var notes=new List<string>{plan.worldId,"Static editor previews, no journey or discovery progress."};
            var fields=world.initialRegions.ToDictionary(b=>b.index,b=>JsonUtility.FromJson<AtlasRegionData>(b.document.text));
            void Prepare(Vector3 focus,float reach=65){
                foreach(var region in plan.regions){
                    var o=region.origin;
                    if(focus.x+reach<o.x||focus.x-reach>o.x+plan.Width||focus.z+reach<o.z||focus.z-reach>o.z+plan.Depth)continue;
                    if(world.initialRegions.Any(b=>b.index==region.index)||roots.ContainsKey(region.index))continue;
                    var root=new GameObject("后续地区临时取景 "+region.id);roots.Add(region.index,root);
                    var data=field.Generate(region.index);fields.Add(region.index,data);
                    var task=RegionAtlasVisuals.Build(plan,world.profile,data,field,root.transform);while(task.MoveNext()){}
                }
            }
            try{
                for(int leg=1;leg<4;leg++){
                    if(edgeReview&&leg!=1)continue;
                    var line=plan.legs[leg].north;float arc=RegionAtlasPlan.Length(line)*.5f;
                    var focus=AtlasRailGeometry.At(line,arc);
                    // Include all regions intersecting the camera's local neighbourhood.
                    Prepare(focus);
                    RegionSceneCapture.Frame(camera,focus,23);RegionSceneCapture.Capture(camera,folder+"/第"+(leg+1)+"段北线.png");
                    RegionSceneCapture.Frame(camera,focus,48);RegionSceneCapture.Capture(camera,folder+"/第"+(leg+1)+"段环境.png");
                    notes.Add("leg="+leg+" arc="+arc+" focus="+focus);
                    if(edgeReview){
                        var view=camera.GetComponent<RegionAtlasView>();
                        if(!view.keepMapInFrame)throw new System.InvalidOperationException("保留场景未启用沙盘边缘取景。");
                        RegionSceneCapture.Frame(camera,focus,48);RegionSceneCapture.Capture(camera,folder+"/边缘取景-之前.png");
                        var framed=view.FrameSandbox(plan,field,focus,48,true);Prepare(framed,105);
                        RegionSceneCapture.Capture(camera,folder+"/边缘取景-之后.png");
                        notes.Add("edge48 wanted="+focus+" framed="+framed+" trainViewport="+camera.WorldToViewportPoint(focus));
                        var savedSize=camera.orthographicSize;
                        int samples=0;
                        foreach(float aspect in new[]{4f/3,16f/9,21f/9})foreach(float size in new[]{9f,23f,48f,120f}){
                            camera.aspect=aspect;
                            foreach(var route in plan.RailLines())for(int i=0;i<route.Length;i+=64){
                                view.FrameSandbox(plan,field,route[i],size,true);
                                var v=camera.WorldToViewportPoint(route[i]);
                                if(v.x<view.trainEdgeMargin-.001f||v.x>1-view.trainEdgeMargin+.001f||v.y<view.trainEdgeMargin-.001f||v.y>1-view.trainEdgeMargin+.001f)
                                    throw new System.IO.InvalidDataException("边缘取景让列车出画："+v);
                                samples++;
                            }
                        }
                        camera.aspect=16f/9;view.FrameSandbox(plan,field,focus,23,true);
                        RegionSceneCapture.Capture(camera,folder+"/边缘取景-默认.png");
                        var manual=view.FrameSandbox(plan,field,new Vector3(-100,focus.y,-100),48,false);
                        if(manual.x<=0||manual.z<=0)throw new System.IO.InvalidDataException("自由浏览仍可移出地图。");
                        notes.Add("camera framing samples="+samples+"; freeBrowseFromOutside="+manual+"; train transform and plan were not modified.");
                    }
                }
                if(!edgeReview&&world.profile.scenery.screePatches){
                    var line=plan.legs[3].north;
                    var source=plan.nature.cells.Where(c=>c.biome==2&&line.Min(p=>(new Vector2(p.x-c.position.x,p.z-c.position.z)).sqrMagnitude)<45*45)
                        .OrderByDescending(c=>c.neighbours.Count(n=>plan.nature.cells[n].biome==2)).ThenBy(c=>c.id).First();
                    Prepare(source.position);
                    plan.Coordinates(source.position,out int ri,out _,out _);
                    var accents=fields[ri].cells.Where(c=>AtlasScreeView.At(plan,world.profile,fields[ri],field,c)).ToArray();
                    if(accents.Length==0){notes.Add("scree candidate has no eligible fine cells; no scree closeup");File.WriteAllLines(folder+"/result.txt",notes);return;}
                    var selected=accents.OrderBy(c=>(plan.CellPosition(ri,c.column,c.row,c.height)-source.position).sqrMagnitude).First();
                    var focus=plan.CellPosition(ri,selected.column,selected.row,selected.height);
                    var parts=roots.Values.Concat(world.initialRegions.Select(b=>b.visual)).SelectMany(r=>r.GetComponentsInChildren<Transform>()).Where(t=>t.name.StartsWith("碎石坡")).ToArray();
                    foreach(var t in parts)t.gameObject.SetActive(false);
                    RegionSceneCapture.Frame(camera,focus,23);RegionSceneCapture.Capture(camera,folder+"/碎石坡-之前.png");
                    foreach(var t in parts)t.gameObject.SetActive(true);
                    RegionSceneCapture.Capture(camera,folder+"/碎石坡-之后.png");
                    RegionSceneCapture.Frame(camera,focus,9);RegionSceneCapture.Capture(camera,folder+"/碎石坡-近处.png");
                    notes.Add("scree source="+source.id+" region="+ri+" focus="+focus+" decoratedCellsInRegion="+accents.Length);
                    foreach(var item in fields){
                        var d=item.Value;int count=d.cells.Count(c=>AtlasScreeView.At(plan,world.profile,d,field,c));
                        notes.Add("region="+item.Key+" screeCells="+count);
                    }
                }
                File.WriteAllLines(folder+(edgeReview?"/edge-result.txt":"/result.txt"),notes);
            }finally{
                foreach(var root in roots.Values){
                    foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                    }
                    Object.DestroyImmediate(root);
                }
            }
        }
    }
}
