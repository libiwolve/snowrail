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
    public static class PcgForestSurfaceAudit
    {
        [Serializable] sealed class Report
        {
            public string scope,revision,curveHash;public int chunks,trees,shifted,baseChecks,nearVertices,proxyAnchors;
            public int[] variants=new int[3];public float maxShift,maxCentreLowering,maxOldFloat,maxNewFloat,maxRayError,maxNearError;
            public int captureChunk;public int[] chunkIds;
        }
        sealed class MissingSurface : IMapSurface
        {
            public MapData Map{get;set;}
            public bool TrySample(float x,float z,out float h){h=0;return false;}
        }
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_FOREST_SURFACE_AUDIT");
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||string.IsNullOrEmpty(output))throw new Exception("Independent project and output required");
                Directory.CreateDirectory(output);
                // Creating a scene unloads unreferenced native assets. Do it before
                // loading the profiles/models used by the audit.
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var profile=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>("Assets/Settings/ArtGuides/P1ProtectedSurface.asset");
                var presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
                if(!profile||!presentation||!presentation.vegetation)throw new Exception("Saved surface and forest profiles required");
                var map=profile.world.LoadMapData();var rail=profile.world.LoadFinalRail(map);var surface=new MapProtectedSurface(map,profile);
                var forest=presentation.vegetation;
                var report=new Report{scope="Ground existing ecological tree candidates on shared candidate surface. Local real near/proxy meshes and colliders; no production scene or cache changes, no LOD streaming/whole-world journey acceptance.",
                    revision=profile.world.mapSource.Revision,curveHash=rail.File.pHash};
                var scored=new Dictionary<int,float>();int columns=Mathf.CeilToInt(map.Cols/32f);
                foreach(var cell in map.Cells)
                {
                    if(cell.HasWater||cell.Forest<=forest.minimumForest||surface.IsProtected(cell.Index))continue;
                    float slope=0;
                    foreach(int n in cell.Neighbours){var next=map.Cells[n];float d=Vector2.Distance(new Vector2(cell.X,cell.Z),new Vector2(next.X,next.Z));slope=Mathf.Max(slope,Mathf.Abs(cell.Height-next.Height)/d);}
                    if(slope>forest.maximumSlope)continue;
                    int chunk=cell.Index/map.Cols/32*columns+cell.Index%map.Cols/32;
                    float score=cell.Forest*slope;
                    if(!scored.ContainsKey(chunk)||scored[chunk]<score)scored[chunk]=score;
                }
                var chosen=scored.OrderByDescending(p=>p.Value).Select(p=>p.Key).Take(3).Concat(new[]{215}).Distinct().ToArray();
                report.chunkIds=chosen;
                bool captured=false;
                foreach(int chunk in chosen)
                {
                    int col=chunk%columns*32,row=chunk/columns*32;
                    File.AppendAllText(Path.Combine(output,"inputs.txt"),$"chunk={chunk}, col={col}, row={row}, map={map.Cols}x{map.Rows}, biome={profile.world.settings.biome}, forest={forest}\n"+JsonUtility.ToJson(forest)+"\n");
                    var candidates=PcgForestScatter.Candidates(map,profile.world.settings.biome,forest,col,row,32,32);
                    var original=PcgForestScatter.Filter(map,candidates,forest);
                    if(original.Count==0)continue;
                    var grounded=PcgForestScatter.Ground(map,original,forest,surface);
                    var repeated=PcgForestScatter.Ground(map,original,forest,surface);
                    if(original.Count!=grounded.Count)throw new Exception("Grounding changed tree count");
                    bool rejected=false;
                    try{PcgForestScatter.Ground(map,original,forest,new MissingSurface{Map=map});}catch(InvalidOperationException){rejected=true;}
                    if(!rejected)throw new Exception("Missing surface silently fell back");
                    var terrain=PcgProtectedTerrainGeometry.Detail(surface,Mathf.Max(0,col-1),Mathf.Max(0,row-1),34,map.MinHeight-5,"Grounding terrain");
                    var terrainGo=new GameObject("Unsaved grounding terrain");var collider=terrainGo.AddComponent<MeshCollider>();collider.sharedMesh=terrain;
                    var near=PcgWorldForest.Detail(grounded,forest,"Grounded near trees");var far=PcgWorldForest.Overview(grounded,"Grounded far trees");
                    try
                    {
                        Physics.SyncTransforms();var nearVertices=near.vertices;var farVertices=far.vertices;int vertexOffset=0;
                        for(int i=0;i<grounded.Count;i++)
                        {
                            var before=original[i];var tree=grounded[i];
                            if(before.cellId!=tree.cellId||before.variant!=tree.variant||before.height!=tree.height||before.position.x!=tree.position.x||before.position.z!=tree.position.z)
                                throw new Exception("Grounding changed ecological selection");
                            if(tree.position!=repeated[i].position)throw new Exception("Grounding nondeterministic");
                            float shift=Mathf.Abs(tree.position.y-before.position.y);report.maxShift=Mathf.Max(report.maxShift,shift);if(shift>.0001f)report.shifted++;
                            if(!surface.TrySample(tree.position.x,tree.position.z,out float centre))throw new Exception("Tree centre missing");
                            report.maxCentreLowering=Mathf.Max(report.maxCentreLowering,centre-tree.position.y);
                            report.variants[tree.variant]++;report.trees++;
                            var model=forest.variants[tree.variant].vertices;float lowest=model.Min(v=>v.y),scale=tree.height/forest.referenceHeight;
                            foreach(var v in model)
                            {
                                var expected=tree.position+v*scale;
                                float error=Vector3.Distance(expected,nearVertices[vertexOffset++]);report.maxNearError=Mathf.Max(report.maxNearError,error);report.nearVertices++;
                                if(error>.0003f)throw new Exception("Combined near mesh moved a tree");
                            }
                            foreach(var baseVertex in model.Where(v=>v.y<=lowest+.00001f).Distinct())
                            {
                                var p=tree.position+baseVertex*scale;
                                if(!surface.TrySample(p.x,p.z,out float ground))throw new Exception("Root point missing");
                                if(!collider.Raycast(new Ray(new Vector3(p.x,map.MaxHeight+100,p.z),Vector3.down),out var hit,10000))throw new Exception("Tree root outside terrain mesh");
                                float delta=Mathf.Abs(hit.point.y-ground);report.maxRayError=Mathf.Max(report.maxRayError,delta);
                                if(delta>.002f)throw new Exception("Root collider/query mismatch");
                                float gap=p.y-hit.point.y;report.maxNewFloat=Mathf.Max(report.maxNewFloat,gap);
                                report.maxOldFloat=Mathf.Max(report.maxOldFloat,before.position.y+baseVertex.y*scale-hit.point.y);
                                if(gap>.002f)throw new Exception("Trunk base floats above slope");report.baseChecks++;
                            }
                            for(int k=0;k<8;k++){if(farVertices[i*8+k]!=tree.position)throw new Exception("Proxy anchor differs from grounded tree");report.proxyAnchors++;}
                        }
                        if(vertexOffset!=nearVertices.Length||farVertices.Length!=grounded.Count*8)throw new Exception("Unexpected generated vertex layout");
                        if(!captured&&grounded.Count>5)
                        {
                            Capture(chunk,terrainGo,near,far,original,grounded);
                            captured=true;report.captureChunk=chunk;
                        }
                        report.chunks++;
                    }
                    finally{Object.DestroyImmediate(terrainGo);Object.DestroyImmediate(terrain);Object.DestroyImmediate(near);Object.DestroyImmediate(far);}
                }
                if(report.trees<10||report.shifted==0||report.variants.Any(v=>v==0)||!captured)throw new Exception("Insufficient real forest coverage");
                File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(report,true));
                File.WriteAllText(Path.Combine(output,"verified.txt"),$"PASS: {report.trees} trees in {report.chunks} real chunks; ecology/XZ/variants unchanged; {report.baseChecks} actual model-base collider checks; {report.proxyAnchors} far anchors agree. Local screenshots only; production LOD not integrated.\n");
                EditorApplication.Exit(0);

                void Capture(int chunk,GameObject ground,Mesh near,Mesh far,List<PcgForestTree> oldTrees,List<PcgForestTree> trees)
                {
                    var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));material.SetColor("_BaseColor",new Color(.66f,.7f,.73f));material.SetFloat("_Smoothness",0);
                    var groundFilter=ground.AddComponent<MeshFilter>();groundFilter.sharedMesh=ground.GetComponent<MeshCollider>().sharedMesh;
                    ground.AddComponent<MeshRenderer>().sharedMaterial=material;
                    var foliage=new GameObject("Unsaved forest");var filter=foliage.AddComponent<MeshFilter>();var renderer=foliage.AddComponent<MeshRenderer>();
                    var old=PcgWorldForest.Detail(oldTrees,forest,"Old roots on new surface");
                    var camera=new GameObject("Grounding review camera").AddComponent<Camera>();camera.enabled=false;
                    var light=new GameObject("Grounding sun").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.2f;light.transform.rotation=Quaternion.Euler(38,-45,0);
                    int index=Enumerable.Range(0,trees.Count).OrderByDescending(i=>Mathf.Abs(trees[i].position.y-oldTrees[i].position.y)).First();
                    var target=trees[index].position+Vector3.up*1.3f;
                    camera.transform.position=target+new Vector3(10,8,-15);camera.transform.LookAt(target);
                    camera.fieldOfView=45;camera.nearClipPlane=.1f;camera.farClipPlane=300;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.67f,.75f,.80f);
                    var rt=new RenderTexture(1280,800,24);rt.Create();camera.targetTexture=rt;
                    try
                    {
                        Save("before-near",old,forest.nearMaterial);Save("grounded-near",near,forest.nearMaterial);Save("grounded-proxy",far,forest.overviewMaterial);
                        File.WriteAllText(Path.Combine(output,"capture.txt"),$"Real chunk {chunk}; local camera {camera.transform.position:R}, target {target:R}; tree cell {trees[index].cellId}, root before {oldTrees[index].position:R}, after {trees[index].position:R}. Same camera/materials, candidate terrain; no production scene.\n");
                        void Save(string name,Mesh mesh,Material mat)
                        {
                            filter.sharedMesh=mesh;renderer.sharedMaterial=mat;camera.Render();camera.Render();var prior=RenderTexture.active;RenderTexture.active=rt;
                            var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();
                            File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());Object.DestroyImmediate(image);RenderTexture.active=prior;
                        }
                    }
                    finally{camera.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(camera.gameObject);Object.DestroyImmediate(light.gameObject);Object.DestroyImmediate(foliage);Object.DestroyImmediate(old);Object.DestroyImmediate(material);}
                }
            }
            catch(Exception e){Debug.LogException(e);if(output!=null)File.WriteAllText(Path.Combine(output,"verified.txt"),"FAIL\n"+e);EditorApplication.Exit(1);}
        }
    }
}
