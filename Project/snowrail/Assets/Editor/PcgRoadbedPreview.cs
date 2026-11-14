using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgRoadbedPreview
    {
        const string Folder="Assets/LocalP1World/RoadbedPreview";
        const string Chunks="Assets/StreamingAssets/WildernessChunks/P1RoadbedPreview";
        const string Output="Library/P1RoadbedPreview";
        [Serializable] sealed class Manifest
        {
            public string terrainRevision,pHash,railHash,profileHash,status;
            public int chunks,segments,skippedWater,skippedCrossings,rayChecks,geometryVersion;public long nearBytes;
        }
        public static void BuildAndCapture()
        {
            Directory.CreateDirectory(Output);GameObject root=null;
            try
            {
                if(!Application.isBatchMode || !Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Use the independent validation project.");
                if(Directory.Exists(Folder))throw new Exception("Roadbed output exists; preserve and explicitly back it up before rebuilding.");
                var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var profile=AssetDatabase.LoadAssetAtPath<PcgRailEngineeringProfile>(PcgBridgePreview.ProfilePath);profile.Validate();
                var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);
                var declared=PcgBridgeInput.Read(world.world,rail,out string railHash);
                if(profile.roadbedFootHalfWidth>world.world.settings.clearance.trackHalfWidth)throw new Exception("Roadbed extends beyond shared track clearance.");
                var curve=rail.Curves.Single();var points=new Vector3[curve.p.Length/3];
                for(int i=0;i<points.Length;i++)points[i]=new Vector3(curve.p[i*3],curve.p[i*3+1],curve.p[i*3+2])-rail.RootOffset;
                var spline=new TrainRailSpline(points,curve.step,1,0,0,0);
                var manifest=new Manifest{terrainRevision=world.world.mapSource.Revision,pHash=rail.File.pHash,railHash=railHash,
                    profileHash=AssetDatabase.GetAssetDependencyHash(PcgBridgePreview.ProfilePath).ToString(),geometryVersion=PcgRailGeometryCuts.Version,
                    status="DRY ROADBED MODULE ONLY: water footprints and declared crossing spans excluded. Does not close missing bridges, culverts, abutments or full route support."};
                Directory.CreateDirectory(Folder);Directory.CreateDirectory(Chunks);AssetDatabase.Refresh();
                root=new GameObject("P1 dry roadbed preview");
                var layer=root.AddComponent<PcgRailEngineeringLayer>();layer.profile=profile;layer.terrainRevision=manifest.terrainRevision;
                layer.curveHash=manifest.pHash;layer.engineeringFileHash=railHash;layer.coverageStatus=manifest.status;
                var detail=root.AddComponent<MapDetailController>();detail.profile=profile.railSurface.detail;detail.refreshedByStreaming=true;
                var stream=root.AddComponent<MapStreamController>();stream.profile=profile.railSurface.budget;stream.detail=detail;
                var chunks=new List<MapStreamChunk>();var patches=new List<MapDetailPatch>();
                foreach(var part in PcgRoadbedGeometry.Build(spline,map,rail.RailTopOffset,profile,declared.crossings))using(part)
                {
                    manifest.skippedWater+=part.skippedWater;manifest.skippedCrossings+=part.skippedCrossings;
                    if(!part.near)continue;
                    manifest.rayChecks+=Verify(part,spline,rail.RailTopOffset,profile);
                    string name=part.near.name;
                    long bytes=MapMeshWriter.Write(part.near,Chunks+"/"+name+".bytes");
                    if(bytes>stream.profile.maxMeshMiB*1048576L)throw new Exception("Roadbed chunk exceeds shared mesh budget.");
                    var overview=Object.Instantiate(part.overview);overview.name=part.overview.name;
                    AssetDatabase.CreateAsset(overview,Folder+"/"+overview.name+".asset");
                    var holder=new GameObject(name);holder.transform.SetParent(root.transform,false);
                    holder.AddComponent<MeshFilter>().sharedMesh=overview;
                    var renderer=holder.AddComponent<MeshRenderer>();renderer.sharedMaterial=profile.railSurface.material;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    var chunk=holder.AddComponent<MapStreamChunk>();chunk.material=renderer.sharedMaterial;chunk.overview=renderer;chunk.meshBytes=bytes;
                    chunk.relativeFile="P1RoadbedPreview/"+name+".bytes";chunk.localBounds=part.near.bounds;
                    var patch=holder.AddComponent<MapDetailPatch>();patch.stream=chunk;patch.farRenderer=renderer;
                    chunks.Add(chunk);patches.Add(patch);manifest.segments+=part.segments.Length;manifest.nearBytes+=bytes;
                }
                stream.chunks=chunks.ToArray();detail.patches=patches.ToArray();manifest.chunks=chunks.Count;
                if(manifest.chunks==0)throw new Exception("No roadbed generated.");
                PrefabUtility.SaveAsPrefabAsset(root,Folder+"/Roadbed.prefab");AssetDatabase.SaveAssets();
                File.WriteAllText(Folder+"/manifest.json",JsonUtility.ToJson(manifest,true));
                Object.DestroyImmediate(root);root=null;
                EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
                root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/Roadbed.prefab"));root.transform.position=rail.RootOffset;
                foreach(float s in new[]{80f,650f,1800f})PcgLandmarkScene.Capture(spline.PositionAt(s)+rail.RootOffset,"roadbed-"+s,Output);
                File.WriteAllText(Output+"/manifest.json",JsonUtility.ToJson(manifest,true));
                File.WriteAllText(Output+"/verified.txt","PASS: dry conservative hex footprints, frozen curve, actual mesh rays under sleeper width, persisted near/overview/profile wiring, existing per-chunk budget, three static captures.\n"+manifest.status);
                Object.DestroyImmediate(root);root=null;EditorApplication.Exit(0);
            }
            catch(Exception error){if(root)Object.DestroyImmediate(root);File.WriteAllText(Output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
        static int Verify(PcgRoadbedGeometry.Part part,TrainRailSpline spline,float railTopOffset,PcgRailEngineeringProfile profile)
        {
            var test=new GameObject("Temporary roadbed collider");int checks=0;
            try
            {
                var collider=test.AddComponent<MeshCollider>();collider.sharedMesh=part.near;
                foreach(var segment in part.segments)
                {
                    float s=(segment.start+segment.end)*.5f;
                    var center=spline.PositionAt(s)+Vector3.up*(railTopOffset-profile.railSurface.railHeight-profile.railSurface.sleeperHeight);
                    foreach(float offset in new[]{-profile.railSurface.HalfWidth,0,profile.railSurface.HalfWidth})
                    {
                        var point=center+PcgBridgeGeometry.Side(spline,s)*offset;
                        bool found=collider.Raycast(new Ray(point+Vector3.up*.1f,Vector3.down),out var hit,.2f);
                        // Sleepers sit partly in ballast: reject air gaps and burial of their visible top.
                        if(!found || hit.point.y<point.y-.003f || hit.point.y>=point.y+profile.railSurface.sleeperHeight)
                            throw new Exception($"Roadbed does not support sleeper at {s}; side={offset}; hit={found}; error={hit.point.y-point.y}; interval={segment.start}..{segment.end}");
                        if(segment.bottom>=point.y)throw new Exception("Invalid roadbed bottom.");checks++;
                    }
                }
                return checks;
            }
            finally{Object.DestroyImmediate(test);}
        }
    }
}
