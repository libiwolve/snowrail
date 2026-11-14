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
    public static class PcgForestProxySurfaceAudit
    {
        [Serializable] sealed class Chunk
        {
            public int id,trees,oldVertices,newVertices,topSamples,referencePixels,missingPixels,legacyMissingPixels;
            public long oldPayload,newPayload;
            public float maxSurfaceError,maxRootError;
        }
        [Serializable] sealed class Report {public string scope,revision,curveHash;public Chunk[] chunks;}
        [Serializable] sealed class MeshSnapshot
        {
            public Vector3[] positions;public Vector2[] uv,sizes,ground;public Color32[] colors;public int[] indices;public Bounds bounds;
            public MeshSnapshot(Mesh mesh)
            {positions=mesh.vertices;uv=mesh.uv;sizes=mesh.uv2;var channel=new List<Vector2>();mesh.GetUVs(2,channel);ground=channel.ToArray();colors=mesh.colors32;indices=mesh.triangles;bounds=mesh.bounds;}
        }
        [Serializable] sealed class Fixture {public string scope;public PcgForestTree[] trees;public MeshSnapshot terrain,legacy,draped;}
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_PROXY_SURFACE_AUDIT");
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||string.IsNullOrEmpty(output))throw new Exception("Independent project and output required");
                Directory.CreateDirectory(output);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var profile=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>("Assets/Settings/ArtGuides/P1ProtectedSurface.asset");
                var presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
                if(!profile||!presentation||!presentation.vegetation)throw new Exception("Saved profiles required");
                var map=profile.world.LoadMapData();var rail=profile.world.LoadFinalRail(map);var surface=new MapProtectedSurface(map,profile);var forest=presentation.vegetation;
                var results=new List<Chunk>();int columns=Mathf.CeilToInt(map.Cols/32f);
                foreach(int chunkId in new[]{198,199,234,215})
                {
                    int col=chunkId%columns*32,row=chunkId/columns*32;
                    var candidates=PcgForestScatter.Candidates(map,profile.world.settings.biome,forest,col,row,32,32);
                    var trees=PcgForestScatter.Ground(map,PcgForestScatter.Filter(map,candidates,forest),forest,surface);
                    if(trees.Count==0)throw new Exception("Known sample chunk lost trees");
                    var legacy=PcgWorldForest.Overview(trees,"Legacy horizontal proxy");var draped=PcgWorldForest.Overview(trees,"Ground conforming proxy",surface);
                    var terrain=PcgProtectedTerrainGeometry.Detail(surface,Mathf.Max(0,col-1),Mathf.Max(0,row-1),34,map.MinHeight-5,"Proxy audit terrain");
                    try
                    {
                        if(chunkId==198)File.WriteAllText(Path.Combine(output,"local-render-fixture.json"),JsonUtility.ToJson(new Fixture
                        {scope="Diagnostic local render fixture, not authoritative map input. Reuse for shader/camera checks without rereading full world.",trees=trees.ToArray(),terrain=new MeshSnapshot(terrain),legacy=new MeshSnapshot(legacy),draped=new MeshSnapshot(draped)}));
                        var item=new Chunk{id=chunkId,trees=trees.Count,oldVertices=legacy.vertexCount,newVertices=draped.vertexCount,oldPayload=Payload(legacy),newPayload=Payload(draped)};
                        Verify(draped,trees,item);Render(legacy,draped,terrain,trees,item);results.Add(item);
                    }
                    finally{Object.DestroyImmediate(legacy);Object.DestroyImmediate(draped);Object.DestroyImmediate(terrain);}
                }
                if(results.Sum(r=>r.legacyMissingPixels)==0)throw new Exception("Occlusion positive control did not reproduce horizontal-card clipping");
                var report=new Report{scope="Four real forest chunks. Exact shared-face drape and actual shader rendering with/without terrain. Orthographic overhead occlusion test plus actual atlas screenshots; no full-world LOD/performance acceptance.",revision=profile.world.mapSource.Revision,curveHash=rail.File.pHash,chunks=results.ToArray()};
                File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(report,true));
                File.WriteAllText(Path.Combine(output,"verified.txt"),$"PASS: {results.Sum(r=>r.trees)} trees; {results.Sum(r=>r.topSamples)} top-face samples; GPU missing pixels old {results.Sum(r=>r.legacyMissingPixels)}, draped {results.Sum(r=>r.missingPixels)} / {results.Sum(r=>r.referencePixels)}. Payload old {results.Sum(r=>r.oldPayload)}, new {results.Sum(r=>r.newPayload)} bytes. No production promotion.\n");
                EditorApplication.Exit(0);

                void Verify(Mesh mesh,List<PcgForestTree> trees,Chunk item)
                {
                    var p=mesh.vertices;var tex=mesh.uv;var sizes=mesh.uv2;var tags=new List<Vector2>();mesh.GetUVs(2,tags);var tris=mesh.triangles;
                    int treeIndex=-1;
                    for(int i=0;i<p.Length;i++)
                    {
                        if(tags[i].x==0&&(i==0||tags[i-1].x!=0))treeIndex++;
                        var tree=trees[treeIndex];
                        var root=tags[i].x==0?p[i]:new Vector3(p[i].x-(tex[i].x-.5f)*sizes[i].x,tags[i].y,p[i].z-(tex[i].y-.5f)*sizes[i].x);
                        float error=Vector3.Distance(root,tree.position);item.maxRootError=Mathf.Max(item.maxRootError,error);
                        if(error>.0003f)throw new Exception("Shader reconstruction changed root identity");
                        if(tags[i].x>0&&!mesh.bounds.Contains(p[i]))throw new Exception("Draped GPU vertex outside bounds");
                    }
                    if(treeIndex!=trees.Count-1)throw new Exception("Proxy tree groups differ");
                    for(int i=0;i<tris.Length;i+=3)
                    {
                        if(tags[tris[i]].x==0)continue;
                        var a=p[tris[i]];var b=p[tris[i+1]];var c=p[tris[i+2]];
                        foreach(var weights in new[]{new Vector3(.2f,.3f,.5f),new Vector3(.7f,.1f,.2f)})
                        {
                            var q=a*weights.x+b*weights.y+c*weights.z;
                            if(!surface.TrySample(q.x,q.z,out float h))throw new Exception("Draped face outside surface");
                            float error=Mathf.Abs(q.y-h-PcgForestGroundProxy.GroundLift);item.maxSurfaceError=Mathf.Max(item.maxSurfaceError,error);
                            if(error>.002f)throw new Exception("Draped triangle crosses the ground: "+error);item.topSamples++;
                        }
                    }
                }
                void Render(Mesh legacy,Mesh draped,Mesh terrain,List<PcgForestTree> trees,Chunk item)
                {
                    var ground=new GameObject("Unsaved proxy terrain");ground.AddComponent<MeshFilter>().sharedMesh=terrain;
                    var gray=new Material(Shader.Find("Universal Render Pipeline/Lit"));gray.SetColor("_BaseColor",new Color(.66f,.7f,.73f));gray.SetFloat("_Smoothness",0);
                    var groundRenderer=ground.AddComponent<MeshRenderer>();groundRenderer.sharedMaterial=gray;
                    var icon=new GameObject("Unsaved proxy");var filter=icon.AddComponent<MeshFilter>();var renderer=icon.AddComponent<MeshRenderer>();
                    var marker=new Texture2D(1,1,TextureFormat.RGBA32,false);marker.SetPixel(0,0,Color.magenta);marker.Apply();
                    var groundMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/ArtGuides/P1GroundForestOverview.mat");
                    if(!groundMaterial||groundMaterial.shader.name!="Snowrail/Journey Forest Ground Proxy")throw new Exception("Saved ground-proxy material missing");
                    var diagnostic=new Material(forest.overviewMaterial);diagnostic.SetTexture("_MainTex",marker);
                    var groundDiagnostic=new Material(groundMaterial);groundDiagnostic.SetTexture("_MainTex",marker);
                    var camera=new GameObject("Proxy audit camera").AddComponent<Camera>();camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.67f,.75f,.80f);
                    camera.orthographic=true;camera.orthographicSize=32;camera.nearClipPlane=.1f;camera.farClipPlane=500;
                    camera.transform.position=new Vector3(terrain.bounds.center.x,terrain.bounds.max.y+100,terrain.bounds.center.z);
                    camera.transform.rotation=Quaternion.LookRotation(Vector3.down,Vector3.forward);
                    var sun=new GameObject("Proxy audit sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.2f;sun.transform.rotation=Quaternion.Euler(38,-45,0);
                    var rt=new RenderTexture(1280,800,24);rt.Create();camera.targetTexture=rt;
                    try
                    {
                        renderer.sharedMaterial=diagnostic;
                        var oldReference=Pixels(legacy,false);var oldActual=Pixels(legacy,true);
                        renderer.sharedMaterial=groundDiagnostic;
                        var reference=Pixels(draped,false);var actual=Pixels(draped,true);
                        for(int i=0;i<reference.Length;i++)
                        {
                            if(Pink(oldReference[i])&&!Pink(oldActual[i]))item.legacyMissingPixels++;
                            if(Pink(reference[i])){item.referencePixels++;if(!Pink(actual[i]))item.missingPixels++;}
                        }
                        if(item.referencePixels<50||item.missingPixels>0)throw new Exception($"Draped GPU coverage failed: {item.missingPixels}/{item.referencePixels}");
                        if(item.id==198)
                        {
                            Save("overhead-legacy-marker",oldActual);Save("overhead-draped-marker",actual);
                            renderer.sharedMaterial=forest.overviewMaterial;
                            Save("overhead-legacy-atlas",Pixels(legacy,true));renderer.sharedMaterial=groundMaterial;Save("overhead-draped-atlas",Pixels(draped,true));
                            var focus=trees.OrderBy(t=>Vector3.Distance(t.position,new Vector3(466.934082f,21.8278389f,252.9086f))).First().position+Vector3.up*1.3f;
                            camera.orthographic=false;camera.fieldOfView=45;camera.transform.position=focus+new Vector3(10,8,-15);camera.transform.LookAt(focus);
                            renderer.sharedMaterial=forest.overviewMaterial;Save("oblique-legacy-atlas",Pixels(legacy,true));renderer.sharedMaterial=groundMaterial;Save("oblique-draped-atlas",Pixels(draped,true));
                        }
                        Color32[] Pixels(Mesh mesh,bool showGround)
                        {
                            filter.sharedMesh=mesh;groundRenderer.enabled=showGround;camera.Render();camera.Render();var previous=RenderTexture.active;RenderTexture.active=rt;
                            var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();var data=image.GetPixels32();Object.DestroyImmediate(image);RenderTexture.active=previous;return data;
                        }
                        void Save(string name,Color32[] data)
                        {var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);image.SetPixels32(data);image.Apply();File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());Object.DestroyImmediate(image);}
                    }
                    finally{camera.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(camera.gameObject);Object.DestroyImmediate(sun.gameObject);Object.DestroyImmediate(icon);Object.DestroyImmediate(ground);Object.DestroyImmediate(gray);Object.DestroyImmediate(diagnostic);Object.DestroyImmediate(groundDiagnostic);Object.DestroyImmediate(marker);}
                }
            }
            catch(Exception e){Debug.LogException(e);if(output!=null)File.WriteAllText(Path.Combine(output,"verified.txt"),"FAIL\n"+e);EditorApplication.Exit(1);}
        }
        static bool Pink(Color32 color)=>color.r>220&&color.b>220&&color.g<30;
        static long Payload(Mesh mesh)
        {long bytes=mesh.GetIndexCount(0)*(mesh.indexFormat==UnityEngine.Rendering.IndexFormat.UInt16?2L:4L);for(int i=0;i<mesh.vertexBufferCount;i++)bytes+=(long)mesh.vertexCount*mesh.GetVertexBufferStride(i);return bytes;}
    }
}
