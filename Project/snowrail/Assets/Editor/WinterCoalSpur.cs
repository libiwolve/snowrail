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
    internal static class WinterCoalSpur
    {
        const string Art="Assets/Art/WinterCoalSpur";
        const string Site="Assets/Art/WinterRuralTemplates/CoalWorkersVillage/Site";
        static string Output=>Path.GetFullPath("../../美术/主项目集成-2026-11-14/coal-spur");
        static PcgWorldPresentation World=>AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
        static void RequireScene()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||EditorSceneManager.sceneCount!=1||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在单个已保存主沙盘规划煤村支线。");
        }
        [MenuItem("Snowrail/聚落与沿线/规划并建立煤村运煤岔线")]
        static void Create()=>Create(false);
        static void Create(bool replace)
        {
            RequireScene();Directory.CreateDirectory(Art);Directory.CreateDirectory(Output);AssetDatabase.Refresh();
            var existing=AssetDatabase.LoadAssetAtPath<PcgAbandonedRailProfile>(Art+"/Profile.asset");
            if(existing&&!replace)throw new InvalidOperationException("煤村支线源已存在，保留已有成果，请执行场景接入。");
            var world=World;var plan=AssetDatabase.LoadAssetAtPath<PcgIndustrialSpurPlan>(Art+"/Plan.asset");
            if(!plan)
            {
                var site=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(Site+"/Appearance.asset");
                plan=ScriptableObject.CreateInstance<PcgIndustrialSpurPlan>();plan.destination=site;plan.terrainRevision=world.world.mapSource.Revision;
                plan.terminalOffset=new Vector2(0,site.zones.Min(z=>z.bounds.min.z)-site.position.z-6);
                plan.terminalHeading=Vector2.up;plan.terminalFill=.15f;
                plan.Validate();AssetDatabase.CreateAsset(plan,Art+"/Plan.asset");AssetDatabase.SaveAssets();
            }
            plan.Validate();if(plan.terrainRevision!=world.world.mapSource.Revision)throw new InvalidOperationException("煤村支线选址与现役地图不同。");EditorUtility.SetDirty(plan);AssetDatabase.SaveAssets();
            string output=Output+"/plan-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");Directory.CreateDirectory(output);
            var progress=new WinterMilitaryRailRoute.Progress(output);var attempts=new List<string>();
            try
            {
                progress.Stage("读取煤村与现役共同地表");
                var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);var stations=world.world.LoadStations(map,rail);
                var landscape=world.landscape.Read(map,world.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                var surface=new MapProtectedSurface(map,world.sharedSurface,landscape.Delta);
                PcgPlacePreparation.Apply(world.places,world.world,map,surface,rail.File.pHash,stations.SourceHash,world.landscape);
                PcgBranchPreparation.Apply(world.branches,world.world,map,rail,world.landscape);
                var trunk=rail.Curves.Single(c=>c.group=="trunk");var spline=new TrainRailSpline(PcgBranchPresentation.Points(trunk),trunk.step,1,0,0,0);
                var end=plan.destination.position+new Vector3(plan.terminalOffset.x,0,plan.terminalOffset.y);
                float half=Mathf.Max(1.2f,world.railSurface.HalfWidth+.5f,world.railEngineering.roadbedFootHalfWidth+.8f,world.railEngineering.deckHalfWidth);
                if(!surface.TrySample(end.x,end.z,out float ground))throw new InvalidOperationException("煤场外终点不在地表。");
                for(int i=0;i<16;i++)
                {
                    var at=end+new Vector3(Mathf.Cos(i*Mathf.PI/8),0,Mathf.Sin(i*Mathf.PI/8))*half;
                    if(!surface.TrySample(at.x,at.z,out float y))throw new InvalidOperationException("煤场终点肩部无地表。");ground=Mathf.Max(ground,y);
                }
                end.y=ground+plan.terminalFill+world.railSurface.sleeperHeight+world.railSurface.railHeight+.02f-rail.RailTopOffset;
                var endpoint=new WinterMilitaryRailRoute.Endpoint{appearancePath=Site+"/Appearance.asset",localOffset=new Vector3(plan.terminalOffset.x,0,plan.terminalOffset.y),
                    world=end+rail.RootOffset,tangent=new Vector3(plan.terminalHeading.x,0,plan.terminalHeading.y).normalized,surfaceHeight=ground+rail.RootOffset.y,railTopHeight=end.y+rail.RootOffset.y+rail.RailTopOffset};
                var obstacles=world.abandonedRails.Where(p=>p&&p.enabled).SelectMany(p=>p.appearance.zones.Select(z=>z.bounds))
                    .Concat(world.settlementStops.SelectMany(p=>p.appearance.zones.Select(z=>z.bounds))).ToList();
                foreach(var layer in Object.FindObjectsOfType<PcgHumanTraceLayer>())foreach(var r in layer.GetComponentsInChildren<Renderer>())
                {var b=r.bounds;b.center-=rail.RootOffset;obstacles.Add(b);}
                foreach(var layer in Object.FindObjectsOfType<PcgFishingRemainsLayer>())foreach(var r in layer.GetComponentsInChildren<Renderer>())
                {var b=r.bounds;b.center-=rail.RootOffset;obstacles.Add(b);}
                if(existing)obstacles.RemoveAll(b=>existing.appearance.zones.Any(z=>z.bounds==b));
                var planner=new WinterMilitaryRailRoute.Planner(world,map,surface,rail,trunk.pathId,plan.destination,end,progress,obstacles,plan.terminalHeading);
                foreach(float arc in plan.junctionArcs)
                {
                    if(arc<80||arc>spline.Length-80)continue;
                    var start=spline.PositionAt(arc);var tangent=(spline.PositionAt(arc+.2f)-spline.PositionAt(arc-.2f)).normalized;
                    int direction=Vector3.Dot(tangent,end+rail.RootOffset-start)>=0?1:-1;tangent*=direction;
                    var junction=new WinterMilitaryRailRoute.Junction{pathId=trunk.pathId,sArc=arc,world=start,tangent=tangent,direction=direction};planner.junction=junction;
                    try
                    {
                        var points=planner.Find();var report=new WinterMilitaryRailRoute.RouteDocument
                        {
                            schema="snowrail-industrial-spur-proposal-v1",rootOffset=rail.RootOffset,railTopOffset=rail.RailTopOffset,
                            terrainRevision=world.world.mapSource.Revision,landscapeFingerprint=world.landscape.ContentFingerprint,
                            sharedSurfaceFingerprint=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(world.sharedSurface)).ToString(),
                            curvePointsHash=rail.File.pHash,curveFileSha256=PcgGenerationFingerprint.HashFile(Path.Combine(Application.streamingAssetsPath,world.world.curveFile)),
                            stationHash=stations.SourceHash,placeFingerprint=world.places.ContentFingerprint,branchFingerprint=PcgBranchPreparation.ContentFingerprint(world.branches),
                            junction=junction,endpoint=endpoint,worldPoints=points.Select(p=>p+rail.RootOffset).ToArray(),corridorHalfWidth=half,
                            scope="Coal village industrial exterior. Exact main-line junction, shared surface and segmented clearance. No operational route, station, train logic or extra coal resources."
                        };
                        planner.Validate(points,report);report.endpoint.tangent=(points.Last()-points[points.Count-2]).normalized;
                        File.WriteAllText(output+"/route-proposal.json",JsonUtility.ToJson(report,true));
                        progress.Stage("生成煤村轨道、路基与短桥外观");
                        string model=existing ? Art+"/Model-"+DateTime.Now.ToString("yyyyMMdd-HHmmss") : Art+"/Model";
                        var appearance=WinterMilitaryRailModels.Build(report.worldPoints,rail.RootOffset,rail.RailTopOffset,world,surface,model,report.bridgeSpans);
                        AddBuffer(appearance,report,world);
                        File.Copy(output+"/route-proposal.json",Art+"/Route.json",replace);AssetDatabase.ImportAsset(Art+"/Route.json",ImportAssetOptions.ForceSynchronousImport);
                        var profile=existing ? existing : ScriptableObject.CreateInstance<PcgAbandonedRailProfile>();profile.name="煤村旧运煤支线";
                        profile.routeDocument=AssetDatabase.LoadAssetAtPath<TextAsset>(Art+"/Route.json");profile.expectedRouteSha256=PcgPlaceSource.Hash(profile.routeDocument.bytes);
                        profile.appearance=appearance;profile.railSurface=AssetDatabase.LoadAssetAtPath<PcgRailSurfaceProfile>(model+"/RailSurface.asset");
                        profile.industrialPlan=plan;profile.expectedIndustrialPlanHash=plan.ContentFingerprint;profile.Read();if(!existing)AssetDatabase.CreateAsset(profile,Art+"/Profile.asset");
                        profile.name="煤村旧运煤支线";EditorUtility.SetDirty(profile);
                        var previous=world.abandonedRails;world.abandonedRails=existing ? previous : previous.Concat(new[]{profile}).ToArray();
                        try{PcgAbandonedRailBuilder.Validate(world,rail);}catch{world.abandonedRails=previous;throw;}
                        EditorUtility.SetDirty(world);AssetDatabase.SaveAssets();
                        attempts.Add("SUCCESS arc="+arc+"; length="+report.lengthMeters+"; bridges="+report.bridgeSpans.Length);
                        File.WriteAllLines(output+"/applied.txt",attempts);Debug.Log("煤村运煤岔线源已接主配方："+output);return;
                    }
                    catch(InvalidOperationException error)
                    {
                        attempts.Add("arc="+arc+": "+error.Message);File.WriteAllLines(output+"/attempts.txt",attempts);
                        if(!existing&&Directory.Exists(Art+"/Model"))throw; // Preserve partially produced source; do not overwrite it with another candidate.
                    }
                }
                throw new InvalidOperationException("指定煤村岔位尚未找到可用走廊，保留候选记录。");
            }
            catch(Exception error){File.WriteAllText(output+"/failed.txt",error.ToString());throw;}
            finally{EditorUtility.ClearProgressBar();}
        }
        static void AddBuffer(PcgSiteAppearance appearance,WinterMilitaryRailRoute.RouteDocument route,PcgWorldPresentation world)
        {
            string path=AssetDatabase.GetAssetPath(appearance.prefab);var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Buffer.mat");
                if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="煤场旧挡车木"};material.SetColor("_BaseColor",new Color(.31f,.27f,.23f));AssetDatabase.CreateAsset(material,Art+"/Buffer.mat");}
                var heading=route.endpoint.tangent;heading.y=0;heading.Normalize();var at=route.endpoint.world-route.rootOffset-heading*.8f;
                at.y+=route.railTopOffset-world.railSurface.railHeight-world.railSurface.sleeperHeight;
                var host=new GameObject("煤场尽端旧挡车木");host.transform.SetParent(root.transform,false);host.transform.SetLocalPositionAndRotation(at,Quaternion.LookRotation(heading));
                void Box(string name,Vector3 p,Vector3 size)
                {
                    var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(host.transform,false);go.transform.localPosition=p;go.transform.localScale=size;
                    Object.DestroyImmediate(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=material;
                }
                float w=world.railSurface.HalfWidth;
                foreach(float x in new[]{-w*.65f,w*.65f})Box("旧支撑",new Vector3(x,.22f,0),new Vector3(.10f,.48f,.12f));
                Box("挡车横木",new Vector3(0,.42f,-.02f),new Vector3(w*1.8f,.16f,.16f));
                var b=SettlementCompositionBaker.BoundsOf(host);
                // A small object may span two adjacent clearance segments; test their union.
                int nx=Mathf.Max(1,Mathf.CeilToInt(b.size.x/.05f)),nz=Mathf.Max(1,Mathf.CeilToInt(b.size.z/.05f));
                for(int ix=0;ix<=nx;ix++)for(int iz=0;iz<=nz;iz++)
                {
                    float x=Mathf.Lerp(b.min.x,b.max.x,ix/(float)nx),z=Mathf.Lerp(b.min.z,b.max.z,iz/(float)nz);
                    if(!appearance.zones.Any(zone=>x>=zone.bounds.min.x&&x<=zone.bounds.max.x&&z>=zone.bounds.min.z&&z<=zone.bounds.max.z))
                        throw new InvalidOperationException($"挡车木超出分段轨道净空：XZ=({x},{z}), bounds={b}。");
                }
                if(!PrefabUtility.SaveAsPrefabAsset(root,path))throw new IOException(path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        [MenuItem("Snowrail/聚落与沿线/将煤村运煤岔线接入现役沙盘")]
        static void Apply()=>WinterMilitaryRailIntegration.ApplyScenes();
        [MenuItem("Snowrail/聚落与沿线/查看煤村运煤岔线")]
        static void Capture()
        {
            RequireScene();var profile=AssetDatabase.LoadAssetAtPath<PcgAbandonedRailProfile>(Art+"/Profile.asset");if(!profile)throw new InvalidOperationException("先建立煤村线。");var route=profile.Read();
            if(!Object.FindObjectsOfType<PcgAbandonedRailLayer>().Any(p=>p.profile==profile&&p.routeSha256==profile.expectedRouteSha256))throw new InvalidOperationException("煤村线尚未接入场景。");
            var go=new GameObject("临时煤村支线取景"){hideFlags=HideFlags.HideAndDontSave};string previous=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");Directory.CreateDirectory(Output+"/views");
            try
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",Output+"/views");var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;var chunks=Object.FindObjectsOfType<MapStreamChunk>();
                var j=route.junction.world;var heading=route.junction.tangent;heading.y=0;heading.Normalize();var side=Vector3.Cross(Vector3.up,heading);
                WinterTeamViews.Close(cam,chunks,"coal-junction",j-heading*24+side*23+Vector3.up*28,j+heading*9,58);
                var end=route.endpoint.world;WinterTeamViews.Close(cam,chunks,"coal-yard",end+new Vector3(34,30,-26),end+Vector3.left*13,58);
                var b=new Bounds(route.worldPoints[0],Vector3.zero);foreach(var p in route.worldPoints)b.Encapsulate(p);float span=Mathf.Max(b.size.x,b.size.z);
                WinterTeamViews.Close(cam,chunks,"coal-route",b.center+new Vector3(span*.35f,span*.8f,-span*.45f),b.center,60);
            }
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",previous);Object.DestroyImmediate(go);}
        }
    }
}
