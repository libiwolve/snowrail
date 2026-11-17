using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // Two stationary map camera frames from a private play session; never use the player's save.
    [InitializeOnLoad] public static class RouteNoticeCapture
    {
        const string Key="Snowrail.RouteNoticeReview";
        static RouteNoticeCapture(){EditorApplication.update+=Tick;}
        public static void Run(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.saveNamespace="-notice-preview-"+Guid.NewGuid().ToString("N");
            SessionState.SetInt(Key,1);EditorApplication.EnterPlaymode();
        }
        static void Tick(){
            var step=SessionState.GetInt(Key,0);if(step==0||!EditorApplication.isPlaying)return;
            try{
                var j=Object.FindObjectOfType<RegionAtlasJourney>();if(!j||!j.Convoy)return;
                if(j.world.persist||!j.world.saveNamespace.StartsWith("-notice-preview-"))throw new InvalidOperationException("独立检查存档未启用");
                var view=Object.FindObjectOfType<RegionAtlasView>();var plan=j.world.Plan;
                string folder="../../美术/地区远征-岔口提示/"+plan.worldId;Directory.CreateDirectory(folder);
                if(step==1){
                    CheckRecordHints(j.world);
                    if(AtlasRouteNotes.Read(plan,j.world.Memory).Count!=0)throw new InvalidDataException("笔记提前出现未知路线");
                    int leg=j.FindDecision(out var left);if(leg!=0||!view.ShowApproach(leg,left,j.Convoy.speed)||j.world.KnowsRoute(0,1))throw new InvalidDataException("首岔口未展开或提前泄露路况");
                    Photo(folder+"/出发时的近岔口.png");
                    if(!j.ReadLocalReport()||j.LastRouteRecordLeg!=0||!j.world.KnowsRoute(0,1)||j.world.KnowsRoute(0,2))throw new InvalidDataException("主动查阅与单线记录不一致");
                    CheckNotes(j.world);
                    File.WriteAllText(folder+"/result.txt",plan.worldId+"\nfirst fork: "+left+" distance before lock; unknown until read.\n");
                    var arcs=plan.DecisionArcs(j.world.Memory.choices);j.Convoy.SetProgress(arcs[0]+60);SessionState.SetInt(Key,2);return;
                }
                int next=j.FindDecision(out var far);if(next!=1||view.ShowApproach(next,far,j.Convoy.speed))throw new InvalidDataException("途中误展开下一段路线表");
                if(AtlasRouteNotes.Read(plan,j.world.Memory).Count!=1)throw new InvalidDataException("离开记录点后笔记丢失");
                Photo(folder+"/远离岔口的行车.png");
                var locks=plan.DecisionArcs(j.world.Memory.choices);foreach(bool fast in new[]{false,true}){
                    j.SetClassroom(fast);float window=j.Convoy.speed*view.routeNoticeSeconds;
                    j.Convoy.SetProgress(locks[1]-8-window-1);next=j.FindDecision(out var distance);
                    if(next!=1||view.ShowApproach(next,distance,j.Convoy.speed))throw new InvalidDataException("提前展开");
                    j.Convoy.SetProgress(locks[1]-8-window+1);next=j.FindDecision(out distance);
                    if(next!=1||!view.ShowApproach(next,distance,j.Convoy.speed))throw new InvalidDataException("过晚展开");
                    File.AppendAllText(folder+"/result.txt",(fast?"classroom":"normal")+" speed="+j.Convoy.speed+" noticeDistance="+window+"\n");
                }
                if(j.world.KnowsRoute(1,0)||j.world.KnowsRoute(1,1)||j.world.KnowsRoute(1,2))throw new InvalidDataException("靠近岔口泄露路况");
                File.AppendAllText(folder+"/result.txt","Quiet stretch: "+far+" to next lock. Gate and route knowledge checked. Stationary probes, not a replay.\n");
                Finish(0);
            }catch(Exception e){Debug.LogException(e);Finish(1);}
        }
        static void Finish(int status){SessionState.SetInt(Key,0);EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(status);}
        static void CheckNotes(RegionAtlasWorld world){
            var saved=JsonUtility.ToJson(world.Memory);
            var notes=AtlasRouteNotes.Read(world.Plan,JsonUtility.FromJson<AtlasJourneyMemory>(saved));
            if(notes.Count!=1||notes[0].leg!=0||notes[0].choice!=1||notes[0].status!="断轨，不能穿越")throw new InvalidDataException("读取后或存档还原后的笔记不符");
            var memory=JsonUtility.FromJson<AtlasJourneyMemory>(saved);
            memory.knownRoutes.Add(world.Plan.legs[1].id+":2");memory.knownRoutes.Add(world.Plan.legs[1].id+":2");
            var expanded=AtlasRouteNotes.Read(world.Plan,memory);
            if(expanded.Count!=2||expanded[1].status!="尽头支线，需原路返回"||JsonUtility.ToJson(world.Memory)!=saved)
                throw new InvalidDataException("笔记重复、推断未知路线或改写了玩家知识");
            Debug.Log("Route notebook: empty until read; one known branch only, survives memory JSON, duplicate keys deduplicated, read-only.");
        }
        static void CheckRecordHints(RegionAtlasWorld world){
            int known=world.Memory.knownRoutes.Count;
            foreach(var r in world.Plan.reports){
                if(AtlasRouteIntel.InReach(world,r.railPosition,false)?.id!=r.id||
                    AtlasRouteIntel.Nearby(world,r.railPosition,true,false)?.id!=r.id||
                    AtlasRouteIntel.Nearby(world,r.railPosition,false,false)!=null||
                    AtlasRouteIntel.Read(world,r.id,r.railPosition,false,false)||
                    AtlasRouteIntel.InReach(world,r.railPosition,true)!=null||
                    AtlasRouteIntel.InReach(world,r.railPosition+Vector3.up*100,false)!=null)
                    throw new InvalidDataException("路旁记录提示的距离、行车或折返边界不符："+r.id);
            }
            if(world.Memory.knownRoutes.Count!=known)throw new InvalidDataException("仅靠近记录就泄露路况");
            Debug.Log("Route record hints: "+world.Plan.reports.Length+" locations checked; contents stay unread while moving.");
        }
        static void Photo(string path){
            var view=Object.FindObjectOfType<RegionAtlasView>();
            view.FrameSandbox(view.journey.world.Plan,view.journey.world.Field,view.journey.cars[0].position,view.nearSize,true);
            RegionSceneCapture.Capture(view.mapCamera,path);
        }
    }
}
