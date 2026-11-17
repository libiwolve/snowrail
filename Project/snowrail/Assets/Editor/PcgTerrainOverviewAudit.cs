using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgTerrainOverviewAudit
    {
        [Serializable] sealed class Patch
        {
            public int col,row,nearTriangles,farTriangles,boundaryVertices,rayChecks;
            public long nearPayload,farPayload;public double buildMilliseconds;public float maxRayError;
            public PcgProtectedTerrainOverview.Statistics simplification;
        }
        [Serializable] sealed class Report
        {
            public string scope,revision,curveHash;public float configuredError,maxSeamError;public int seamChecks;public Patch[] patches;
        }
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_TERRAIN_OVERVIEW_AUDIT");
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||string.IsNullOrEmpty(output))throw new Exception("Independent project/output required");
                Directory.CreateDirectory(output);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var config=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>("Assets/Settings/ArtGuides/P1ProtectedSurface.asset");
                if(!config)throw new Exception("Saved surface configuration required");config.Validate();EditorUtility.SetDirty(config);AssetDatabase.SaveAssets();
                var map=config.world.LoadMapData();var rail=config.world.LoadFinalRail(map);var surface=new MapProtectedSurface(map,config);
                var records=new List<Patch>();var report=new Report{scope="Adaptive overview local meshes on prepared actual map. Original boundary edges retained, protected heights constrained, full triangle-overlap error bounded during building. Physics rays and static mixed-resolution renders; not runtime streaming or full-world acceptance.",revision=config.world.mapSource.Revision,curveHash=rail.File.pHash,configuredError=config.overviewMaxError};
                int chunkColumns=Mathf.CeilToInt(map.Cols/32f);
                foreach(int chunk in new[]{198,214,77})
                {
                    int col=chunk%chunkColumns*32,row=chunk/chunkColumns*32;
                    var near=new Mesh[2];var far=new Mesh[2];var objects=new GameObject[2];var colliders=new MeshCollider[2];
                    try
                    {
                        for(int m=0;m<2;m++)
                        {
                            int c0=col+m*32;var record=new Patch{col=c0,row=row};
                            near[m]=PcgProtectedTerrainGeometry.Detail(surface,c0,row,32,map.MinHeight-5,"Overview source");
                            var timer=System.Diagnostics.Stopwatch.StartNew();
                            far[m]=PcgProtectedTerrainOverview.Build(surface,config,c0,row,32,map.MinHeight-5,"Adaptive overview",out record.simplification);
                            record.buildMilliseconds=timer.Elapsed.TotalMilliseconds;record.nearTriangles=near[m].triangles.Length/3;record.farTriangles=far[m].triangles.Length/3;
                            record.nearPayload=Payload(near[m]);record.farPayload=Payload(far[m]);
                            objects[m]=new GameObject("Unsaved overview patch");colliders[m]=objects[m].AddComponent<MeshCollider>();colliders[m].sharedMesh=far[m];
                            var points=new HashSet<Vector3>(far[m].vertices);
                            for(int r=row;r<row+32;r++)for(int c=c0;c<c0+32;c++)for(int k=0;k<6;k++)
                            {
                                int id=r*map.Cols+c,n=surface.NeighbourAcross(id,k),nr=n/map.Cols,nc=n%map.Cols;
                                if(n>=0&&nr>=row&&nr<row+32&&nc>=c0&&nc<c0+32)continue;
                                if(!points.Contains(surface.Corner(id,k))||!points.Contains(surface.Corner(id,(k+1)%6)))throw new Exception("Overview dropped a chunk boundary vertex");
                                record.boundaryVertices+=2;
                            }
                            Physics.SyncTransforms();
                            var vertices=far[m].vertices;var indices=far[m].triangles;
                            for(int i=0;i<indices.Length;i+=3)
                            {
                                var a=vertices[indices[i]];var b=vertices[indices[i+1]];var c=vertices[indices[i+2]];
                                if(Vector3.Cross(b-a,c-a).y<=1e-6f)continue;
                                var p=a*.23f+b*.31f+c*.46f;
                                if(!surface.TrySample(p.x,p.z,out float h))throw new Exception("Source surface missing");
                                if(!colliders[m].Raycast(new Ray(new Vector3(p.x,map.MaxHeight+100,p.z),Vector3.down),out var hit,10000))throw new Exception("Overview top hole");
                                float delta=Mathf.Abs(hit.point.y-h);record.maxRayError=Mathf.Max(record.maxRayError,delta);record.rayChecks++;
                                if(delta>config.overviewMaxError+.002f)throw new Exception("Overview ray exceeds configured error: "+delta);
                            }
                            records.Add(record);
                        }
                        // Mixed-resolution border: each side has its original edge. Test
                        // immediately inside both cells, with near left / far right, then reverse.
                        for(int mode=0;mode<2;mode++)
                        {
                            colliders[0].sharedMesh=mode==0?near[0]:far[0];colliders[1].sharedMesh=mode==0?far[1]:near[1];Physics.SyncTransforms();
                            for(int r=row+1;r<row+31;r++)for(int k=0;k<6;k++)
                            {
                                int id=r*map.Cols+col+31,n=surface.NeighbourAcross(id,k);if(n<0||n%map.Cols!=col+32)continue;
                                var mid=(surface.Corner(id,k)+surface.Corner(id,(k+1)%6))*.5f;
                                foreach(int side in new[]{id,n})
                                {
                                    var p=Vector3.Lerp(mid,surface.Centre(side),.001f);
                                    if(!surface.TrySample(p.x,p.z,out float h))throw new Exception("Missing seam source");
                                    float actual=float.NegativeInfinity;foreach(var collider in colliders)if(collider.Raycast(new Ray(new Vector3(p.x,map.MaxHeight+100,p.z),Vector3.down),out var hit,10000))actual=Mathf.Max(actual,hit.point.y);
                                    if(float.IsNegativeInfinity(actual))throw new Exception("Mixed near/far mesh seam hole");
                                    float delta=Mathf.Abs(actual-h);report.maxSeamError=Mathf.Max(report.maxSeamError,delta);report.seamChecks++;
                                    if(delta>.003f)throw new Exception("Mixed seam height mismatch: "+delta);
                                }
                            }
                        }
                        if(chunk==198)Capture();
                        File.AppendAllText(Path.Combine(output,"completed-pairs.txt"),chunk+"\n");
                        void Capture()
                        {
                            var shader=Shader.Find("Universal Render Pipeline/Lit");var material=new Material(shader);material.SetColor("_BaseColor",new Color(.64f,.69f,.72f));material.SetFloat("_Smoothness",0);
                            var filters=new MeshFilter[2];for(int m=0;m<2;m++){filters[m]=objects[m].AddComponent<MeshFilter>();objects[m].AddComponent<MeshRenderer>().sharedMaterial=material;}
                            var camera=new GameObject("Overview comparison camera").AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.orthographicSize=50;
                            camera.nearClipPlane=.1f;camera.farClipPlane=500;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.67f,.75f,.80f);
                            var bounds=near[0].bounds;bounds.Encapsulate(near[1].bounds);var focus=bounds.center;focus.y=(near[0].bounds.max.y+near[1].bounds.max.y)*.5f;
                            camera.transform.position=focus+new Vector3(45,65,-70);camera.transform.LookAt(focus);
                            var sun=new GameObject("Overview sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.15f;sun.transform.rotation=Quaternion.Euler(38,-45,0);
                            var rt=new RenderTexture(1280,800,24);rt.Create();camera.targetTexture=rt;
                            try
                            {
                                foreach(string mode in new[]{"near-near","near-far","far-near","far-far"})
                                {
                                    var names=mode.Split('-');for(int m=0;m<2;m++)filters[m].sharedMesh=names[m]=="near"?near[m]:far[m];
                                    camera.Render();camera.Render();var previous=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(1280,800,TextureFormat.RGB24,false);
                                    image.ReadPixels(new Rect(0,0,1280,800),0,0);image.Apply();File.WriteAllBytes(Path.Combine(output,mode+".png"),image.EncodeToPNG());Object.DestroyImmediate(image);RenderTexture.active=previous;
                                }
                            }
                            finally{camera.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(camera.gameObject);Object.DestroyImmediate(sun.gameObject);Object.DestroyImmediate(material);}
                        }
                    }
                    finally{foreach(var go in objects)if(go)Object.DestroyImmediate(go);foreach(var mesh in near.Concat(far))if(mesh)Object.DestroyImmediate(mesh);}
                }
                report.patches=records.ToArray();File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(report,true));
                if(records.Sum(p=>p.simplification.mergedRegions)==0)throw new Exception("No simplification achieved");
                File.WriteAllText(Path.Combine(output,"verified.txt"),$"PASS: {records.Count} actual chunks; triangles {records.Sum(p=>p.nearTriangles)} -> {records.Sum(p=>p.farTriangles)}; {records.Sum(p=>p.rayChecks)} top rays, {report.seamChecks} mixed seam rays; max seam {report.maxSeamError:R}m. Not production/world performance acceptance.\n");EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);if(output!=null)File.WriteAllText(Path.Combine(output,"verified.txt"),"FAIL\n"+e);EditorApplication.Exit(1);}
        }
        static long Payload(Mesh mesh)=>mesh.vertexCount*36L+mesh.triangles.Length*4L;
    }
}
