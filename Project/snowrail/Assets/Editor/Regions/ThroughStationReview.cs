using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class ThroughStationReview
    {
        public static void Promote(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台验收。");
            string output=ThroughStationMigration.Output;
            string previous=File.ReadAllText(output+"/previous.txt").Trim();
            string scene=File.ReadAllText(output+"/candidate.txt").Trim();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.GetDirectoryName(scene)+"/Atlas.json"));
            string ride=File.ReadAllText(output+"/ride.txt");
            if(!ride.StartsWith(plan.worldId+"\n")||!ride.Contains("THROUGH_STATION_RIDE_PASS"))throw new InvalidDataException("没有本候选的实际列车通过证据。");
            if(File.ReadAllText(CurrentSandbox.Local+"/latest.txt").Trim()!=previous)throw new InvalidDataException("日常入口已被其他工作修改，保留双方场景。");
            EditorSceneManager.OpenScene(previous);var poses=ScenePoses();
            var previousWorld=Object.FindObjectOfType<RegionAtlasWorld>();
            var previousPlan=JsonUtility.FromJson<RegionAtlasPlan>(previousWorld.document.text);
            var oldData=previousWorld.initialRegions.ToDictionary(r=>r.index,r=>JsonUtility.FromJson<AtlasRegionData>(r.document.text));
            EditorSceneManager.OpenScene(scene);var world=Object.FindObjectOfType<RegionAtlasWorld>();
            if(!poses.SequenceEqual(ScenePoses())||!world.persist||world.profile!=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(CurrentSandbox.ProfilePath))
                throw new InvalidDataException("相机/列车位置或日常配方、保存设置发生意外变化。");
            var field=new RegionAtlasField(plan,world.profile);var lines=new List<string>{plan.worldId};
            foreach(var entry in world.initialRegions){
                var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);var expected=field.Generate(entry.index);
                if(JsonUtility.ToJson(data)!=JsonUtility.ToJson(expected))throw new InvalidDataException("保存地区与同源采样不一致："+entry.index);
                var old=oldData[entry.index];int changed=0,trees=0;float maxHeight=0;
                for(int i=0;i<data.cells.Length;i++){
                    var a=old.cells[i];var b=data.cells[i];
                    if(JsonUtility.ToJson(a)!=JsonUtility.ToJson(b))changed++;
                    if(a.tree!=b.tree)trees++;maxHeight=Mathf.Max(maxHeight,Mathf.Abs(a.height-b.height));
                }
                lines.Add("region="+entry.index+" source-identical cells="+data.cells.Length+" changed="+changed+" treeChanges="+trees+" maxHeightChange="+maxHeight);
            }
            // Full map semantics are unchanged except explicit station connections and their rail contact points.
            var check=JsonUtility.FromJson<RegionAtlasPlan>(JsonUtility.ToJson(plan));check.worldId=previousPlan.worldId;
            check.railNetwork.junctions=check.railNetwork.junctions.Take(previousPlan.railNetwork.junctions.Length).ToArray();
            foreach(var s in check.sites)s.railPosition=previousPlan.sites.Single(v=>v.id==s.id).railPosition;
            if(JsonUtility.ToJson(check)!=JsonUtility.ToJson(previousPlan))throw new InvalidDataException("迁移包含未说明的地图事实变化。");
            // Exercise the actual two map-side adapters on the migrated rail position. Keep this
            // editor-only read isolated and reopen the unmodified scene before changing the pointer.
            world.persist=false;world.Initialize();
            var journey=Object.FindObjectOfType<RegionAtlasJourney>();
            var site=plan.sites.Single(s=>s.id=="site-extra-n3360");
            journey.cars[0].position=site.railPosition;
            if(!journey.TryReadWayside(3,out var along,out var error)||
                !AtlasExplorationBundle.TryCapture(world,site.railPosition,3,Vector2.zero,Vector2.up,1,"through-station",31,out var bundle,out error))
                throw new InvalidDataException("站口沿途或探险读取失败："+error);
            var stop=AtlasWaysideReading.FromArea(world,bundle.context.Area);
            if(JsonUtility.ToJson(along)!=JsonUtility.ToJson(stop)||along.area.TerrainRevision!=plan.worldId)
                throw new InvalidDataException("新站线的车头与探险上下文不一致。");
            File.WriteAllText(output+"/station-handoff.json",bundle.ToJson(true));
            lines.Add(site.id+" rail contact: wayside and exploration agree; cell="+along.area.CenterCell);
            EditorSceneManager.OpenScene(scene);
            if(!poses.SequenceEqual(ScenePoses()))throw new InvalidDataException("重开后摄像机和车厢没有复原。");
            lines.Add("Reopened saved candidate. Camera and original convoy transforms retained; initial region data exactly matches runtime field. Old scene and journey namespace retained separately. No world skeleton regeneration.");
            File.WriteAllText(output+"/review.txt",string.Join("\n",lines));
            RegionAtlasWorld.WriteAtomic(CurrentSandbox.Local+"/latest.txt",scene);
            CurrentSandbox.CheckEntry();Debug.Log("THROUGH_STATION_PROMOTED "+plan.worldId);
        }
        static string[] ScenePoses(){
            var j=Object.FindObjectOfType<RegionAtlasJourney>();var camera=Camera.main;
            string Pose(Transform t)=>JsonUtility.ToJson(t.position)+JsonUtility.ToJson(t.rotation)+JsonUtility.ToJson(t.localScale);
            return j.cars.Select(Pose).Concat(new[]{Pose(camera.transform),camera.orthographicSize.ToString("R"),camera.aspect.ToString("R"),
                j.spacing.ToString("R"),j.bogieHalf.ToString("R"),j.classroom.ToString()}).ToArray();
        }
    }
}
