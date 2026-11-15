using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor.SceneManagement;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    public static class SanctuaryBundleCheck
    {
        public static void Run(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();
            var plan=world.Plan;var s=plan.sanctuaries.Single();
            string before=JsonUtility.ToJson(plan),memory=JsonUtility.ToJson(world.Memory);
            string folder="../../美术/探险粮谷交接/"+plan.worldId;Directory.CreateDirectory(folder);
            var interior=Capture(s.position,4);var entrance=Capture(s.entrance,0);var approach=Capture(s.approach,0);
            foreach(var b in new[]{interior,entrance,approach}){
                Require(b.schemaVersion==2&&b.sanctuary.sanctuaries.Length==1,"统一包缺少粮谷");
                Require(JsonUtility.ToJson(b.sanctuary.sanctuaries[0])==JsonUtility.ToJson(s),"粮谷事实发生变化");
                Require(b.sanctuary.unsupported.Contains("cropYield")&&b.sanctuary.unsupported.Contains("footpathNavigation"),"能力边界遗漏");
                Require(b.ToJson()==AtlasExplorationBundle.FromJson(b.ToJson()).ToJson(),"v2 JSON往返改变事实");
            }
            foreach(var b in new[]{entrance,approach}){
                var place=b.context.Area.Places.Single(p=>p.Kind=="food-sanctuary");
                Require(place.FootprintCellsInArea.Count==0&&place.AssociatedCellsInArea.Contains(b.context.Area.CenterCell),"入口被误当农区占地");
                Require(b.context.Area.Cells.Single().Region=="Wilderness","入口被误当有人聚落格");
                Require(b.sanctuary.sanctuaries[0].roadCells.Any(id=>!b.context.Area.Cells.Any(c=>c.CellId==id)),"未保留跨局部范围的道路记录");
            }
            var wilderness=Capture(plan.sites[0].position,0);
            Require(wilderness.sanctuary.sanctuaries.Length==0,"无关地点泄漏粮谷记录");
            var samples=new[]{interior,entrance,approach,wilderness};var names=new[]{"interior","narrow-pass","approach","unrelated-site"};
            for(int i=0;i<samples.Length;i++)File.WriteAllText(folder+"/"+names[i]+".json",samples[i].ToJson(true));
            Reject(interior,b=>b.sanctuary.worldId="other-world");Reject(interior,b=>b.sanctuary.areaId="other-area");
            Reject(interior,b=>b.sanctuary.schemaVersion=99);Reject(interior,b=>b.sanctuary=null);
            Reject(interior,b=>b.sanctuary.sanctuaries=Array.Empty<AtlasSanctuary>());
            Reject(interior,b=>b.sanctuary.sanctuaries[0].id="unrelated");
            Reject(interior,b=>b.sanctuary.sanctuaries=new[]{b.sanctuary.sanctuaries[0],b.sanctuary.sanctuaries[0]});
            // Load genuinely old files, not a v2 object with a changed version number.
            string legacy="../../Docs/Examples/AtlasExplorationBundleV1";int oldCount=0;
            foreach(string file in Directory.GetFiles(legacy,"*.json")){
                var b=AtlasExplorationBundle.FromJson(File.ReadAllText(file));
                Require(b.schemaVersion==1&&b.sanctuary==null,"旧v1被伪装成已查询粮谷");
                Require(AtlasExplorationBundle.FromJson(b.ToJson()).sanctuary==null,"旧v1空值往返错误");oldCount++;
            }
            Require(oldCount==4,"未读取四份真实旧样例");
            interior.sanctuary.sanctuaries[0].road[0]=new Vector3(999,999,999);
            interior.sanctuary.sanctuaries[0].roadCells[0]=-1;interior.sanctuary.sanctuaries[0].heights[0]=-999;
            interior.sanctuary.sanctuaries[0].interiorCells[0]=-1;interior.sanctuary.sanctuaries[0].heatSource="edited";
            Require(before==JsonUtility.ToJson(plan)&&memory==JsonUtility.ToJson(world.Memory),"交接副本修改世界或查询揭雾");
            Require(JsonUtility.ToJson(Capture(s.position,4).sanctuary.sanctuaries[0])==JsonUtility.ToJson(s),"重复读取受到副本修改影响");
            File.WriteAllText(folder+"/passed.txt",plan.worldId+"\nPASS: bundle v2 interior/pass/approach; road association without building occupancy; complete sanctuary source facts and unsupported flags; unrelated place empty; JSON roundtrip; wrong identity/version/missing/duplicate/unrelated records rejected; four actual v1 samples remain readable; independent nested arrays; unchanged plan and exploration memory.\nSaved-world data check only. No map generation, scene art change, travel test or exploration consumer integration.");
            Debug.Log("SANCTUARY_BUNDLE_PASS "+folder);
            AtlasExplorationBundle Capture(Vector3 point,int radius){
                if(!AtlasExplorationBundle.TryCapture(world,point,radius,Vector2.zero,Vector2.up,1,"bundle-example-v2",0,out var b,out string error))throw new InvalidDataException(error);
                return b;
            }
        }
        static void Reject(AtlasExplorationBundle source,Action<AtlasExplorationBundle> change){
            var b=AtlasExplorationBundle.FromJson(source.ToJson());change(b);
            try{AtlasExplorationBundle.FromJson(JsonUtility.ToJson(b));}catch(ArgumentException){return;}
            throw new InvalidDataException("无效粮谷组合包未拒绝");
        }
        static void Require(bool success,string message){if(!success)throw new InvalidDataException(message);}
    }
}
