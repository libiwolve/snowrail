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
        public static void Build(){OnlyLater=true;try{RegionAtlasScene.Build();}finally{OnlyLater=false;}}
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
            void Prepare(Vector3 focus){
                foreach(var region in plan.regions){
                    var o=region.origin;
                    if(focus.x+65<o.x||focus.x-65>o.x+plan.Width||focus.z+65<o.z||focus.z-65>o.z+plan.Depth)continue;
                    if(world.initialRegions.Any(b=>b.index==region.index)||roots.ContainsKey(region.index))continue;
                    var root=new GameObject("后续地区临时取景 "+region.id);roots.Add(region.index,root);
                    var data=field.Generate(region.index);fields.Add(region.index,data);
                    var task=RegionAtlasVisuals.Build(plan,world.profile,data,field,root.transform);while(task.MoveNext()){}
                }
            }
            try{
                for(int leg=1;leg<4;leg++){
                    var line=plan.legs[leg].north;float arc=RegionAtlasPlan.Length(line)*.5f;
                    var focus=AtlasRailGeometry.At(line,arc);
                    // Include all regions intersecting the camera's local neighbourhood.
                    Prepare(focus);
                    RegionSceneCapture.Frame(camera,focus,23);RegionSceneCapture.Capture(camera,folder+"/第"+(leg+1)+"段北线.png");
                    RegionSceneCapture.Frame(camera,focus,48);RegionSceneCapture.Capture(camera,folder+"/第"+(leg+1)+"段环境.png");
                    notes.Add("leg="+leg+" arc="+arc+" focus="+focus);
                }
                if(world.profile.scenery.screePatches){
                    var line=plan.legs[3].north;
                    var source=plan.nature.cells.Where(c=>c.biome==2&&line.Min(p=>(new Vector2(p.x-c.position.x,p.z-c.position.z)).sqrMagnitude)<45*45)
                        .OrderByDescending(c=>c.neighbours.Count(n=>plan.nature.cells[n].biome==2)).ThenBy(c=>c.id).First();
                    Prepare(source.position);
                    plan.Coordinates(source.position,out int ri,out _,out _);
                    var accents=fields[ri].cells.Where(c=>AtlasScreeView.At(plan,world.profile,fields[ri],field,c)).ToArray();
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
                File.WriteAllLines(folder+"/result.txt",notes);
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
