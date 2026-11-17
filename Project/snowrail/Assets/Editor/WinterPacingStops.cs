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
    internal static class WinterPacingStops
    {
        internal const string Folder=WinterPacingSiting.Folder+"/Stops";
        sealed class Fitted:IDisposable
        {
            internal PcgSettlementRailStop stop;internal GameObject root;
            internal PcgStationPlatformBuilder.Result platform;
            internal Mesh road;internal List<Bounds> zones;
            public void Dispose(){if(platform!=null)platform.Dispose();if(root)Object.DestroyImmediate(root);if(road&&!AssetDatabase.Contains(road))Object.DestroyImmediate(road);if(stop&&!AssetDatabase.Contains(stop))Object.DestroyImmediate(stop);}
        }
        [MenuItem("Snowrail/旅行节奏/拟合两镇停靠台与入镇雪路")]
        static void Create()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")throw new InvalidOperationException("请在已保存主沙盘编辑状态拟合。");
            if(Directory.Exists(Folder))throw new InvalidOperationException("停靠源已存在，保留既有结果。");
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            using var lease=new PcgGenerationAssetLease(world);
            var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);var stations=world.world.LoadStations(map,rail);
            var landscape=world.landscape.Read(map,world.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
            var surface=new MapProtectedSurface(map,world.sharedSurface,landscape.Delta);
            PcgPlacePreparation.Apply(world.places,world.world,map,surface,rail.File.pHash,stations.SourceHash,world.landscape);
            PcgBranchPreparation.Apply(world.branches,world.world,map,rail,world.landscape);
            var bridge=PcgBridgeInput.Read(world.world,rail,out _);
            var curve=rail.Curves.Single();var spline=new TrainRailSpline(PcgBranchPresentation.Points(curve).Select(p=>p-rail.RootOffset).ToArray(),curve.step,1,0,0,0);
            var fit=JsonUtility.FromJson<WinterPacingSiting.FitReceipt>(File.ReadAllText(WinterPacingSiting.Folder+"/SupplyCandidate/Fit.json"));
            var results=new List<Fitted>();
            try
            {
                results.Add(Fit("Timber",fit.anchorId,fit.anchorArc,world,map,surface,spline,rail,bridge));
                results.Add(Fit("Supply",fit.placeId,fit.newArc,world,map,surface,spline,rail,bridge));
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                foreach(var result in results)
                {
                    string dir=Folder+"/"+result.stop.name;Directory.CreateDirectory(dir);AssetDatabase.Refresh();
                    AssetDatabase.CreateAsset(result.platform.deck,dir+"/Platform.asset");AssetDatabase.CreateAsset(result.platform.supports,dir+"/Supports.asset");
                    AssetDatabase.CreateAsset(result.road,dir+"/Road.asset");
                    var prefab=PrefabUtility.SaveAsPrefabAsset(result.root,dir+"/Exterior.prefab");
                    var appearance=ScriptableObject.CreateInstance<PcgSiteAppearance>();appearance.name="Appearance";
                    appearance.centerCell=result.stop.settlementCell;appearance.prefab=prefab;
                    appearance.zones=result.zones.Select(b=>new PcgSiteZone{purpose="轨旁停靠台与入镇雪路",bounds=b}).ToArray();
                    appearance.reservedCells=PcgFootprintCells.Cover(map,result.zones.ToArray(),Array.Empty<int>());
                    AssetDatabase.CreateAsset(appearance,dir+"/Appearance.asset");result.stop.appearance=appearance;
                    AssetDatabase.CreateAsset(result.stop,dir+"/Stop.asset");
                    result.stop.name=Path.GetFileName(dir);EditorUtility.SetDirty(result.stop);
                    result.stop.Validate(world.world,rail.File.pHash,world.landscape.ContentFingerprint);
                    // The platform result disposes transient meshes only. Saved assets belong to the source now.
                    result.platform.deck=null;result.platform.supports=null;
                }
                AssetDatabase.SaveAssets();
                string output=Path.GetFullPath("../../美术/主项目集成-2026-11-13/journey-pacing/stops");Directory.CreateDirectory(output);
                File.WriteAllLines(output+"/fit.txt",results.Select(r=>$"{r.stop.name}: stop={r.stop.stopArc:F3}; span={r.stop.platformStart:F3}..{r.stop.platformEnd:F3}; access points={r.stop.accessPath.Length}; source only, awaiting scene integration"));
                Debug.Log("两镇轨旁停靠源已拟合："+string.Join("; ",results.Select(r=>$"{r.stop.name} s={r.stop.stopArc:F3}")));
            }
            finally{foreach(var result in results)result.Dispose();}
        }
        static Fitted Fit(string key,string id,float wanted,PcgWorldPresentation world,MapData map,MapProtectedSurface surface,
            TrainRailSpline spline,RailCurveSource rail,PcgBridgeInput.FileData bridges)
        {
            var place=world.places.bindings.Single(b=>b.placeId==id).appearance;
            var composition=AssetDatabase.LoadAssetAtPath<SettlementComposition>("Assets/Art/WinterAdditionalTowns/"+key+"/Site/Composition.asset");
            var site=PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(place.prefab));
            try
            {
                site.transform.position=place.position;
                var buildings=site.GetComponentsInChildren<Renderer>(true).Where(r=>{
                    for(var t=r.transform;t&&t!=site.transform;t=t.parent)if(t.name=="Paths and stepped approaches")return false;return true;
                }).Select(r=>{var b=r.bounds;b.Expand(new Vector3(1.6f,0,1.6f));return b;}).ToList();
                buildings.AddRange(map.Layout.Appearances.Where(a=>a!=place).SelectMany(a=>a.zones.Select(z=>z.bounds)));
                // Disused tracks can be crossed on dry ground; they are not a continuous building wall.
                var abandoned=(world.abandonedRails??Array.Empty<PcgAbandonedRailProfile>()).Where(p=>p&&p.enabled).Select(p=>p.Read()).ToArray();
                foreach(var line in abandoned)
                {
                    float s=0;
                    for(int j=1;j<line.worldPoints.Length;j++)
                    {
                        var a=line.worldPoints[j-1]-line.rootOffset;var b=line.worldPoints[j]-line.rootOffset;float end=s+Vector3.Distance(a,b);
                        if(line.bridgeSpans.Any(span=>span.x<=end&&span.y>=s)){var box=new Bounds(a,Vector3.zero);box.Encapsulate(b);box.Expand(new Vector3(6,0,6));buildings.Add(box);}s=end;
                    }
                }
                var endpoints=composition.lanes.SelectMany(l=>new[]{l.points.First(),l.points.Last()})
                    .Select(p=>place.position+new Vector3(p.x,0,p.y)).Distinct().ToArray();
                string reason="无候选";
                foreach(float delta in new[]{0f,4,-4,8,-8,12,-12,16,-16,20,-20,24,-24})
                {
                    var result=new Fitted();
                    try
                    {
                        float arc=wanted+delta;var profile=world.stationPlatform;var cars=world.normalJourney.cars;
                        float start=arc-(cars.carCount-1)*cars.carSpacing-cars.length*.6f,end=arc+cars.length*.6f;
                        if(bridges.crossings.Any(b=>b.kind=="bridge"&&b.sEnd>=start-4&&b.sStart<=end+4))continue;
                        var at=spline.PositionAt(arc);var forward=spline.PositionAt(arc+.2f)-spline.PositionAt(arc-.2f);forward.y=0;
                        var right=Vector3.Cross(Vector3.up,forward).normalized;int side=Vector3.Dot(place.position-at,right)>=0?1:-1;
                        result.platform=PcgStationPlatformBuilder.Build(map,spline,start,end,side,rail.RailTopOffset,profile,surface);
                        result.root=new GameObject(key+"轨旁停靠点与雪路");result.platform.root.transform.SetParent(result.root.transform,false);
                        result.zones=new List<Bounds>(result.platform.footprints);
                        int middle=result.platform.outer.Length/2;var lip=result.platform.outer[middle];
                        var away=(result.platform.outer[middle]-result.platform.inner[middle]).normalized;
                        var rampEnd=lip+away*3;float ground=SettlementCompositionBaker.Height(map,rampEnd.x,rampEnd.z,surface)+.07f;
                        if(Mathf.Abs(lip.y-ground)>1.3f)throw new InvalidDataException("站台外坡过大");rampEnd.y=ground;
                        var road=FindPath(map,surface,rampEnd,endpoints,buildings);
                        if(road==null)throw new InvalidDataException("没有避水、避建筑的入镇路");
                        road.Insert(0,rampEnd);road.Insert(0,lip);
                        result.road=Road(map,surface,road,result.zones,abandoned);
                        WinterPackedSnowLanes.SetCoordinates(result.road,road);
                        PcgStationPlatformBuilder.AddMesh(result.root.transform,result.road,WinterPackedSnowLanes.Material());
                        result.stop=ScriptableObject.CreateInstance<PcgSettlementRailStop>();var stop=result.stop;stop.name=key;
                        stop.world=world.world;stop.places=world.places;stop.placeId=id;stop.stationId=id+"-rail-stop";stop.pathId=rail.Curves.Single().pathId;
                        stop.displayName=key=="Timber"?"林材镇停靠点":"补给镇停靠点";
                        stop.terrainRevision=world.world.mapSource.Revision;stop.curveHash=rail.File.pHash;stop.landscapeFingerprint=world.landscape.ContentFingerprint;
                        stop.settlementCell=place.centerCell;stop.settlementPosition=place.position;stop.stopArc=arc;
                        stop.platformStart=start;stop.platformEnd=end;stop.floorAboveRail=profile.FloorAboveRail;stop.accessPath=road.ToArray();
                        Debug.Log($"{key} 已拟合轨旁台和入镇路：s={arc:F3}, points={road.Count}");
                        return result;
                    }
                    catch(Exception e){reason=e.Message;Debug.Log($"{key} 停靠候选偏移 {delta}: {reason}");result.Dispose();}
                }
                throw new InvalidOperationException(key+" 停靠点拟合失败："+reason);
            }
            finally{PrefabUtility.UnloadPrefabContents(site);}
        }
        static bool Inside(Bounds b,Vector3 p)=>p.x>=b.min.x&&p.x<=b.max.x&&p.z>=b.min.z&&p.z<=b.max.z;
        static List<Vector3> FindPath(MapData map,MapProtectedSurface surface,Vector3 start,Vector3[] targets,List<Bounds> blockers)
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            int from=SettlementCompositionBaker.CellAt(map,start.x,start.z).Index;
            var area=new Bounds(start,Vector3.zero);foreach(var target in targets)area.Encapsulate(target);area.Expand(new Vector3(160,0,160));
            blockers=blockers.Where(b=>b.max.x>=area.min.x&&b.min.x<=area.max.x&&b.max.z>=area.min.z&&b.min.z<=area.max.z).ToList();
            var ground=new Dictionary<int,Vector3>();
            Vector3 At(int id){if(!ground.TryGetValue(id,out var p)){var c=map.Cells[id];p=new Vector3(c.X,SettlementCompositionBaker.Height(map,c.X,c.Z,surface)+.07f,c.Z);ground[id]=p;}return p;}
            bool Clear(Vector3 p){var c=SettlementCompositionBaker.CellAt(map,p.x,p.z);return !c.HasWater&&!c.IsLake&&map.Placement.RailDistance(p.x,p.z,5)>2.8f&&!blockers.Any(b=>Inside(b,p));}
            bool Segment(Vector3 a,Vector3 b){int count=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/.6f));for(int i=0;i<=count;i++)if(!Clear(Vector3.Lerp(a,b,i/(float)count)))return false;return true;}
            if(!Segment(start,At(from)))throw new InvalidDataException($"站台外侧到首个六边格受阻：start={start}, first={At(from)}");
            var goals=new Dictionary<int,Vector3>();
            foreach(var target in targets){var p=target;p.y=SettlementCompositionBaker.Height(map,p.x,p.z,surface)+.07f;
                int id=SettlementCompositionBaker.CellAt(map,p.x,p.z).Index;if(Segment(At(id),p))goals[id]=p;}
            if(goals.Count==0)throw new InvalidDataException("镇内街道入口被建筑或地形阻挡");
            float Estimate(Vector3 p)=>goals.Values.Min(g=>Vector3.Distance(p,g));
            var open=new SortedSet<(float cost,int id)>();var costs=new Dictionary<int,float>{{from,0}};var previous=new Dictionary<int,int>();
            var closed=new HashSet<int>();open.Add((Estimate(At(from)),from));
            float reach=goals.Values.Max(g=>Vector3.Distance(start,g))+80;
            while(open.Count>0&&closed.Count<12000&&timer.Elapsed.TotalSeconds<3)
            {
                var first=open.Min;open.Remove(first);int id=first.id;if(!closed.Add(id))continue;
                if(goals.TryGetValue(id,out var target)){var path=new List<Vector3>{target};while(id!=from){path.Add(At(id));id=previous[id];}path.Add(At(from));path.Reverse();return path;}
                foreach(int next in map.Cells[id].Neighbours)
                {
                    if(closed.Contains(next))continue;var a=At(id);var b=At(next);
                    if(Vector3.Distance(b,start)>reach||Mathf.Abs(b.y-a.y)>.8f||!Segment(a,b))continue;
                    float cost=costs[id]+Vector3.Distance(a,b)+Mathf.Abs(b.y-a.y)*5;
                    if(costs.TryGetValue(next,out float old)&&old<=cost)continue;
                    costs[next]=cost;previous[next]=id;open.Add((cost+Estimate(b),next));
                }
            }
            throw new InvalidDataException($"入镇搜索未接通：visited={closed.Count}, remaining={open.Count}, seconds={timer.Elapsed.TotalSeconds:F2}, blockers={blockers.Count}");
        }
        static Mesh Road(MapData map,MapProtectedSurface surface,List<Vector3> path,List<Bounds> zones,PcgAbandonedRailDocument[] abandoned)
        {
            var mesh=new MeshBuilder();
            var nearby=new List<(Vector3 a,Vector3 b,float top)>();var region=new Bounds(path[0],Vector3.zero);foreach(var p in path)region.Encapsulate(p);region.Expand(new Vector3(8,0,8));
            foreach(var rail in abandoned)
            {
                float arc=0;
                for(int j=1;j<rail.worldPoints.Length;j++)
                {
                    var a=rail.worldPoints[j-1]-rail.rootOffset;var b=rail.worldPoints[j]-rail.rootOffset;float end=arc+Vector3.Distance(a,b);
                    bool bridge=rail.bridgeSpans.Any(s=>s.x<=end&&s.y>=arc);arc=end;
                    if(bridge)continue;
                    if(Inside(region,a)||Inside(region,b))nearby.Add((a,b,rail.railTopOffset));
                }
            }
            float RoadHeight(Vector3 p)
            {
                float ground=SettlementCompositionBaker.Height(map,p.x,p.z,surface)+.065f,top=ground;
                foreach(var rail in nearby)
                {
                    var a=new Vector2(rail.a.x,rail.a.z);var d=new Vector2(rail.b.x-rail.a.x,rail.b.z-rail.a.z);
                    float t=Mathf.Clamp01(Vector2.Dot(new Vector2(p.x,p.z)-a,d)/Mathf.Max(.000001f,d.sqrMagnitude));
                    float distance=Vector2.Distance(new Vector2(p.x,p.z),a+d*t);if(distance>=3.5f)continue;
                    float deck=Mathf.Lerp(rail.a.y,rail.b.y,t)+rail.top+.04f;
                    if(deck-ground>.65f)throw new InvalidDataException("入镇路遇到高路堤，不能当作平交步道");
                    top=Mathf.Max(top,Mathf.Lerp(ground,deck,1-Mathf.InverseLerp(1.4f,3.5f,distance)));
                }
                return top;
            }
            for(int i=1;i<path.Count;i++)
            {
                var a=path[i-1];var b=path[i];var forward=b-a;forward.y=0;if(forward.sqrMagnitude<.001f)continue;
                var side=Vector3.Cross(Vector3.up,forward.normalized)*.65f;int samples=Mathf.Max(1,Mathf.CeilToInt(forward.magnitude/.65f));
                for(int k=0;k<samples;k++)
                {
                    var p=Vector3.Lerp(a,b,k/(float)samples);var q=Vector3.Lerp(a,b,(k+1f)/samples);
                    var corners=new[]{p-side,p+side,q+side,q-side};
                    foreach(var corner in corners){var cell=SettlementCompositionBaker.CellAt(map,corner.x,corner.z);if(cell.HasWater||cell.IsLake)throw new InvalidDataException("入镇路边缘跨水");}
                    if(i>1)for(int c=0;c<4;c++)corners[c].y=RoadHeight(corners[c]);
                    PcgStationPlatformBuilder.Prism(mesh,corners[0],corners[1],corners[2],corners[3],.08f);
                }
                var box=new Bounds(a,Vector3.zero);box.Encapsulate(b);box.Expand(new Vector3(1.8f,.4f,1.8f));zones.Add(box);
            }
            return mesh.ToMesh("入镇雪路（沿六边格）");
        }
    }
}
