using System;
using System.IO;
using System.Linq;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterGrainDepotScene
    {
        const string Art="Assets/Art/WinterGrainDepotV02";
        const string Local="Assets/LocalWinterGrainDepotV02";
        public const string ScenePath=Local+"/FoodBasinLoadingYard.unity";
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
        [Serializable] sealed class CurveData { public float[] p; }
        [Serializable] sealed class CurveDocument { public CurveData curve; }
        [Serializable] sealed class Receipt
        {
            public string scope="Saved farm plus grain-loading exterior. Complete Request/Layout/ArtKit/Composition/Appearance source assets. Proposed branch alignment only reserves clearance; no operating station or branch rails claimed.";
            public string sourceSceneHash,appearanceGuid,curveHash;
            public Vector3 depotPosition,terminalProposal;
            public float depotYaw,usableLoadingLengthM=12;
            public int modules,reservedCells,removedTrees;
            public bool savedReopened,sourceUnchanged,oldModulesPreserved;
        }
        public static void Build()
        {
            try
            {
                if(Directory.Exists(Art)||Directory.Exists(Local))throw new IOException("装粮场目录已存在，保留现场。");
                var source=WinterBasinFreightPass.ScenePath;var report=new Receipt{sourceSceneHash=PcgGenerationFingerprint.HashFile(source)};
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterLandscapeSource.Presentation);
                using(var lease=new PcgGenerationAssetLease(p))
                {
                    var scene=EditorSceneManager.OpenScene(source);PcgSavedWorldScene.Verify(scene);
                    var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
                    var delta=File.ReadLines("Assets/Art/WinterFoodFreightPassV02/delta.csv").Skip(1).Where(s=>!string.IsNullOrWhiteSpace(s)).Select(s=>s.Split(','))
                        .ToDictionary(a=>int.Parse(a[0]),a=>float.Parse(a[1],CultureInfo.InvariantCulture));
                    var surface=new MapProtectedSurface(map,p.sharedSurface,delta);
                    PcgPlacePreparation.Apply(p.places,p.world,map,surface,rail.File.pHash,stations.SourceHash,p.landscape);
                    var old=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(WinterFoodSanctuaryAssets.Folder+"/Placed/Appearance.asset");
                    var request=Object.Instantiate(AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>(WinterFoodSanctuaryAssets.Folder+"/Placed/Request.asset"));
                    request.layout=Object.Instantiate(request.layout);request.art=Object.Instantiate(request.art);request.definition=Object.Instantiate(request.definition);
                    var previous=SettlementRecipeGenerator.Generate(request);
                    Directory.CreateDirectory(Art);Directory.CreateDirectory(Local);AssetDatabase.Refresh();
                    var depot=WinterGrainDepotModels.Build(Art+"/Modules");
                    var input=Environment.GetEnvironmentVariable("SNOWRAIL_BRANCH_INPUT");var curve=JsonUtility.FromJson<CurveDocument>(File.ReadAllText(input)).curve.p;
                    File.Copy(input,Art+"/terminal-alignment-proposed.json",false);report.curveHash=PcgGenerationFingerprint.HashFile(input);
                    var rootOffset=p.world.mapSource.RootOffset;
                    Vector3 Point(int i)=>new Vector3(curve[3*i],curve[3*i+1],curve[3*i+2])-rootOffset;
                    var terminal=Point(0);var forward=Point(8)-terminal;forward.y=0;forward.Normalize();
                    var side=Vector3.Cross(Vector3.up,forward).normalized;if(Vector3.Dot(old.position-terminal,side)<0)side=-side;
                    // Local -X is the unloading edge, so keep it facing the proposed rail centreline.
                    var modelForward=Vector3.Cross(side,Vector3.up);float yaw=Quaternion.LookRotation(modelForward).eulerAngles.y;
                    Vector3 at=Vector3.zero;bool found=false;
                    var ghost=Object.Instantiate(depot);
                    try
                    {
                        foreach(float along in new[]{6f,8f,4f,10f})foreach(float lateral in new[]{3.5f,4.5f,5.5f,6.5f})
                        {
                            var candidate=terminal+forward*along+side*lateral;candidate.y=0;
                            ghost.transform.SetPositionAndRotation(candidate,Quaternion.Euler(0,yaw,0));var bounds=SettlementCompositionBaker.BoundsOf(ghost);bounds.Expand(new Vector3(.8f,0,.8f));
                            var ids=PcgFootprintCells.Cover(map,new[]{bounds},new int[0]);
                            if(ids.Any(id=>map.Cells[id].HasWater||map.Cells[id].IsLake||map.Placement.Blocks(map.Cells[id].X,map.Cells[id].Z)))continue;
                            if(old.zones.Any(z=>Overlaps(bounds,z.bounds)))continue;
                            float low=float.PositiveInfinity,high=float.NegativeInfinity;
                            foreach(int id in ids){var cell=map.Cells[id];surface.TrySample(cell.X,cell.Z,out float y);low=Mathf.Min(low,y);high=Mathf.Max(high,y);}
                            if(high-low>1.05f)continue;
                            at=candidate;found=true;break;
                        }
                    }
                    finally{Object.DestroyImmediate(ghost);}
                    if(!found)throw new InvalidOperationException("实际干地与农棚净空中找不到12m装粮台，未强行压水。");
                    var offset=at-old.position;
                    foreach(var row in request.layout.rows.Where(r=>r.facility==SettlementFacility.Warehouse))row.moduleId="store";
                    request.art.modules=request.art.modules.Concat(new[]{new SettlementArtModule{id="grain-loading",facility=SettlementFacility.Warehouse,prefab=depot,clearanceSlices=12}}).ToArray();
                    request.layout.rows=request.layout.rows.Concat(new[]{new SettlementPlotRow{id="loading",district="粮食外运",facility=SettlementFacility.Warehouse,moduleId="grain-loading",start=new Vector2(offset.x,offset.z),end=new Vector2(offset.x,offset.z),capacity=1,facing=yaw}}).ToArray();
                    var count=request.definition.facilities.Single(f=>f.facility==SettlementFacility.Warehouse);count.count++;
                    request.definition.notes+=" Grain-loading apron added outside the farm; proposed rail endpoint, no operational station/production simulation.";
                    var laneStart=at+side*1.9f;var laneBend=at+side*5;var laneEnd=old.position+new Vector3(-28,0,-22);
                    var lane=new SettlementLane{name="粮仓装运步道",width=1.4f,points=new[]{new Vector2(laneStart.x-old.position.x,laneStart.z-old.position.z),new Vector2(laneBend.x-old.position.x,laneBend.z-old.position.z),new Vector2(laneEnd.x-old.position.x,laneEnd.z-old.position.z)}};
                    request.layout.lanes=request.layout.lanes.Concat(new[]{lane}).ToArray();
                    var composition=SettlementRecipeGenerator.Generate(request);
                    report.oldModulesPreserved=previous.modules.All(a=>composition.modules.Any(b=>b.name==a.name&&b.prefab==a.prefab&&b.offset==a.offset&&b.yaw==a.yaw));
                    Object.DestroyImmediate(previous);if(!report.oldModulesPreserved)throw new Exception("货场添加改变了原25模块，拒绝保存。");
                    var fitted=SettlementCompositionBaker.Build(composition,map,surface);
                    try
                    {
                        var zones=fitted.footprints.Select(b=>new PcgSiteZone{purpose="农区、粮仓、装粮台与接入步道",bounds=b}).ToArray();
                        for(int i=0;i<curve.Length/3;i++)
                        {
                            var point=Point(i);
                            if(zones.Any(z=>point.x>=z.bounds.min.x-.4f&&point.x<=z.bounds.max.x+.4f&&point.z>=z.bounds.min.z-.4f&&point.z<=z.bounds.max.z+.4f))
                                throw new Exception("新农区/货场净空碰到候选轨道，采样="+i);
                        }
                        var ids=PcgFootprintCells.Cover(map,zones.Select(z=>z.bounds),new[]{old.centerCell});
                        if(ids.Any(id=>map.Cells[id].HasWater||map.Cells[id].IsLake||map.Placement.Blocks(map.Cells[id].X,map.Cells[id].Z)))throw new Exception("实际货场/步道占水或已有保护范围，拒绝保存。");
                        var origin=fitted.root.transform.position;fitted.root.transform.position=Vector3.zero;
                        var prefab=PrefabUtility.SaveAsPrefabAsset(fitted.root,Art+"/FarmWithGrainLoading.prefab");
                        var appearance=ScriptableObject.CreateInstance<PcgSiteAppearance>();appearance.centerCell=old.centerCell;appearance.prefab=prefab;appearance.position=origin;appearance.zones=zones;appearance.reservedCells=ids;
                        AssetDatabase.CreateAsset(request.definition,Art+"/Definition.asset");AssetDatabase.CreateAsset(request.layout,Art+"/Layout.asset");AssetDatabase.CreateAsset(request.art,Art+"/ArtKit.asset");
                        AssetDatabase.CreateAsset(request,Art+"/Request.asset");AssetDatabase.CreateAsset(composition,Art+"/Composition.asset");AssetDatabase.CreateAsset(appearance,Art+"/Appearance.asset");
                        var oldLayer=Object.FindObjectsOfType<PcgSettlementExteriorLayer>().Single(l=>l.appearances.Contains(old));
                        Object.DestroyImmediate(oldLayer.gameObject);
                        var go=new GameObject("粮食盆地_装运场候选");go.transform.position=rootOffset;
                        var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,go.transform);instance.transform.localPosition=origin;
                        var layer=go.AddComponent<PcgSettlementExteriorLayer>();layer.revision=p.world.mapSource.Revision;layer.requests=new[]{request};layer.appearances=new[]{appearance};
                        report.removedTrees=PcgSiteForestExclusion.Apply(new[]{appearance},Local+"/Forest","WinterGrainDepotV02/Forest");
                        report.appearanceGuid=AssetDatabase.AssetPathToGUID(Art+"/Appearance.asset");report.modules=composition.modules.Length;report.reservedCells=ids.Length;
                        report.depotPosition=origin+composition.modules.Single(m=>m.name=="loading/0").offset;surface.TrySample(at.x,at.z,out float y);report.depotPosition.y=y;
                        report.depotYaw=yaw;report.terminalProposal=terminal;
                        File.WriteAllLines(Path.Combine(Output,"grounding.txt"),fitted.notes);AssetDatabase.SaveAssets();
                        if(!EditorSceneManager.SaveScene(scene,ScenePath,true))throw new IOException("装粮场场景保存失败。");
                        EditorSceneManager.OpenScene(ScenePath);PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());
                        report.savedReopened=Object.FindObjectsOfType<PcgSettlementExteriorLayer>().Any(l=>l.appearances.Contains(appearance));
                    }
                    finally{Object.DestroyImmediate(fitted.root);}
                    report.sourceUnchanged=PcgGenerationFingerprint.HashFile(source)==report.sourceSceneHash;
                    if(!report.savedReopened||!report.sourceUnchanged)throw new Exception("重开或原场景保护失败。");
                    var cam=Camera.main;var chunks=Object.FindObjectsOfType<MapStreamChunk>();var target=report.depotPosition+rootOffset;
                    WinterTeamViews.Close(cam,chunks,"loading-yard",target+new Vector3(-19,12,-22),target+Vector3.up,54);
                    WinterTeamViews.Close(cam,chunks,"farm-and-yard",old.position+rootOffset+new Vector3(-64,48,-72),old.position+rootOffset,56);
                    File.WriteAllText(Path.Combine(Output,"receipt.json"),JsonUtility.ToJson(report,true));
                }
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static bool Overlaps(Bounds a,Bounds b)=>a.min.x<b.max.x&&a.max.x>b.min.x&&a.min.z<b.max.z&&a.max.z>b.min.z;
        [MenuItem("Snowrail/聚落/打开粮食盆地装粮场")]
        public static void Open(){if(!Application.isPlaying&&EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);}
    }
}
