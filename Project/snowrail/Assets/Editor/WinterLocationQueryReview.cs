using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    [InitializeOnLoad]
    public static class WinterLocationQueryReview
    {
        const string Key="Snowrail.LocationQueryReview",Folder="Assets/Art/WinterExplorationV01";
        const string ScenePath="Assets/LocalLocationQueryContract/LocationQuery.unity";
        static string Output=>SessionState.GetString(Key+"Output",Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS"));
        [Serializable] sealed class Receipt
        {
            public string scope="Real Play map-query contract on published baseline; no train driving or exploration scene generation. Final food-branch publication remains separate.";
            public int frame,bridges,places,suggestions,wildernessCell;
            public string[] passed;
            public bool savedAndReopened,realPlay,positionsUnchanged,explorationUnchanged;
        }
        static WinterLocationQueryReview(){EditorApplication.update+=Tick;}
        [MenuItem("Snowrail/开发诊断/核对现役沙盘下车信息")]
        static void Current()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请先打开已保存的现役正常沙盘。");
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-12/location-current");Directory.CreateDirectory(output);
            SessionState.SetString(Key+"Output",output);SessionState.SetBool(Key+"Current",true);BeginPlay();
        }
        public static void Run()
        {
            try
            {
                SessionState.SetString(Key+"Output",Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS"));
                if(File.Exists(ScenePath))
                {
                    EditorSceneManager.OpenScene(ScenePath);
                    BeginPlay();return;
                }
                var source=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterLandscapeSource.Presentation);
                using(var lease=new PcgGenerationAssetLease(source))
                {
                    PcgWorldPresentation presentation;
                    if(!Directory.Exists(Folder))
                    {
                        Directory.CreateDirectory(Folder);
                        var layout=(PcgJsonLayoutSource)source.world.settings.layoutSource;
                        File.Copy(Path.Combine(Application.streamingAssetsPath,layout.railwayFile),Folder+"/crossings.json");AssetDatabase.Refresh();
                        var rules=ScriptableObject.CreateInstance<PcgExplorationRules>();rules.crossings=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/crossings.json");
                        rules.crossingsSha256=PcgPlaceSource.Hash(rules.crossings.bytes);rules.Validate();
                        AssetDatabase.CreateAsset(rules,Folder+"/Rules.asset");
                        presentation=Object.Instantiate(source);presentation.exploration=rules;
                        AssetDatabase.CreateAsset(presentation,Folder+"/Presentation.asset");AssetDatabase.SaveAssets();
                    }
                    else presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Folder+"/Presentation.asset");
                    if(!presentation||!presentation.exploration)throw new Exception("查询源配方不完整。");
                    var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                    var service=new GameObject("地图查询").AddComponent<PcgMapSystem>();service.enabled=false;
                    service.transform.position=presentation.world.mapSource.RootOffset;service.mapSource=presentation.world.mapSource;service.generationSettings=presentation.world.settings;
                    var boot=new GameObject("权威世界入口").AddComponent<PcgWorldBootstrap>();boot.world=presentation.world;boot.mapSystem=service;
                    boot.surfaceProfile=presentation.sharedSurface;boot.landscape=presentation.landscape;boot.expectedLandscapeFingerprint=presentation.landscape.ContentFingerprint;
                    boot.places=presentation.places;boot.expectedPlaceFingerprint=presentation.places.ContentFingerprint;boot.exploration=presentation.exploration;
                    boot.consumers=new GameObject("查询消费方");boot.consumers.SetActive(false);
                    Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));AssetDatabase.Refresh();
                    if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException("查询检查场景未保存。");
                    EditorSceneManager.OpenScene(ScenePath);
                    var saved=Object.FindObjectOfType<PcgWorldBootstrap>();
                    if(!saved||saved.exploration!=presentation.exploration)throw new Exception("保存后规则连接丢失。");
                }
                BeginPlay();
            }
            catch(Exception e){Finish(e);}
        }
        static void BeginPlay()
        {
            SessionState.SetBool(Key,true);SessionState.SetFloat(Key+"Start",(float)EditorApplication.timeSinceStartup);
            EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            if(!SessionState.GetBool(Key,false))return;
            try
            {
                if(EditorApplication.timeSinceStartup-SessionState.GetFloat(Key+"Start",0)>240)throw new TimeoutException("查询 Play 检查超时。");
                if(!EditorApplication.isPlaying||Time.frameCount<3)return;
                var boot=Object.FindObjectOfType<PcgWorldBootstrap>();
                if(!string.IsNullOrEmpty(boot.Failure))throw new Exception(boot.Failure);
                if(!boot.IsReady)return;
                if(SessionState.GetBool(Key+"Current",false)){CheckCurrent(boot);Finish(null);return;}
                var q=boot.Locations;var service=boot.mapSystem;var map=service.Data;
                if(q==null)throw new Exception("世界已启动但查询未接线。");
                var passed=new List<string>();
                void Check(bool condition,string name){if(!condition)throw new Exception(name);passed.Add(name);}
                Vector3 Ground(MapCell cell){service.Surface.TrySample(cell.X,cell.Z,out float y);return service.Root.TransformPoint(new Vector3(cell.X,y,cell.Z));}
                var before=Object.FindObjectsOfType<Transform>().ToDictionary(t=>t.GetInstanceID(),t=>t.position);
                var r=new Receipt{realPlay=Application.isPlaying,savedAndReopened=true,frame=Time.frameCount};
                Check(q.AtWorldPosition(new Vector3(float.NaN,0,0)).Rejection==PcgLocationRejection.InvalidPosition,"nonfinite rejected");
                Check(q.AtWorldPosition(new Vector3(1e7f,0,1e7f)).Rejection==PcgLocationRejection.OutsideMap,"out of map not clamped");
                var dry=map.Cells.Where(c=>!c.HasWater&&!c.IsLake&&c.Index%127==0).Select(c=>q.AtWorldPosition(Ground(c))).First(p=>p.CanRequestExploration);
                r.wildernessCell=dry.CellId;
                var repeat=q.AtWorldPosition(dry.RequestedWorld);
                Check(dry.StableId==repeat.StableId&&dry.GroundWorld==repeat.GroundWorld,"stable wilderness identity and shared ground");
                Check(!q.AtWorldPosition(dry.RequestedWorld+Vector3.up*10).CanRequestExploration,"elevated request rejected without relocation");
                Check((repeat.Rejection&PcgLocationRejection.Bridge)==0,"dry wilderness is not treated as bridge");
                var steep=map.Cells.Where(c=>!c.HasWater&&c.Index%509==0).Select(c=>q.AtWorldPosition(Ground(c)))
                    .FirstOrDefault(p=>(p.Rejection&PcgLocationRejection.Steep)!=0);
                Check(steep!=null,"actual steep terrain rejected");
                var wet=map.Cells.First(c=>c.HasWater||c.IsLake);
                Check((q.AtWorldPosition(Ground(wet)).Rejection&PcgLocationRejection.Water)!=0,"water including ice conservatively rejected");
                var rail=boot.world.LoadFinalRail(map);var declaration=PcgBridgeInput.Read(boot.world,rail,out _);
                var invalid=Object.Instantiate(boot.exploration);
                try
                {
                    invalid.crossingsSha256="wrong";
                    bool rejected=false;
                    try{new PcgLocationQuery(service,invalid,boot.world,rail,"invalid");}catch(InvalidOperationException){rejected=true;}
                    Check(rejected,"bad bridge hash rejected before consumers");
                    invalid.crossings=new TextAsset(boot.exploration.crossings.text+"\n");invalid.crossingsSha256=PcgPlaceSource.Hash(invalid.crossings.bytes);
                    rejected=false;
                    try{new PcgLocationQuery(service,invalid,boot.world,rail,"invalid");}catch(InvalidDataException){rejected=true;}
                    Check(rejected,"self-consistent but different bridge source rejected");Object.Destroy(invalid.crossings);
                }
                finally{Object.Destroy(invalid);}
                var curve=rail.Curves[0];var points=new List<Vector3>();for(int i=0;i<curve.p.Length;i+=3)points.Add(new Vector3(curve.p[i],curve.p[i+1],curve.p[i+2]));
                var spline=new TrainRailSpline(points,curve.step,1,0,0,0);
                foreach(var bridge in declaration.crossings.Where(b=>b.kind=="bridge"))
                {
                    var position=spline.PositionAt((bridge.sStart+bridge.sEnd)*.5f);
                    Check((q.AtWorldPosition(position).Rejection&PcgLocationRejection.Bridge)!=0,"bridge arc rejected "+bridge.sStart);r.bridges++;
                    if(r.suggestions==0)
                    {
                        var suggestions=q.NearbyAvailable(position);r.suggestions=suggestions.Count;
                        Check(suggestions.All(s=>s.CanRequestExploration)&&suggestions.Select(s=>s.StableId).Distinct().Count()==suggestions.Count,"nearby candidates distinct and suitable");
                        Check((q.AtWorldPosition(position).Rejection&PcgLocationRejection.Bridge)!=0,"nearby result does not approve original bridge");
                    }
                }
                Check(r.suggestions>0,"bridge has nearby land suggestions");
                foreach(var place in map.Layout.Places)
                {
                    var result=q.AtWorldPosition(Ground(map.Cells[place.CenterCell]));
                    Check(result.Place?.PlaceId==place.PlaceId,"place metadata "+place.PlaceId);r.places++;
                }
                var site=map.Layout.Appearances.First(a=>a.zones.Length>0);var b=site.zones[0].bounds;
                service.Surface.TrySample(b.center.x,b.center.z,out float sy);
                Check((q.AtWorldPosition(service.Root.TransformPoint(new Vector3(b.center.x,sy,b.center.z))).Rejection&PcgLocationRejection.Occupied)!=0,"shared building footprint rejected");
                r.positionsUnchanged=Object.FindObjectsOfType<Transform>().All(t=>before[t.GetInstanceID()]==t.position);
                r.explorationUnchanged=map.Cells.All(c=>!service.IsExplored(service.HexOf(c.Index)));
                Check(r.positionsUnchanged&&r.explorationUnchanged,"queries do not move objects or reveal exploration");
                Check(r.places==4&&r.bridges==8,"all published places and bridge spans exercised");
                r.passed=passed.ToArray();File.WriteAllText(Path.Combine(Output,"receipt.json"),JsonUtility.ToJson(r,true));Finish(null);
            }
            catch(Exception e){Finish(e);}
        }
        static void Finish(Exception error)
        {
            SessionState.SetBool(Key,false);
            if(error!=null){Debug.LogException(error);File.WriteAllText(Path.Combine(Output,"failure.txt"),error.ToString());}
            if(SessionState.GetBool(Key+"Current",false)){
                SessionState.SetBool(Key+"Current",false);EditorApplication.ExitPlaymode();return;
            }
            EditorApplication.Exit(error==null?0:1);
        }

        static void CheckCurrent(PcgWorldBootstrap boot)
        {
            var q=boot.Locations;var service=boot.mapSystem;var map=service.Data;
            if(q==null||map.Branches.Count!=1)throw new InvalidOperationException("现役世界缺查询或粮运支线。");
            var notes=new List<string>();
            void Check(bool ok,string text){if(!ok)throw new InvalidDataException(text);notes.Add(text);}
            Vector3 Ground(MapCell cell){
                if(!service.Surface.TrySample(cell.X,cell.Z,out float y))throw new InvalidDataException("地点地表无法采样。");
                return service.Root.TransformPoint(new Vector3(cell.X,y,cell.Z));
            }
            var before=Object.FindObjectsOfType<Transform>().ToDictionary(t=>t.GetInstanceID(),t=>t.position);
            int explored=service.ExploredCount,revision=service.ExplorationRevision;
            var mask=map.Placement;
            var dry=map.Cells.Where(c=>!c.HasWater&&!c.IsLake&&c.Index%127==0)
                .Select(c=>q.AtWorldPosition(Ground(c))).First(p=>p.CanRequestExploration&&p.Place==null&&p.Settlement==null);
            var repeat=q.AtWorldPosition(dry.RequestedWorld);var hex=service.HexOf(dry.CellId);
            Check(dry.StableId==repeat.StableId&&dry.GroundWorld==repeat.GroundWorld,"野外稳定身份和同源地表一致："+dry.StableId);
            float temperature=service.GetTemperature(hex);int biome=service.GetBiome(hex);
            Check(!float.IsNaN(temperature)&&!float.IsInfinity(temperature)&&biome>=0,"野外环境可读：群落="+biome+"，气候温度="+temperature);
            foreach(string resource in service.ResourceIds)
                Check(service.GetResourceAmount(hex,resource)>=0,"资源查询 "+resource+"="+service.GetResourceAmount(hex,resource));
            foreach(var place in map.Layout.Places){
                var result=q.AtWorldPosition(Ground(map.Cells[place.CenterCell]));
                Check(result.Place?.PlaceId==place.PlaceId,"地点身份："+place.PlaceId+"，状态="+result.Place?.Status);
            }
            Check(map.Layout.Places.Count()==5,"全部五个外部地点已接入。");
            foreach(int id in map.Settlements.SiteIds){
                var result=q.AtWorldPosition(Ground(map.Cells[id]));
                Check(result.Settlement!=null,"原站镇信息可读："+id);
            }
            var branch=map.Branches.Single();
            var spline=new TrainRailSpline(branch.LocalPoints.ToArray(),branch.Document.step,1,0,0,0);
            foreach(var span in branch.BridgeSpans){
                var request=service.Root.TransformPoint(spline.PositionAt((span.x+span.y)*.5f));
                var bridge=q.AtWorldPosition(request);
                Check((bridge.Rejection&PcgLocationRejection.Bridge)!=0&&bridge.RequestedWorld==request,"支线桥拒绝原位置："+span);
                var candidates=q.NearbyAvailable(request);
                Check(candidates.All(p=>p.CanRequestExploration)&&candidates.Select(p=>p.StableId).Distinct().Count()==candidates.Count,
                    "支线桥附近建议独立且不重复："+candidates.Count+" 个；不保证步行可达。");
                Check((q.AtWorldPosition(request).Rejection&PcgLocationRejection.Bridge)!=0,"建议没有把原桥面请求改成成功。");
            }
            Check(branch.BridgeSpans.Count>0,"已检查全部现役支线桥跨："+branch.BridgeSpans.Count);
            var wet=map.Cells.First(c=>c.HasWater||c.IsLake);
            Check((q.AtWorldPosition(Ground(wet)).Rejection&PcgLocationRejection.Water)!=0,"水域/冰面拒绝。");
            Check(q.AtWorldPosition(new Vector3(1e7f,0,1e7f)).Rejection==PcgLocationRejection.OutsideMap,"越界不夹取到地图内。");
            Check(Object.FindObjectsOfType<Transform>().All(t=>before[t.GetInstanceID()]==t.position),"同步查询没有移动列车或其他对象。");
            Check(explored==service.ExploredCount&&revision==service.ExplorationRevision&&ReferenceEquals(mask,map.Placement),"同步查询没有揭雾、改变探索版本或替换净空。");
            File.WriteAllLines(Path.Combine(Output,"current.txt"),new[]{"Actual main-project Play frame="+Time.frameCount+"; scene="+EditorSceneManager.GetActiveScene().path,
                "Map-side read-only query check; not train stopping permission, pathfinding or exploration scene generation."}.Concat(notes));
        }
    }
}
