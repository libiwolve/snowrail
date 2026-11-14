using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Reuses one authoritative world and builds only the visible river neighbourhood.
    public static class PcgShoreSurfaceReview
    {
        static bool Continuous=>Environment.GetEnvironmentVariable("P1_SHORE_CONTINUOUS")=="1";
        static string Folder=>"Assets/LocalSandboxCache/"+(Continuous?"RiverSurfaceReview":"ShoreSurfaceReview");
        [Serializable] sealed class Result
        {
            public int shoreRings,waterSteps,bankSteps,drySteps,triangles,farTriangles,protectedSamples,rays,farRays,sharedEdges;
            public bool continuousRivers;
            public float maxRayError,maxFarError;
        }
        [Serializable] sealed class Report {public string scope;public Result[] results;}
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_SHORE_REVIEW");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))
                    throw new Exception("Independent Editor and evidence directory required.");
                if(Directory.Exists(Folder)&&Directory.EnumerateFileSystemEntries(Folder).Any())throw new IOException("Review assets already exist; do not overwrite.");
                var presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var original=presentation.sharedSurface;
                if(!original||original.shoreRings!=1||original.continuousRivers)throw new Exception("Expected the current one-ring surface baseline.");
                EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
                var chunk=Object.FindObjectsOfType<MapStreamChunk>().Single(c=>c.relativeFile=="P1SharedSurface/Terrain0198.bytes");
                var center=chunk.localBounds.center;
                var map=presentation.world.LoadMapData();presentation.world.LoadFinalRail(map);
                var baseline=new MapProtectedSurface(map,original);
                if(!baseline.TrySample(center.x,center.z,out center.y))throw new Exception("Review center outside surface.");
                int cells=presentation.chunkCells,columns=Mathf.CeilToInt(map.Cols/(float)cells);
                int col=(198%columns)*cells-cells,row=(198/columns)*cells-cells,width=3*cells;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                // A scene switch may unload native ScriptableObject/material handles.
                presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                original=presentation.sharedSurface;
                Directory.CreateDirectory(Folder);Directory.CreateDirectory(output);AssetDatabase.Refresh();
                var camera=new GameObject("Shore comparison camera").AddComponent<Camera>();
                camera.orthographic=true;camera.orthographicSize=15;camera.aspect=1280f/720;camera.farClipPlane=1000;
                camera.transform.position=center+new Vector3(18,24,-25);camera.transform.LookAt(center+Vector3.up*1.5f);
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.67f,.75f,.80f);
                var sun=new GameObject("Reference sun").AddComponent<Light>();sun.type=LightType.Directional;
                sun.intensity=1.3f;sun.transform.rotation=Quaternion.Euler(38,-45,0);
                RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.36f,.36f,.36f);
                var report=new Report{scope="Local river/shore surface comparison; no terrain data, daily scene, forest or rail generation. Cell centres, lakes and engineering footprint corners unchanged; legacy arms also preserve every water corner. Not full-map visual or driving acceptance.",results=new Result[Continuous?1:2]};
                GameObject previous=null;
                for(int arm=0;arm<report.results.Length;arm++)
                {
                    if(previous)previous.SetActive(false);
                    int rings=Continuous?0:1-arm;
                    var profile=Object.Instantiate(original);profile.name=Continuous?"ContinuousRiver":"ShoreRing"+rings;profile.shoreRings=rings;profile.continuousRivers=Continuous;
                    AssetDatabase.CreateAsset(profile,Folder+"/"+profile.name+".asset");
                    var surface=arm==0&&!Continuous?baseline:new MapProtectedSurface(map,profile);
                    var result=report.results[arm]=new Result{shoreRings=rings,continuousRivers=Continuous};
                    // A natural bank may slope. Water surface and actual engineering
                    // occupation remain unchanged; do not equate a bank ring with a station.
                    float radius=map.CellW/Mathf.Sqrt(3)+profile.extraProtectionMargin;
                    foreach(var cell in map.Cells)
                    {
                        if(surface.Centre(cell.Index)!=baseline.Centre(cell.Index))throw new Exception("Cell centre moved.");
                        if((Continuous?cell.IsLake:cell.HasWater)||map.Placement.Blocks(cell.X,cell.Z,false,radius))
                            for(int k=0;k<6;k++)
                            {
                                if(surface.Corner(cell.Index,k)!=baseline.Corner(cell.Index,k))throw new Exception("Protected corner moved.");
                                result.protectedSamples++;
                            }
                    }
                    for(int r=row;r<row+width;r++)for(int c=col;c<col+width;c++)
                    {
                        int id=r*map.Cols+c;
                        for(int k=0;k<6;k++)
                        {
                            int n=surface.NeighbourAcross(id,k);if(n<0||n<id)continue;
                            float a=surface.Corner(id,k).y-surface.Corner(n,(k+4)%6).y;
                            float b=surface.Corner(id,(k+1)%6).y-surface.Corner(n,(k+3)%6).y;
                            if(!surface.IsProtected(id)&&!surface.IsProtected(n))
                            {
                                if(a!=0||b!=0)throw new Exception("Free surface seam differs.");
                                result.sharedEdges++;
                            }
                            if(Mathf.Max(Mathf.Abs(a),Mathf.Abs(b))<.0001f)continue;
                            if(map.Cells[id].HasWater&&map.Cells[n].HasWater)result.waterSteps++;
                            else if(map.Cells[id].HasWater||map.Cells[n].HasWater)result.bankSteps++;
                            else result.drySteps++;
                        }
                    }
                    var near=PcgProtectedTerrainGeometry.Detail(surface,col,row,width,map.MinHeight-5,"ShoreNear"+rings);
                    var far=PcgProtectedTerrainOverview.Build(surface,profile,col,row,width,map.MinHeight-5,"ShoreFar"+rings,out _);
                    PcgTerrainMeshAppearance.Apply(near,map,presentation);PcgTerrainMeshAppearance.Apply(far,map,presentation);
                    AssetDatabase.CreateAsset(near,Folder+"/"+near.name+".asset");AssetDatabase.CreateAsset(far,Folder+"/"+far.name+".asset");
                    result.triangles=near.triangles.Length/3;result.farTriangles=far.triangles.Length/3;
                    var land=new GameObject("Shore ring "+rings);previous=land;
                    var filter=land.AddComponent<MeshFilter>();filter.sharedMesh=near;
                    land.AddComponent<MeshRenderer>().sharedMaterial=presentation.terrainMaterial;
                    var collider=land.AddComponent<MeshCollider>();collider.sharedMesh=near;
                    Physics.SyncTransforms();
                    for(int r=row+1;r<row+width-1;r+=2)for(int c=col+1;c<col+width-1;c+=2)
                    {
                        int id=r*map.Cols+c;var p=surface.Face(id,0);var point=p.a*.23f+p.b*.31f+p.c*.46f;
                        if(!surface.TrySample(point.x,point.z,out float height)||!collider.Raycast(new Ray(new Vector3(point.x,map.MaxHeight+100,point.z),Vector3.down),out var hit,10000))
                            throw new Exception("Missing query or rendered surface.");
                        result.maxRayError=Mathf.Max(result.maxRayError,Mathf.Abs(hit.point.y-height));result.rays++;
                    }
                    if(result.maxRayError>.002f)throw new Exception("Shore query differs from mesh.");
                    collider.sharedMesh=far;
                    for(int r=row+1;r<row+width-1;r+=2)for(int c=col+1;c<col+width-1;c+=2)
                    {
                        var face=surface.Face(r*map.Cols+c,0);var p=face.a*.23f+face.b*.31f+face.c*.46f;
                        if(!surface.TrySample(p.x,p.z,out float height)||!collider.Raycast(new Ray(new Vector3(p.x,map.MaxHeight+100,p.z),Vector3.down),out var hit,10000))throw new Exception("Missing far surface.");
                        result.maxFarError=Mathf.Max(result.maxFarError,Mathf.Abs(hit.point.y-height));result.farRays++;
                    }
                    if(result.maxFarError>profile.overviewMaxError+.002f)throw new Exception("Far surface exceeds configured error.");
                    collider.sharedMesh=near;
                    foreach(var mesh in new[]{near,far})
                    {
                        filter.sharedMesh=mesh;Capture(camera,Path.Combine(output,mesh.name+".png"));
                    }
                    filter.sharedMesh=near;
                }
                AssetDatabase.SaveAssets();
                if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),Folder+"/ShoreSurfaceReview.unity"))throw new IOException("Review scene save failed.");
                File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(report,true));
                File.WriteAllText(Path.Combine(output,"verified.txt"),"PASS: local river/shore settings rendered; cell centres, lake/occupation corners, free shared edges and local near/far query/collider checks passed. Legacy river arms retain all water corners. Review only; daily scene and authoritative map unchanged.");
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output)){Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());}EditorApplication.Exit(1);}
        }
        internal static void Capture(Camera camera,string path)
        {
            var target=RenderTexture.GetTemporary(1280,720,24);var previous=RenderTexture.active;
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
            try{camera.targetTexture=target;camera.Render();camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}
            finally{camera.targetTexture=null;RenderTexture.active=previous;Object.DestroyImmediate(image);RenderTexture.ReleaseTemporary(target);}
        }
        public static void RenderSharedNormals()
        {
            string output=Environment.GetEnvironmentVariable("P1_SHORE_REVIEW");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent review only.");
                foreach(string name in new[]{"ShoreSurfaceReview","RiverSurfaceReview"})
                {
                    string folder="Assets/LocalSandboxCache/"+name;
                    var scene=EditorSceneManager.OpenScene(folder+"/ShoreSurfaceReview.unity");
                    var roots=scene.GetRootGameObjects();
                    var camera=roots.Select(g=>g.GetComponent<Camera>()).Single(c=>c);
                    var lands=roots.Where(g=>g.GetComponent<MeshFilter>()).ToArray();
                    foreach(var land in lands)
                    {
                        foreach(var other in lands)other.SetActive(other==land);
                        int rings=land.name.EndsWith("1")?1:0;
                        var near=AssetDatabase.LoadAssetAtPath<Mesh>(folder+"/ShoreNear"+rings+".asset");
                        var far=AssetDatabase.LoadAssetAtPath<Mesh>(folder+"/ShoreFar"+rings+".asset");
                        var field=new PcgTerrainNormalField(new[]{near});
                        foreach(var mesh in new[]{near,far})
                        {
                            field.Apply(mesh);PcgTerrainMeshAppearance.Compact(mesh);EditorUtility.SetDirty(mesh);
                            land.GetComponent<MeshFilter>().sharedMesh=mesh;
                            Capture(camera,Path.Combine(output,name+"-"+mesh.name+".png"));
                        }
                    }
                }
                AssetDatabase.SaveAssets();
                File.WriteAllText(Path.Combine(output,"normals.txt"),"PASS: existing six local meshes shaded with their shared near-geometry normal field and captured; no map loading or geometry generation. Temporary scene selections not saved.");
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"normals-failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
