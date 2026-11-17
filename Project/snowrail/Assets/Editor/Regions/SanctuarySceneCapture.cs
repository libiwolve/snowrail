using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class SanctuarySceneCapture
    {
        public static bool OnlySanctuary{get;private set;}
        public static void Build(){OnlySanctuary=true;try{RegionAtlasScene.Build();}finally{OnlySanctuary=false;}}
        public static void Current(){
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();
            Capture(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            string folder="../../美术/地区远征-桃花源/"+plan.worldId;Directory.CreateDirectory(folder);
            var s=plan.sanctuaries.Single();var block=world.initialRegions.FirstOrDefault(r=>r.index==s.regionIndex);
            GameObject preview=null;AtlasRegionData data;
            if(block!=null)data=JsonUtility.FromJson<AtlasRegionData>(block.document.text);
            else{
                var field=new RegionAtlasField(plan,world.profile);data=field.Generate(s.regionIndex);
                preview=new GameObject("后续地区临时制作视图");
                var build=RegionAtlasVisuals.Build(plan,world.profile,data,field,preview.transform);while(build.MoveNext()){}
            }
            var savedPosition=camera.transform.position;var savedRotation=camera.transform.rotation;float size=camera.orthographicSize;
            try{
                RegionSceneCapture.Capture(camera,Path.Combine(folder,"00-四区全景.png"));
                RegionSceneCapture.Frame(camera,s.position,23);RegionSceneCapture.Capture(camera,Path.Combine(folder,"01-山围粮谷.png"));
                RegionSceneCapture.Frame(camera,s.position,10);RegionSceneCapture.Capture(camera,Path.Combine(folder,"02-田块与粮仓.png"));
                camera.orthographic=false;camera.fieldOfView=65;camera.nearClipPlane=.05f;
                camera.transform.position=s.approach+Vector3.up*1.5f;camera.transform.LookAt(s.entrance+Vector3.up*.7f);
                RegionSceneCapture.Capture(camera,Path.Combine(folder,"03-窄口旧路.png"));
            }finally{camera.orthographic=true;camera.orthographicSize=size;camera.nearClipPlane=.3f;camera.transform.SetPositionAndRotation(savedPosition,savedRotation);}
            world.persist=false;world.Initialize();
            if(!RegionAtlasExploration.TryCapture(world,s.position,10,Vector2.zero,Vector2.up,1,"sanctuary",0,out var context,out var error))throw new InvalidDataException(error);
            var companion=AtlasSanctuaryContext.Capture(world,context);
            if(companion.sanctuaries.Length!=1||!plan.nature.cells[s.waterSource].Wet)throw new InvalidDataException("粮谷来源信息不一致。");
            foreach(var cell in data.cells){int global=(plan.regions[s.regionIndex].z*plan.cellRows+cell.row)*plan.regionColumns*plan.cellColumns+plan.regions[s.regionIndex].x*plan.cellColumns+cell.column;
                int edit=Array.BinarySearch(s.modifiedCells,global);if(edit<0)continue;
                if(cell.water||Mathf.Abs(cell.height-s.heights[edit])>.001f)throw new InvalidDataException("盆地覆盖了水体或高度不一致。");
                if((!string.IsNullOrEmpty(cell.sanctuaryId)||cell.sanctuaryRoad)&&cell.tree)throw new InvalidDataException("农田与树林占地重叠。");
            }
            // The pass must be a cut point: remove its center hex and no low-step route can leave the courtyard.
            int width=plan.regionColumns*plan.cellColumns;var heights=s.modifiedCells.Select((id,i)=>new{id,y=s.heights[i]}).ToDictionary(k=>k.id,k=>k.y);
            plan.Coordinates(s.approach,out int ar,out int ac,out int az);int approachId=(plan.regions[ar].z*plan.cellRows+az)*width+plan.regions[ar].x*plan.cellColumns+ac;
            System.Collections.Generic.HashSet<int> Reach(bool blockPass){
                var reached=new System.Collections.Generic.HashSet<int>{s.centerCell};var queue=new System.Collections.Generic.Queue<int>();queue.Enqueue(s.centerCell);
                while(queue.Count>0){int id=queue.Dequeue(),row=id/width,col=id%width;int offset=(row&1)-1;
                    foreach(int n in new[]{id-1,id+1,(row-1)*width+col+offset,(row-1)*width+col+offset+1,(row+1)*width+col+offset,(row+1)*width+col+offset+1})
                        if((!blockPass||n!=s.entranceCell)&&heights.ContainsKey(n)&&Mathf.Abs(heights[id]-heights[n])<=1.5f&&reached.Add(n))queue.Enqueue(n);
                }return reached;
            }
            if(!Reach(false).Contains(approachId)||Reach(true).Contains(approachId))throw new InvalidDataException("山道无法通过，或可绕过窄口。");
            for(int i=1;i<s.road.Length;i++)if(Mathf.Abs(s.road[i].y-s.road[i-1].y)>1.5f)throw new InvalidDataException("运粮山道高差过大。");
            File.WriteAllText(Path.Combine(folder,"area.json"),context.ToJson(true));File.WriteAllText(Path.Combine(folder,"sanctuary.json"),JsonUtility.ToJson(companion,true));
            if(preview)UnityEngine.Object.DestroyImmediate(preview);
            File.WriteAllText(Path.Combine(folder,"result.txt"),$"world={plan.worldId}; site={s.id}; region={s.regionIndex}; waterSource={s.waterSource}; enclosedSectors={s.naturalEnclosedSectors}/12; modifiedDryHexes={s.modifiedCells.Length}; maxEarthwork={s.maximumEarthwork:F2}; roadSteps={s.road.Length}; sourceAndClearance=PASS; passCutPoint=PASS\nNo yield, trade, seasonal light simulation or exploration consumer.");
        }
    }
}
