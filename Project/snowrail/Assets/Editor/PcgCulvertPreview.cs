using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Explicit candidate-only culvert module review; never promotes declarations or saves a scene.</summary>
    public static class PcgCulvertPreview
    {
        const string Folder="Assets/LocalP1World/CulvertPreview",Output="Library/P1CulvertPreview";
        [Serializable] sealed class Item {public int crossing,vertices,deckChecks,waterwayChecks;public float start,end,minimumOpening;public string status;}
        [Serializable] sealed class Report {public string terrainRevision,pHash,candidateHash,profileHash,status;public int geometryVersion;public Item[] items;}
        public static void Run()
        {
            Directory.CreateDirectory(Output);GameObject root=null;
            try
            {
                if(!Application.isBatchMode || !Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Use the independent validation project.");
                if(Directory.Exists(Folder))throw new Exception("Culvert preview exists; preserve and explicitly back up before rebuilding.");
                var args=Environment.GetCommandLineArgs();int source=Array.IndexOf(args,"-crossingCandidate"),auditIndex=Array.IndexOf(args,"-crossingAudit");
                if(source<0 || auditIndex<0)throw new Exception("Explicit candidate and audit paths required.");
                byte[] bytes=File.ReadAllBytes(args[source+1]);string hash;
                using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
                var input=JsonUtility.FromJson<PcgCrossingCandidateValidation.Candidate>(System.Text.Encoding.UTF8.GetString(bytes));
                var audit=JsonUtility.FromJson<PcgCrossingCandidateValidation.Report>(File.ReadAllText(args[auditIndex+1]));
                var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var profile=AssetDatabase.LoadAssetAtPath<PcgRailEngineeringProfile>(PcgBridgePreview.ProfilePath);profile.Validate();
                var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);
                if(audit.candidateSha256!=hash || audit.pHash!=rail.File.pHash || audit.terrainRevision!=world.world.mapSource.Revision)
                    throw new Exception("Candidate audit identity differs from the current world.");
                var curve=rail.Curves.Single();var points=new Vector3[curve.p.Length/3];
                for(int i=0;i<points.Length;i++)points[i]=new Vector3(curve.p[3*i],curve.p[3*i+1],curve.p[3*i+2])-rail.RootOffset;
                var spline=new TrainRailSpline(points,curve.step,1,0,0,0);
                var report=new Report{terrainRevision=world.world.mapSource.Revision,pHash=rail.File.pHash,candidateHash=hash,
                    profileHash=AssetDatabase.GetAssetDependencyHash(PcgBridgePreview.ProfilePath).ToString(),geometryVersion=PcgRailGeometryCuts.Version,
                    status="CANDIDATE MODULE ONLY: uses exact-audit suggested dry banks; unsigned, not complete crossings, not integrated into daily scene."};
                var results=new List<Item>();root=new GameObject("P1 slab culvert candidate preview");
                var layer=root.AddComponent<PcgRailEngineeringLayer>();layer.profile=profile;layer.terrainRevision=report.terrainRevision;
                layer.curveHash=report.pHash;layer.engineeringFileHash=hash;layer.coverageStatus=report.status;
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                for(int i=0;i<input.crossings.Length;i++)
                {
                    if(input.crossings[i].kind!="culvert")continue;
                    float start=audit.banks.Single(b=>b.crossing==i&&b.end=="start").nearestDryS;
                    float end=audit.banks.Single(b=>b.crossing==i&&b.end=="end").nearestDryS;
                    if(start<0 || end<0)throw new Exception("No dry banks found for culvert "+i);
                    var item=new Item{crossing=i,start=start,end=end};results.Add(item);
                    if(end-start>profile.culvertMaximumSpan){item.status="REQUIRES BRIDGE: exceeds slab span; not generated";continue;}
                    using(var result=PcgCulvertGeometry.Build(spline,map,rail.RailTopOffset,start,end,profile))
                    {
                        item.minimumOpening=result.minimumOpening;item.vertices=result.mesh.vertexCount;
                        Verify(result.mesh,spline,rail.RailTopOffset,profile,item);
                        PcgBridgePreview.VerifyForestClearance(map,world,new[]{result.mesh});
                        var mesh=Object.Instantiate(result.mesh);mesh.name="Culvert"+i.ToString("D2");
                        AssetDatabase.CreateAsset(mesh,Folder+"/"+mesh.name+".asset");
                        var go=new GameObject(mesh.name);go.transform.SetParent(root.transform,false);
                        go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=profile.railSurface.material;
                        item.status="MODULE PASS: dry exact footprint, supported deck, unobstructed transverse opening";
                    }
                }
                if(!results.Any(i=>i.vertices>0))throw new Exception("No eligible culverts generated.");
                report.items=results.ToArray();
                PrefabUtility.SaveAsPrefabAsset(root,Folder+"/Culverts.prefab");AssetDatabase.SaveAssets();
                File.WriteAllText(Folder+"/manifest.json",JsonUtility.ToJson(report,true));Object.DestroyImmediate(root);root=null;
                EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
                root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/Culverts.prefab"));root.transform.position=rail.RootOffset;
                profile=root.GetComponent<PcgRailEngineeringLayer>().profile;
                foreach(var item in results.Where(i=>i.vertices>0))
                {
                    var filter=root.GetComponentsInChildren<MeshFilter>().Single(f=>f.name=="Culvert"+item.crossing.ToString("D2"));
                    int deckChecks=item.deckChecks,openingChecks=item.waterwayChecks;Verify(filter.sharedMesh,spline,rail.RailTopOffset,profile,item);
                    if(item.deckChecks!=deckChecks||item.waterwayChecks!=openingChecks)throw new Exception("Persisted culvert verification differs.");
                    PcgLandmarkScene.Capture(spline.PositionAt((item.start+item.end)*.5f)+rail.RootOffset,"culvert-"+item.crossing,Output);
                    CaptureClose(spline,(item.start+item.end)*.5f,rail.RootOffset,"culvert-"+item.crossing+"-opening");
                }
                File.WriteAllText(Output+"/manifest.json",JsonUtility.ToJson(report,true));
                File.WriteAllText(Output+"/verified.txt","PASS: actual frozen-spline culvert meshes, exact dry support footprints, deck and transverse opening collider rays, persisted profile/material/mesh references, static captures.\n"+report.status);
                Object.DestroyImmediate(root);root=null;EditorApplication.Exit(0);
            }
            catch(Exception error){if(root)Object.DestroyImmediate(root);File.WriteAllText(Output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
        static void Verify(Mesh mesh,TrainRailSpline spline,float railTopOffset,PcgRailEngineeringProfile profile,Item item)
        {
            var go=new GameObject("Culvert collider verification");item.deckChecks=0;item.waterwayChecks=0;
            try
            {
                var collider=go.AddComponent<MeshCollider>();collider.sharedMesh=mesh;
                for(float s=item.start;s<=item.end;s+=.0625f)
                {
                    var center=spline.PositionAt(s)+Vector3.up*(railTopOffset-profile.railSurface.railHeight-profile.railSurface.sleeperHeight);
                    var side=PcgBridgeGeometry.Side(spline,s);
                    foreach(float offset in new[]{-profile.railSurface.HalfWidth,0,profile.railSurface.HalfWidth})
                    {
                        var expected=center+side*offset;
                        if(!collider.Raycast(new Ray(expected+Vector3.up*.1f,Vector3.down),out var hit,.2f)||Mathf.Abs(hit.point.y-expected.y)>.005f)
                            throw new Exception("Culvert deck does not support frozen sleepers at "+s);
                        item.deckChecks++;
                    }
                    if(s<=item.start+profile.pierDepth || s>=item.end-profile.pierDepth)continue;
                    var opening=center-Vector3.up*(profile.culvertSlabDepth+profile.culvertMinimumOpening*.5f);
                    foreach(int sign in new[]{-1,1})
                        if(collider.Raycast(new Ray(opening+side*sign*(profile.deckHalfWidth+.1f),-side*sign),out _,profile.deckHalfWidth*2+.2f))
                            throw new Exception("Culvert blocks its transverse waterway at "+s);
                    item.waterwayChecks+=2;
                }
                if(item.waterwayChecks==0)throw new Exception("Culvert has no verified waterway opening.");
            }
            finally{Object.DestroyImmediate(go);}
        }
        static void CaptureClose(TrainRailSpline spline,float s,Vector3 offset,string name)
        {
            var camera=Camera.main;var center=spline.PositionAt(s)+offset;
            camera.orthographic=true;camera.orthographicSize=3;
            camera.transform.position=center+PcgBridgeGeometry.Side(spline,s)*7+Vector3.up*2;camera.transform.LookAt(center-Vector3.up*.3f);
            PcgLandmarkScene.Capture(center,name,Output,false);
        }
    }
}
