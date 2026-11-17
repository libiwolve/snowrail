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
    public static class TimberCorridorInstall
    {
        const string Output=TimberCorridorStudy.Output;
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台局部迁移。");
            CurrentSandbox.Open();string previous=EditorSceneManager.GetActiveScene().path;
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var profile=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var original=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var hazard=plan.railNetwork.hazards.Single(h=>h.kind==AtlasNetworkHazardKind.Cliff);
            var choice=AtlasTimberCorridor.Apply(plan,profile,hazard);if(choice==null)throw new InvalidDataException("当前地图未选出有运输价值的替代线。");
            var oldEdge=original.railNetwork.edges.Single(e=>e.id==hazard.edgeId);var edge=plan.railNetwork.edges.Single(e=>e.id==hazard.edgeId);
            var demand=plan.railNetwork.demands.Single(d=>d.edgeIds.Contains(edge.id));
            if(AtlasTimberCorridor.Apply(plan,profile,hazard)!=null||demand.resourceCells.Single()!=choice.woodCell)throw new InvalidDataException("木材来源或重复生成检查失败。");
            int paths=Routes(original,plan,profile);var oldPoles=original.linePoles.ToDictionary(p=>JsonUtility.ToJson(p));var newPoles=plan.linePoles.ToDictionary(p=>JsonUtility.ToJson(p));
            var removed=oldPoles.Keys.Except(newPoles.Keys).Select(k=>oldPoles[k]).ToArray();var added=newPoles.Keys.Except(oldPoles.Keys).Select(k=>newPoles[k]).ToArray();
            var field=new RegionAtlasField(plan,profile);
            foreach(var p in added){if(field.RailDistance(p.rail)>.65f||field.RailDistance(p.foot)<1.1f)throw new InvalidDataException("新线杆偏离铁路线或侵入净空。");}
            var copy=JsonUtility.FromJson<RegionAtlasPlan>(JsonUtility.ToJson(plan));copy.linePoles=original.linePoles;
            copy.railNetwork.edges.Single(e=>e.id==edge.id).points=oldEdge.points;
            int index=Array.FindIndex(copy.railNetwork.demands,d=>d.id==demand.id);copy.railNetwork.demands[index]=original.railNetwork.demands[index];
            if(JsonUtility.ToJson(copy)!=JsonUtility.ToJson(original))throw new InvalidDataException("改线影响了其他世界事实。");
            var initial=world.initialRegions.Select(r=>r.index).ToHashSet();
            foreach(var q in edge.points.Concat(oldEdge.points).Concat(added.Concat(removed).Select(p=>p.foot)))for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++){
                if(plan.Coordinates(q+new Vector3(x*20,0,z*20),out int region,out _,out _)&&initial.Contains(region))throw new InvalidDataException("改线可能影响开局地区，不能复用其表现。");}
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(plan)+"timber-resource-corridor-v1"))).Replace("-","").Substring(0,12);
            string folder=CurrentSandbox.Local+"/"+plan.worldId;string scene=folder+"/Expedition.unity";
            if(Directory.Exists(folder))throw new IOException("本轮保存目录已存在，保留已有场景。");
            Directory.CreateDirectory(folder);Directory.CreateDirectory(Output);AssetDatabase.Refresh();
            TextAsset Save(string name,string json){string path=folder+"/"+name+".json";File.WriteAllText(path,json);AssetDatabase.ImportAsset(path);return AssetDatabase.LoadAssetAtPath<TextAsset>(path);}
            world.document=Save("Atlas",JsonUtility.ToJson(plan));
            foreach(var entry in world.initialRegions){var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);data.worldId=plan.worldId;entry.document=Save(data.regionId,JsonUtility.ToJson(data));}
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("林材走廊场景保存失败。");
            File.WriteAllText(Output+"/scene.txt",scene);File.WriteAllText(Output+"/previous.txt",previous);
            EditorSceneManager.OpenScene(scene);world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();
            var saved=world.Plan;var poleField=world.Field;var cell=saved.nature.cells[choice.woodCell];
            var sample=edge.points.Where(q=>saved.nature.IndexAt(q)==cell.id).OrderBy(q=>Vector3.Distance(q,cell.position)).First();
            if(!AtlasExplorationBundle.TryCapture(world,sample,3,Vector2.zero,Vector2.up,1,"historical-timber-line",73,out var atWood,out var err))throw new InvalidDataException(err);
            if(!atWood.context.Area.Cells.Any(c=>c.Terrain=="Rail")||!atWood.context.Area.Cells.Any(c=>c.Resources.Any(r=>r.Id=="wood")))throw new InvalidDataException("新林材线附近缺少铁路或木材地理记录。");
            File.WriteAllText(Output+"/wood-handoff.json",atWood.ToJson(true));
            var center=AtlasRailGeometry.At(edge.points,(hazard.fromArc+hazard.toArc)*.5f);
            if(!AtlasExplorationBundle.TryCapture(world,center,3,Vector2.zero,Vector2.up,1,"cliff-gap",73,out var atCliff,out err)||!atCliff.networkDamage.damage.Any(h=>h.id==hazard.id&&h.edgeId==edge.id&&h.fromArc==hazard.fromArc&&h.toArc==hazard.toArc))throw new InvalidDataException("崖口交接与原断口不一致："+err);
            EditorSceneManager.OpenScene(scene);var focus=Vector3.Lerp(hazard.position,edge.points.Last(),.58f);
            TimberCorridorStudy.CaptureRegion(saved,profile,hazard.regionIndex,focus,"installed");
            File.WriteAllText(Output+"/installed.txt",plan.worldId+"\nprevious="+original.worldId+" edge="+edge.id+" demand="+demand.id+" wood="+choice.woodCell+
                "\nlength="+choice.oldLength+" -> "+choice.length+" maxGrade="+choice.oldGrade+" -> "+choice.grade+" nearParallel="+choice.oldClose+" -> "+choice.close+
                "\nremovedPoles="+removed.Length+" addedPoles="+added.Length+" identicalNavigablePaths="+paths+"\nSame hazards, reports, destination, nature, households, initial four region meshes and data except world identity. No full regeneration.\n");
            if(File.ReadAllText(CurrentSandbox.Local+"/latest.txt").Trim()!=previous)throw new IOException("日常入口已变化，不覆盖。");
            RegionAtlasWorld.WriteAtomic(CurrentSandbox.Local+"/latest.txt",scene);CurrentSandbox.CheckEntry();Debug.Log("TIMBER_CORRIDOR_INSTALLED "+plan.worldId);
        }
        static int Routes(RegionAtlasPlan old,RegionAtlasPlan plan,RegionAtlasProfile profile){
            var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());var seen=new HashSet<string>();int paths=0;
            while(queue.Count>0){var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(plan.railNetwork,choices,profile.routeRules.stopBeforeGap);
                var prior=AtlasNetworkNavigation.Build(old.railNetwork,choices,profile.routeRules.stopBeforeGap);
                if(route.end!=prior.end||route.endNodeId!=prior.endNodeId||route.hazardId!=prior.hazardId||!route.points.SequenceEqual(prior.points)||route.stopArc!=prior.stopArc||route.decisions.Length!=prior.decisions.Length)
                    throw new InvalidDataException("改线影响了可行驶轨段或停车线。");
                foreach(var d in route.decisions){var p=prior.decisions[d.index];if(d.nodeId!=p.nodeId||d.incomingEdgeId!=p.incomingEdgeId||!d.options.SequenceEqual(p.options))throw new InvalidDataException("改线影响了原有抉择。");}
                paths++;if(route.end!=AtlasNetworkEnd.Decision)continue;var last=route.decisions.Last();if(!seen.Add(last.nodeId+"/"+last.incomingEdgeId))continue;
                foreach(var e in last.options)queue.Enqueue(AtlasNetworkNavigation.Choose(choices,last,e));
            }return paths;
        }
    }
}
