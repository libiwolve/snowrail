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
        // Sample real forward-facing windows on both sides of the first sighting, without rebuilding the world.
        public static void ApproachStrip(){
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var spring=plan.springs.Single();var win=Camera.main.GetComponent<RegionAtlasView>().windowCamera;
            var line=plan.RailLines().First(points=>Array.IndexOf(points,spring.railPoint)>=0);int at=Array.IndexOf(line,spring.railPoint);
            var folder="../../美术/地区远征-大温泉/"+plan.worldId;
            foreach(var ps in world.GetComponentsInChildren<ParticleSystem>()){ps.Simulate(3.5f,false,true);ps.Pause();}
            foreach(int offset in new[]{-20,-10,-5,4,8,12,16}){
                int i=Mathf.Clamp(at+offset,1,line.Length-2);var forward=(line[i+1]-line[i-1]).normalized;
                RegionAtlasView.WindowPose(line[i],Quaternion.LookRotation(forward),out var eye,out var look);
                win.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));
                RegionSceneCapture.Capture(win,Path.Combine(folder,"接近-"+i+".png"));
            }
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera map){
            if(plan.springs==null||plan.springs.Length!=1)throw new InvalidOperationException("当前演示种子未选出可由正向车窗看见的冰湖。");
            string folder="../../美术/地区远征-大温泉/"+plan.worldId;Directory.CreateDirectory(folder);
            var spring=plan.springs[0];var block=world.initialRegions.Single(r=>r.index==spring.regionIndex);
            var data=JsonUtility.FromJson<AtlasRegionData>(block.document.text);var warm=data.cells.Where(c=>c.springId==spring.id).ToArray();
            if(warm.Length!=spring.waterCells.Length||warm.Any(c=>c.frozen||c.ice!=0||!c.water||c.river))throw new InvalidDataException("泉眼水格不一致。");
            var steam=block.visual.GetComponentsInChildren<ParticleSystem>().Where(s=>s.name.StartsWith("大温泉")).ToArray();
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
            }finally{map.transform.SetPositionAndRotation(mp,mr);map.orthographicSize=size;win.transform.SetPositionAndRotation(wp,wr);}
            world.persist=false;world.Initialize();
            if(!RegionAtlasExploration.TryCapture(world,spring.position,5,Vector2.zero,Vector2.up,1,"spring",0,out var ctx,out var error)||
                !ctx.Area.Places.Any(x=>x.PlaceId==plan.worldId+"/"+spring.id)||
                !ctx.Area.Cells.Any(x=>x.PlaceId==plan.worldId+"/"+spring.id&&x.HasWater&&x.ClimateIceClass==0))throw new InvalidDataException("泉区探险交接失败："+error);
            File.WriteAllText(Path.Combine(folder,"spring.json"),JsonUtility.ToJson(spring,true));
            File.WriteAllText(Path.Combine(folder,"area.json"),JsonUtility.ToJson(ctx.Area,true));
            File.WriteAllText(Path.Combine(folder,"result.txt"),$"world={plan.worldId}; lakeSource={spring.sourceCell}; region={spring.regionIndex}; openHexes={warm.Length}; steam={steam.Length}; windowDistance={Vector3.Distance(spring.position,spring.railPoint):F1}; exploration=passed");
        }
    }
}
