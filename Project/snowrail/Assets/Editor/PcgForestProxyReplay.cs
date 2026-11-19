using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgForestProxyReplay
    {
        [Serializable] sealed class SavedMesh
        {
            public Vector3[] positions;public Vector2[] uv,sizes,ground;public Color32[] colors;public int[] indices;public Bounds bounds;
            public Mesh Restore(bool normals=false)
            {
                var mesh=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.vertices=positions;mesh.triangles=indices;
                if(uv.Length>0)mesh.uv=uv;if(sizes.Length>0)mesh.uv2=sizes;if(ground.Length>0)mesh.SetUVs(2,new List<Vector2>(ground));
                if(colors.Length>0)mesh.colors32=colors;if(normals)mesh.RecalculateNormals();mesh.bounds=bounds;return mesh;
            }
        }
        [Serializable] sealed class Fixture {public PcgForestTree[] trees;public SavedMesh terrain,legacy,draped;}
        [Serializable] sealed class Result
        {
            public string scope;public int trees,oldReferencePixels,oldMissingPixels,newReferencePixels,newMissingPixels;
            public long oldPayload,newPayload,uncompactedPayload,existingWorldOverviewPayload;public int oldVertices,newVertices,uncompactedVertices,existingWorldTrees,existingWorldChunks;
        }
        public static void Run()
        {
            string folder=Environment.GetEnvironmentVariable("P1_PROXY_SURFACE_AUDIT");
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||string.IsNullOrEmpty(folder))throw new Exception("Independent project/output required");
                var fixture=JsonUtility.FromJson<Fixture>(File.ReadAllText(Path.Combine(folder,"local-render-fixture.json")));
                if(fixture.trees==null)
                {
                    // Older diagnostic records omitted the non-Serializable tree struct.
                    // Recover only rendering data encoded in each legacy eight-vertex proxy.
                    var old=fixture.legacy;if(old.positions.Length%8!=0)throw new Exception("Invalid recorded proxy groups");
                    fixture.trees=new PcgForestTree[old.positions.Length/8];
                    for(int i=0;i<fixture.trees.Length;i++)
                    {
                        int k=i*8;
                        for(int j=1;j<8;j++)if(old.positions[k+j]!=old.positions[k]||old.sizes[k+j]!=old.sizes[k]||old.colors[k+j].g!=old.colors[k].g)
                            throw new Exception("Recorded proxy has inconsistent tree identity");
                        fixture.trees[i]=new PcgForestTree{cellId=-1,position=old.positions[k],height=old.sizes[k].y,variant=old.colors[k].g};
                    }
                }
                bool compact=Array.IndexOf(Environment.GetCommandLineArgs(),"-compactForestProxy")>=0;
                string output=Path.Combine(folder,compact?"compact-replay":"replay");Directory.CreateDirectory(output);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var forest=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath).vegetation;
                const string materialPath="Assets/Settings/ArtGuides/P1GroundForestOverview.mat";
                var groundMaterial=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if(!groundMaterial)
                {
                    var shader=Shader.Find("Snowrail/Journey Forest Ground Proxy");if(!shader)throw new Exception("Ground shader missing");
                    groundMaterial=new Material(forest.overviewMaterial){shader=shader,name="P1GroundForestOverview"};
                    AssetDatabase.CreateAsset(groundMaterial,materialPath);AssetDatabase.SaveAssets();
                }
                var legacy=PcgWorldForest.Overview(fixture.trees,"Legacy proxy replay");var draped=fixture.draped.Restore();var terrain=fixture.terrain.Restore(true);
                long uncompactedPayload=Payload(draped);int uncompactedVertices=draped.vertexCount;
                if(compact)
                {
                    PcgForestGroundProxy.Compact(draped);
                    var p=draped.vertices;var t=draped.uv;var s=draped.uv2;var g=new List<Vector2>();draped.GetUVs(2,g);var c=draped.colors32;var indices=draped.triangles;
                    if(indices.Length!=fixture.draped.indices.Length)throw new Exception("Compaction changed triangles");
                    for(int i=0;i<indices.Length;i++)
                    {
                        int a=indices[i],b=fixture.draped.indices[i];
                        if(!p[a].Equals(fixture.draped.positions[b])||!t[a].Equals(fixture.draped.uv[b])||!s[a].Equals(fixture.draped.sizes[b])
                            ||!g[a].Equals(fixture.draped.ground[b])||!c[a].Equals(fixture.draped.colors[b]))throw new Exception("Compaction changed a rendered attribute");
                    }
                }
                var ground=new GameObject("Recorded terrain");ground.AddComponent<MeshFilter>().sharedMesh=terrain;
                var gray=new Material(Shader.Find("Universal Render Pipeline/Lit"));gray.SetColor("_BaseColor",new Color(.66f,.7f,.73f));gray.SetFloat("_Smoothness",0);
                var groundRenderer=ground.AddComponent<MeshRenderer>();groundRenderer.sharedMaterial=gray;
                var icon=new GameObject("Recorded trees");var filter=icon.AddComponent<MeshFilter>();var renderer=icon.AddComponent<MeshRenderer>();
                var marker=new Texture2D(1,1,TextureFormat.RGBA32,false);marker.SetPixel(0,0,Color.magenta);marker.Apply();
                var oldDiagnostic=new Material(forest.overviewMaterial);oldDiagnostic.SetTexture("_MainTex",marker);
                var newDiagnostic=new Material(groundMaterial);newDiagnostic.SetTexture("_MainTex",marker);
                var camera=new GameObject("Replay camera").AddComponent<Camera>();camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.67f,.75f,.80f);
                camera.orthographic=true;camera.orthographicSize=32;camera.nearClipPlane=.1f;camera.farClipPlane=500;
                camera.transform.position=new Vector3(terrain.bounds.center.x,terrain.bounds.max.y+100,terrain.bounds.center.z);camera.transform.rotation=Quaternion.LookRotation(Vector3.down,Vector3.forward);
                var sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.2f;sun.transform.rotation=Quaternion.Euler(38,-45,0);
                var rt=new RenderTexture(1280,800,24);rt.Create();camera.targetTexture=rt;
                var oldReference=Pixels(legacy,oldDiagnostic,false);var oldActual=Pixels(legacy,oldDiagnostic,true);
                var reference=Pixels(draped,newDiagnostic,false);var actual=Pixels(draped,newDiagnostic,true);
                var report=new Result{scope="Replay of saved real chunk198, no map load or PCG. Original shader/material for legacy vertices; separate saved ground-proxy material for draped vertices. Orthographic GPU occlusion test, not entire-world LOD/performance acceptance.",trees=fixture.trees.Length,
                    oldVertices=legacy.vertexCount,newVertices=draped.vertexCount,oldPayload=Payload(legacy),newPayload=Payload(draped),uncompactedVertices=uncompactedVertices,uncompactedPayload=uncompactedPayload};
                foreach(string guid in AssetDatabase.FindAssets("t:Mesh",new[]{PcgWorldEnvironment.Folder+"/Forest"}))
                {
                    var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath(guid));
                    if(!mesh||mesh.vertexCount%8!=0)throw new Exception("Existing forest overview format changed");
                    report.existingWorldChunks++;report.existingWorldTrees+=mesh.vertexCount/8;report.existingWorldOverviewPayload+=Payload(mesh);
                }
                for(int i=0;i<reference.Length;i++)
                {
                    if(Pink(oldReference[i])){report.oldReferencePixels++;if(!Pink(oldActual[i]))report.oldMissingPixels++;}
                    if(Pink(reference[i])){report.newReferencePixels++;if(!Pink(actual[i]))report.newMissingPixels++;}
                }
                File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(report,true));
                Save("legacy-marker",oldActual);Save("draped-marker",actual);
                Save("legacy-overhead",Pixels(legacy,forest.overviewMaterial,true));Save("draped-overhead",Pixels(draped,groundMaterial,true));
                camera.orthographic=false;camera.fieldOfView=45;camera.transform.position=new Vector3(476.934082f,31.1278381f,237.9086f);camera.transform.LookAt(new Vector3(466.934082f,23.1278381f,252.9086f));
                Save("legacy-oblique",Pixels(legacy,forest.overviewMaterial,true));Save("draped-oblique",Pixels(draped,groundMaterial,true));
                if(report.oldReferencePixels<50||report.oldMissingPixels==0||report.newReferencePixels<50||report.newMissingPixels!=0)throw new Exception("Replay coverage/positive control failed; see report");
                camera.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);
                foreach(var obj in new Object[]{camera.gameObject,sun.gameObject,icon,ground,legacy,draped,terrain,gray,oldDiagnostic,newDiagnostic,marker})Object.DestroyImmediate(obj);
                File.WriteAllText(Path.Combine(output,"verified.txt"),$"PASS: original legacy shader visible; legacy missing {report.oldMissingPixels}/{report.oldReferencePixels}, draped missing {report.newMissingPixels}/{report.newReferencePixels}. Compact={compact}; payload {uncompactedPayload} -> {report.newPayload}; exact indexed attributes preserved. Saved local geometry only, no full-map preparation.\n");EditorApplication.Exit(0);

                Color32[] Pixels(Mesh mesh,Material mat,bool showGround)
                {
                    filter.sharedMesh=mesh;renderer.sharedMaterial=mat;groundRenderer.enabled=showGround;camera.Render();camera.Render();var previous=RenderTexture.active;RenderTexture.active=rt;
                    var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();var data=image.GetPixels32();Object.DestroyImmediate(image);RenderTexture.active=previous;return data;
                }
                void Save(string name,Color32[] data)
                {
                    var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);image.SetPixels32(data);image.Apply();var bytes=image.EncodeToPNG();
                    File.WriteAllBytes(Path.Combine(output,name+".png"),bytes);Object.DestroyImmediate(image);
                    if(compact)
                    {
                        var before=File.ReadAllBytes(Path.Combine(folder,"replay",name+".png"));
                        if(before.Length!=bytes.Length)throw new Exception("Compaction render size changed: "+name);
                        for(int i=0;i<bytes.Length;i++)if(before[i]!=bytes[i])throw new Exception("Compaction changed rendered pixels: "+name);
                    }
                }
            }
            catch(Exception e){Debug.LogException(e);if(folder!=null)File.WriteAllText(Path.Combine(folder,"replay-failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static bool Pink(Color32 c)=>c.r>220&&c.b>220&&c.g<30;
        static long Payload(Mesh mesh){long bytes=mesh.GetIndexCount(0)*(mesh.indexFormat==UnityEngine.Rendering.IndexFormat.UInt16?2L:4L);for(int i=0;i<mesh.vertexBufferCount;i++)bytes+=(long)mesh.vertexCount*mesh.GetVertexBufferStride(i);return bytes;}
    }
}
