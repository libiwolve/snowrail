using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    public static class SpringSceneCapture
    {
        public static bool OnlySpring{get;private set;}
        public static void Build(){
            OnlySpring=true;try{RegionAtlasScene.Build();}finally{OnlySpring=false;}
        }
        public static void Current(){
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();
            Capture(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        // Includes the actual neighbouring regions when the spring is outside the initial four.
        public static void ApproachStrip()=>Current();
        static void WindowSequence(RegionAtlasPlan plan,AtlasSpring spring,Camera win,string folder){
            // Locate a reachable branch prefix, not the entire curve behind a broken track.
            var lines=plan.legs.SelectMany(l=>new[]{l.approach,l.DriveLine(0),l.DriveLine(1),l.DriveLine(2),l.departure,l.connector});
            var line=lines.First(points=>Array.IndexOf(points,spring.railPoint)>=0);
            var route=new Snowrail.Train.TrainRailSpline(line,1,1,0,0,0);
            float arc=RegionAtlasPlan.ClosestArc(line,spring.railPoint);
            float bogie=Camera.main.GetComponent<RegionAtlasView>().journey.bogieHalf;
            foreach(int offset in new[]{-8,-2,0,2,8}){
                var front=route.PositionAt(route.Clamp(arc+offset+bogie));
                var rear=route.PositionAt(route.Clamp(arc+offset-bogie));
                var rail=(front+rear)*.5f+Vector3.up*Snowrail.Train.RailCurveContract.RailTopOffset;
                RegionAtlasView.WindowPose(rail,Quaternion.LookRotation(front-rear),out var eye,out var look);
                win.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));
                RegionSceneCapture.Capture(win,Path.Combine(folder,"车窗行程"+offset+".png"));
            }
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera map){
            if(plan.springs==null||plan.springs.Length!=1)throw new InvalidOperationException("当前演示种子未选出可由正向车窗看见的冰湖。");
            string folder="../../美术/地区远征-大温泉/"+plan.worldId;Directory.CreateDirectory(folder);
            var spring=plan.springs[0];var temporary=new System.Collections.Generic.List<GameObject>();
            var field=new RegionAtlasField(plan,world.profile);
            var initial=world.initialRegions.FirstOrDefault(r=>r.index==spring.regionIndex);
            var data=initial!=null?JsonUtility.FromJson<AtlasRegionData>(initial.document.text):field.Generate(spring.regionIndex);
            try{
            foreach(var region in plan.regions){
                var o=region.origin;const float reach=100;
                if(spring.position.x+reach<o.x||spring.position.x-reach>o.x+plan.Width||
                    spring.position.z+reach<o.z||spring.position.z-reach>o.z+plan.Depth||
                    world.initialRegions.Any(r=>r.index==region.index))continue;
                var root=new GameObject("温泉沿途临时取景 "+region.id);temporary.Add(root);
                var facts=region.index==spring.regionIndex?data:field.Generate(region.index);
                var build=RegionAtlasVisuals.Build(plan,world.profile,facts,field,root.transform);while(build.MoveNext()){}
            }
            var warm=data.cells.Where(c=>c.springId==spring.id).ToArray();
            if(warm.Length!=spring.waterCells.Length||warm.Any(c=>c.frozen||c.ice!=0||!c.water||c.river))throw new InvalidDataException("泉眼水格不一致。");
            var steam=UnityEngine.Object.FindObjectsOfType<ParticleSystem>().Where(s=>s.name.StartsWith("大温泉")).ToArray();
            foreach(var ps in steam){ps.Simulate(3.5f,false,true);ps.Pause();}
            if(steam.Length!=AtlasSpringView.Outlets(plan,world.profile.spring,spring).Length||steam.Any(ps=>ps.particleCount==0))throw new InvalidDataException("泉气未绘制。");
            var view=map.GetComponent<RegionAtlasView>();var win=view.windowCamera;
            var mp=map.transform.position;var mr=map.transform.rotation;float size=map.orthographicSize;
            var wp=win.transform.position;var wr=win.transform.rotation;
            try{
                RegionSceneCapture.Capture(map,Path.Combine(folder,"00-默认四区.png"));
                RegionSceneCapture.Frame(map,spring.position,view.nearSize);
                RegionSceneCapture.Capture(map,Path.Combine(folder,"01-温泉沙盘.png"));
                RegionAtlasView.WindowPose(spring.railPoint,Quaternion.LookRotation(spring.railForward),out var eye,out var look);
                win.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));
                RegionSceneCapture.Capture(win,Path.Combine(folder,"02-驶近车窗.png"));
                WindowSequence(plan,spring,win,folder);
            }finally{map.transform.SetPositionAndRotation(mp,mr);map.orthographicSize=size;win.transform.SetPositionAndRotation(wp,wr);}
            world.persist=false;world.Initialize();
            if(!RegionAtlasExploration.TryCapture(world,spring.position,5,Vector2.zero,Vector2.up,1,"spring",0,out var ctx,out var error)||
                !ctx.Area.Places.Any(x=>x.PlaceId==plan.worldId+"/"+spring.id)||
                !ctx.Area.Cells.Any(x=>x.PlaceId==plan.worldId+"/"+spring.id&&x.HasWater&&x.ClimateIceClass==0))throw new InvalidDataException("泉区探险交接失败："+error);
            File.WriteAllText(Path.Combine(folder,"spring.json"),JsonUtility.ToJson(spring,true));
            File.WriteAllText(Path.Combine(folder,"area.json"),JsonUtility.ToJson(ctx.Area,true));
            File.WriteAllText(Path.Combine(folder,"result.txt"),$"world={plan.worldId}; lakeSource={spring.sourceCell}; region={spring.regionIndex}; openHexes={warm.Length}; steam={steam.Length}; windowDistance={Vector3.Distance(spring.position,spring.railPoint):F1}; exploration=passed");
            }finally{
                foreach(var root in temporary){
                    foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        owner.transient=false;UnityEngine.Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                    }
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }
    }
}
