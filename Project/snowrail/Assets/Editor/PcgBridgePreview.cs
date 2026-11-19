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
    /// <summary>Persistent visual module for declared bridges. Incomplete coverage never enters the daily scene.</summary>
    public static class PcgBridgePreview
    {
        public const string Folder="Assets/LocalP1World/EngineeringPreview";
        public const string ProfilePath="Assets/Settings/LongJourneyP1/P1RailEngineering.asset";
        [Serializable] sealed class Manifest
        {
            public string terrainRevision,pHash,stationHash,railFileHash,profileHash,coverageStatus;
            public int skippedCulverts,vertices,geometryVersion;
            public PcgBridgeGeometry.Result[] bridges;
        }
        static PcgRailEngineeringProfile EnsureProfile(PcgWorldPresentation world)
        {
            var profile=AssetDatabase.LoadAssetAtPath<PcgRailEngineeringProfile>(ProfilePath);
            if(!profile)
            {
                profile=ScriptableObject.CreateInstance<PcgRailEngineeringProfile>();profile.name="P1RailEngineering";
                profile.railSurface=world.railSurface;AssetDatabase.CreateAsset(profile,ProfilePath);AssetDatabase.SaveAssets();
            }
            profile.Validate();
            if(profile.railSurface!=world.railSurface)throw new InvalidOperationException("桥梁与当前铁路必须使用同一轨面配置。");
            return profile;
        }
        public static void BuildAndCapture()
        {
            const string output="Library/P1BridgePreview";Directory.CreateDirectory(output);
            GameObject root=null;
            try
            {
                if(!Application.isBatchMode)throw new InvalidOperationException("Use the independent validation project.");
                PcgWorldEnvironment.VerifyExisting();
                var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var profile=EnsureProfile(world);var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);
                var stations=world.world.LoadStations(map,rail);var input=PcgBridgeInput.Read(world.world,rail,out string railHash);
                var curve=rail.Curves.Single();var points=new Vector3[curve.p.Length/3];
                for(int i=0;i<points.Length;i++)points[i]=new Vector3(curve.p[i*3],curve.p[i*3+1],curve.p[i*3+2])-rail.RootOffset;
                var spline=new TrainRailSpline(points,curve.step,1,0,0,0);
                string profileHash=AssetDatabase.GetAssetDependencyHash(ProfilePath).ToString();
                Manifest manifest;
                if(Directory.Exists(Folder))
                {
                    manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(Folder+"/manifest.json"));
                    if(manifest.geometryVersion!=PcgRailGeometryCuts.Version || manifest.terrainRevision!=world.world.mapSource.Revision || manifest.pHash!=rail.File.pHash || manifest.stationHash!=stations.SourceHash || manifest.railFileHash!=railHash || manifest.profileHash!=profileHash)
                        throw new InvalidOperationException("桥梁输入变化，先备份已有预览再主动重生成。");
                }
                else
                {
                    var results=new List<PcgBridgeGeometry.Result>();
                    try
                    {
                        for(int i=0;i<input.crossings.Length;i++)
                        {
                            var entry=input.crossings[i];if(entry.kind!="bridge")continue;
                            if(Mathf.Abs(spline.PositionAt(entry.sStart).y+rail.RootOffset.y+rail.RailTopOffset-entry.railTopStart)>.02f ||
                                Mathf.Abs(spline.PositionAt(entry.sEnd).y+rail.RootOffset.y+rail.RailTopOffset-entry.railTopEnd)>.02f)
                                throw new InvalidOperationException("桥梁声明轨顶与正式曲线不符："+i);
                            var result=PcgBridgeGeometry.Build(i,entry.sStart,entry.sEnd,spline,map,rail.RailTopOffset,profile);results.Add(result);
                            if(result.minimumDeckAboveSurface<-.01f)throw new InvalidOperationException("桥面被实际地面或水面穿过："+i+" clearance="+result.minimumDeckAboveSurface);
                            if(result.footprintCells.Any(id=>map.Layout.IsSettlementCell(id)))throw new InvalidOperationException("桥梁侵入城镇预留格："+i);
                            VerifyDeck(result.mesh,spline,result,rail.RailTopOffset,profile);
                        }
                        if(results.Count==0)throw new InvalidOperationException("没有已声明的桥梁。");
                        VerifyForestClearance(map,world,results.Select(r=>r.mesh));
                        manifest=new Manifest{terrainRevision=world.world.mapSource.Revision,pHash=rail.File.pHash,stationHash=stations.SourceHash,
                            railFileHash=railHash,profileHash=profileHash,geometryVersion=PcgRailGeometryCuts.Version,skippedCulverts=input.crossings.Count(e=>e.kind!="bridge"),
                            coverageStatus="PREVIEW ONLY: declared bridges; known uncovered water and culvert geometry remain unresolved. No claim of complete crossings coverage or bank-to-bank support.",
                            vertices=results.Sum(r=>r.mesh.vertexCount),bridges=results.ToArray()};
                        Directory.CreateDirectory(Folder);AssetDatabase.Refresh();root=new GameObject("P1 declared bridge preview · coverage incomplete");
                        var layer=root.AddComponent<PcgRailEngineeringLayer>();layer.profile=profile;layer.terrainRevision=manifest.terrainRevision;
                        layer.curveHash=manifest.pHash;layer.engineeringFileHash=railHash;layer.coverageStatus=manifest.coverageStatus;
                        foreach(var result in results)
                        {
                            AssetDatabase.CreateAsset(result.mesh,Folder+"/"+result.mesh.name+".asset");
                            var go=new GameObject(result.mesh.name);go.transform.SetParent(root.transform,false);
                            go.AddComponent<MeshFilter>().sharedMesh=result.mesh;go.AddComponent<MeshRenderer>().sharedMaterial=profile.railSurface.material;
                        }
                        PrefabUtility.SaveAsPrefabAsset(root,Folder+"/Bridges.prefab");AssetDatabase.SaveAssets();
                        File.WriteAllText(Folder+"/manifest.json",JsonUtility.ToJson(manifest,true));AssetDatabase.Refresh();
                    }
                    finally{foreach(var result in results)if(result.mesh && !EditorUtility.IsPersistent(result.mesh))Object.DestroyImmediate(result.mesh);}
                }
                if(root)Object.DestroyImmediate(root);root=null;
                // Temporary render composition only: no additional saved scene and no edits to the daily sandbox.
                EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
                root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/Bridges.prefab"));root.transform.position=rail.RootOffset;
                var filters=root.GetComponentsInChildren<MeshFilter>();
                if(filters.Length!=manifest.bridges.Length || !root.GetComponent<PcgRailEngineeringLayer>().profile)throw new Exception("Saved bridge references missing.");
                foreach(var bridge in manifest.bridges)
                {
                    var filter=filters.Single(f=>f.name=="Bridge"+bridge.crossingIndex.ToString("D2"));
                    VerifyDeck(filter.sharedMesh,spline,bridge,rail.RailTopOffset,profile);
                    PcgLandmarkScene.Capture(bridge.center+rail.RootOffset,"bridge-"+bridge.crossingIndex,output);
                }
                File.WriteAllText(output+"/manifest.json",JsonUtility.ToJson(manifest,true));
                File.WriteAllText(output+"/verified.txt","PASS: declared intervals/source identity, shared rail profile, terrain clearance, town reserved cells, conservative tree crown clearance, actual bridge deck/support ray tests, persisted mesh/profile references, static captures.\n"+manifest.coverageStatus);
                Object.DestroyImmediate(root);root=null;EditorApplication.Exit(0);
            }
            catch(Exception error){if(root)Object.DestroyImmediate(root);File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
        static void VerifyDeck(Mesh mesh,TrainRailSpline spline,PcgBridgeGeometry.Result bridge,float topOffset,PcgRailEngineeringProfile profile)
        {
            var go=new GameObject("Bridge geometry ray validation");
            try
            {
                var collider=go.AddComponent<MeshCollider>();collider.sharedMesh=mesh;
                foreach(var support in bridge.supports)
                    if(!collider.Raycast(new Ray(support.top+Vector3.up*.01f,Vector3.down),out var supportHit,.03f) ||
                        Mathf.Abs(supportHit.point.y-support.top.y)>.005f || support.bottom>=support.top.y)
                        throw new InvalidOperationException("桥墩/横梁未承接纵梁："+bridge.crossingIndex);
                for(float s=bridge.startS+.02f;s<bridge.endS-.02f;s+=.125f)
                {
                    var center=spline.PositionAt(s)+Vector3.up*(topOffset-profile.railSurface.railHeight-profile.railSurface.sleeperHeight);
                    var side=PcgBridgeGeometry.Side(spline,s);
                    foreach(float lateral in new[]{-.9f,0,.9f})
                    {
                        var expected=center+side*lateral*profile.deckHalfWidth;
                        if(!collider.Raycast(new Ray(expected+Vector3.up,Vector3.down),out var hit,2) || Mathf.Abs(hit.point.y-expected.y)>.005f)
                            throw new InvalidOperationException("桥面实际网格与枕木承托高度不一致："+bridge.crossingIndex+" s="+s);
                    }
                }
            }
            finally{Object.DestroyImmediate(go);}
        }
        internal static void VerifyForestClearance(MapData map,PcgWorldPresentation world,IEnumerable<Mesh> geometry)
        {
            var conflicts=PcgEngineeringForestClearance.Find(map,world,geometry);
            if(conflicts.Length>0)throw new InvalidOperationException("铁路工程实际占地侵入树冠净空："+JsonUtility.ToJson(conflicts[0]));
        }
    }
}
