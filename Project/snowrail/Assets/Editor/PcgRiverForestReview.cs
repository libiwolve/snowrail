using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Local production-size chunks on the river bend, with interchangeable real
    // meshes for both resolutions. Never publishes to the daily world's cache.
    public static class PcgRiverForestReview
    {
        const string Folder="Assets/LocalSandboxCache/RiverForestReview";
        const string River="Assets/LocalSandboxCache/RiverSurfaceReview";
        [Serializable] sealed class Report
        {
            public int chunks,trees,movedTreeRoots,proxyPoints,terrainFaces,oldFarFaces,newFarFaces,seamSamples;
            public float maxRootShift,maxFarSeamError,minimumProxyLift=1000;
        }
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_RIVER_FOREST");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||Directory.Exists(Folder))
                    throw new Exception("Requires fresh, independent local review output.");
                var scene=EditorSceneManager.OpenScene(River+"/ShoreSurfaceReview.unity");
                var camera=scene.GetRootGameObjects().Select(o=>o.GetComponent<Camera>()).Single(c=>c);
                foreach(var o in scene.GetRootGameObjects().Where(o=>o.GetComponent<MeshFilter>()))Object.DestroyImmediate(o);
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var baseProfile=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>(River+"/ContinuousRiver.asset");
                if(!baseProfile.continuousRivers||baseProfile.world!=p.world||baseProfile.preserveRiverOverview)throw new Exception("Expected original river candidate.");
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                var profile=Object.Instantiate(baseProfile);profile.name="RiverWithShoreOverview";profile.preserveRiverOverview=true;
                AssetDatabase.CreateAsset(profile,Folder+"/RiverWithShoreOverview.asset");
                var map=p.world.LoadMapData();p.world.LoadFinalRail(map);
                var surface=new MapProtectedSurface(map,profile);var baseline=new MapProtectedSurface(map,p.sharedSurface);
                var report=new Report();
                var near=new GameObject("Terrain - near");var far=new GameObject("Terrain - far");
                var old=new GameObject("Terrain - previous far");var forestNear=new GameObject("Forest - near");var forestFar=new GameObject("Forest - far");
                var farColliders=new Dictionary<int,MeshCollider>();
                int cells=p.chunkCells,cols=Mathf.CeilToInt(map.Cols/(float)cells),r0=198/cols-1,c0=198%cols-1;
                float floor=map.MinHeight-p.world.settings.terrain.skirtDepth;
                var normals=new PcgTerrainNormalField(new[]{AssetDatabase.LoadAssetAtPath<Mesh>(River+"/ShoreNear0.asset")});
                for(int r=r0;r<r0+3;r++)for(int c=c0;c<c0+3;c++)
                {
                    int id=r*cols+c,x=c*cells,z=r*cells;report.chunks++;
                    var n=PcgProtectedTerrainGeometry.Detail(surface,x,z,cells,floor,"Near"+id);
                    var a=PcgProtectedTerrainOverview.Build(surface,baseProfile,x,z,cells,floor,"Previous"+id,out _);
                    var b=PcgProtectedTerrainOverview.Build(surface,profile,x,z,cells,floor,"Far"+id,out _);
                    report.terrainFaces+=n.triangles.Length/3;report.oldFarFaces+=a.triangles.Length/3;report.newFarFaces+=b.triangles.Length/3;
                    foreach(var mesh in new[]{n,a,b}){PcgTerrainMeshAppearance.Apply(mesh,map,p);normals.Apply(mesh);PcgTerrainMeshAppearance.Compact(mesh);}
                    Place(near,n,p.terrainMaterial);Place(old,a,p.terrainMaterial,false);
                    var col=Place(far,b,p.terrainMaterial).AddComponent<MeshCollider>();col.sharedMesh=b;farColliders.Add(id,col);
                    var forest=p.vegetation;
                    var trees=PcgForestScatter.Filter(map,PcgForestScatter.Candidates(map,p.world.settings.biome,forest,x,z,cells,cells),forest);
                    if(trees.Count==0)continue;
                    var anchored=PcgForestScatter.Ground(map,trees,forest,surface);
                    var original=PcgForestScatter.Ground(map,trees,forest,baseline);
                    for(int i=0;i<anchored.Count;i++)
                    {
                        float delta=Mathf.Abs(anchored[i].position.y-original[i].position.y);
                        if(delta>.0001f)report.movedTreeRoots++;
                        report.maxRootShift=Mathf.Max(report.maxRootShift,delta);
                    }
                    report.trees+=trees.Count;
                    Place(forestNear,PcgWorldForest.Detail(anchored,forest,"Trees"+id),forest.nearMaterial);
                    var proxy=PcgWorldForest.Overview(anchored,"TreeCards"+id,surface);
                    var ground=new List<Vector2>();proxy.GetUVs(2,ground);var vertices=proxy.vertices;
                    for(int i=0;i<vertices.Length;i++)if(ground[i].x>.5f)
                    {
                        var point=vertices[i];
                        // At exact vertical step boundaries a nearest-cell query
                        // is ambiguous. Check the draped vertex against its own
                        // triangulated terrain faces instead of choosing a side.
                        var cell=PcgWorldTerrainGeometry.SampleCell(map,point.x,point.z);
                        if(surface.IsProtected(cell.Index)||cell.Neighbours.Any(surface.IsProtected))continue;
                        if(!surface.TrySample(point.x,point.z,out float h))throw new Exception("Proxy left shared surface.");
                        report.minimumProxyLift=Mathf.Min(report.minimumProxyLift,point.y-h);report.proxyPoints++;
                    }
                    Place(forestFar,proxy,p.groundForestOverviewMaterial);
                }
                if(report.trees==0||report.proxyPoints==0||report.minimumProxyLift<PcgForestGroundProxy.GroundLift-.003f)throw new Exception("Invalid forest contact.");
                Physics.SyncTransforms();
                foreach(var pair in farColliders)
                {
                    int r=pair.Key/cols,c=pair.Key%cols;
                    for(int z=r*cells;z<(r+1)*cells;z++)for(int x=c*cells;x<(c+1)*cells;x++)
                    {
                        int id=z*map.Cols+x;
                        for(int k=0;k<6;k++)
                        {
                            int other=surface.NeighbourAcross(id,k);
                            if(other<=id)continue;
                            int next=(other/map.Cols/cells)*cols+(other%map.Cols/cells);
                            if(next==pair.Key||!farColliders.TryGetValue(next,out var adjacent))continue;
                            var mid=(surface.Corner(id,k)+surface.Corner(id,(k+1)%6))*.5f;
                            CheckSide(pair.Value,id);CheckSide(adjacent,other);
                            void CheckSide(MeshCollider collider,int cell)
                            {
                                var q=Vector3.Lerp(mid,surface.Centre(cell),.02f);
                                if(!surface.TrySample(q.x,q.z,out float h)||!collider.Raycast(new Ray(new Vector3(q.x,map.MaxHeight+100,q.z),Vector3.down),out var hit,10000))throw new Exception("Missing chunk seam.");
                                report.maxFarSeamError=Mathf.Max(report.maxFarSeamError,Mathf.Abs(h-hit.point.y));report.seamSamples++;
                            }
                        }
                    }
                }
                if(report.maxFarSeamError>profile.overviewMaxError+.002f||report.seamSamples==0)throw new Exception("Far seam differs from its surface.");
                Shot("near",near);Shot("previous-far",old);Shot("river-far",far);
                Shot("near-forest",near,forestNear);Shot("far-forest",far,forestFar);
                foreach(var m in old.GetComponentsInChildren<MeshFilter>(true))Object.DestroyImmediate(m.sharedMesh);
                Object.DestroyImmediate(old);near.SetActive(true);forestNear.SetActive(true);far.SetActive(false);forestFar.SetActive(false);
                AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(scene,Folder+"/RiverForestReview.unity"))throw new Exception("Cannot save local review.");
                File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(report,true));EditorApplication.Exit(0);
                void Shot(string name,params GameObject[] enabled)
                {
                    foreach(var o in new[]{near,far,old,forestNear,forestFar})o.SetActive(enabled.Contains(o));
                    PcgShoreSurfaceReview.Capture(camera,Path.Combine(output,name+".png"));
                }
            }
            catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static GameObject Place(GameObject root,Mesh mesh,Material material,bool save=true)
        {
            if(save)AssetDatabase.CreateAsset(mesh,Folder+"/"+mesh.name+".asset");
            var part=new GameObject(mesh.name);part.transform.SetParent(root.transform,false);
            part.AddComponent<MeshFilter>().sharedMesh=mesh;part.AddComponent<MeshRenderer>().sharedMaterial=material;return part;
        }
    }
}
