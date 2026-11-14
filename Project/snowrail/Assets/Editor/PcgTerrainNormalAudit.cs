using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgTerrainNormalAudit
    {
        [Serializable] sealed class Result
        {public int chunks,matchedVertices;public long nearBefore,nearAfter,farBefore,farAfter;public float maxSharedNormalDelta;public double oldImageMeanError,newImageMeanError;}
        public static Mesh Read(string path)
        {
            var data=MapMeshFile.Read(path);var mesh=new Mesh{indexFormat=IndexFormat.UInt32};
            mesh.vertices=data.vertices;mesh.normals=data.normals;mesh.colors32=data.colors;mesh.uv=data.uv;mesh.triangles=data.triangles;mesh.RecalculateBounds();return mesh;
        }
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_NORMAL_AUDIT");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent output required.");
                Directory.CreateDirectory(output);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var farSaved=AssetDatabase.LoadAllAssetsAtPath("Assets/LocalP1World/SharedSurface/Overview.asset").OfType<Mesh>().ToDictionary(m=>m.name);
                var presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var result=new Result();
                foreach(int anchor in new[]{198,214,77})
                {
                    var source=new SortedDictionary<int,Mesh>();
                    int column=anchor%38,row=anchor/38;
                    for(int r=row-1;r<=row+1;r++)for(int c=column-1;c<=column+2;c++)
                    {int id=r*38+c;source.Add(id,Read("Assets/StreamingAssets/WildernessChunks/P1SharedSurface/Terrain"+id.ToString("D4")+".bytes"));}
                    var field=new PcgTerrainNormalField(source.Values);
                    var near=new[]{Object.Instantiate(source[anchor]),Object.Instantiate(source[anchor+1])};
                    var far=new[]{Object.Instantiate(farSaved["Overview"+anchor.ToString("D4")]),Object.Instantiate(farSaved["Overview"+(anchor+1).ToString("D4")])};
                    Color32[] oldNear=null,oldFar=null,newNear=null,newFar=null;
                    if(anchor==198){oldNear=Capture(near,presentation.terrainMaterial,"old-near");oldFar=Capture(far,presentation.terrainMaterial,"old-far");}
                    for(int i=0;i<2;i++)
                    {
                        result.nearBefore+=PcgTerrainMeshAppearance.Payload(near[i]);result.farBefore+=PcgTerrainMeshAppearance.Payload(far[i]);
                        foreach(var mesh in new[]{near[i],far[i]})
                        {
                            var p=mesh.vertices;var indices=mesh.triangles;var colors=mesh.colors32;var normals=mesh.normals;
                            field.Apply(mesh);var changed=mesh.normals;
                            for(int j=0;j<normals.Length;j++)if(normals[j].y<=1e-5f&&!normals[j].Equals(changed[j]))throw new Exception("Changed hard wall normal");
                            PcgTerrainMeshAppearance.Compact(mesh);
                            var packed=mesh.vertices;var packedIndices=mesh.triangles;var packedColors=mesh.colors32;
                            if(indices.Length!=packedIndices.Length)throw new Exception("Triangle count changed");
                            for(int j=0;j<indices.Length;j++)if(!p[indices[j]].Equals(packed[packedIndices[j]])||!colors[indices[j]].Equals(packedColors[packedIndices[j]]))throw new Exception("Geometry/color changed");
                        }
                        var exact=new Dictionary<Vector3,Vector3>();var np=near[i].vertices;var nn=near[i].normals;
                        for(int j=0;j<np.Length;j++)if(nn[j].y>1e-5f)exact[np[j]]=nn[j];
                        var fp=far[i].vertices;var fn=far[i].normals;
                        for(int j=0;j<fp.Length;j++)if(fn[j].y>1e-5f&&exact.TryGetValue(fp[j],out var normal))
                        {result.matchedVertices++;float delta=Vector3.Distance(normal,fn[j]);result.maxSharedNormalDelta=Mathf.Max(delta,result.maxSharedNormalDelta);if(delta>1e-6f)throw new Exception("Same position near/far normal mismatch");}
                        result.nearAfter+=PcgTerrainMeshAppearance.Payload(near[i]);result.farAfter+=PcgTerrainMeshAppearance.Payload(far[i]);result.chunks++;
                    }
                    if(anchor==198){newNear=Capture(near,presentation.terrainMaterial,"new-near");newFar=Capture(far,presentation.terrainMaterial,"new-far");result.oldImageMeanError=Error(oldNear,oldFar);result.newImageMeanError=Error(newNear,newFar);}
                    foreach(var mesh in source.Values.Concat(near).Concat(far))Object.DestroyImmediate(mesh);
                }
                if(result.newImageMeanError>=result.oldImageMeanError)throw new Exception("Shared field did not reduce actual near/far image difference");
                File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(result,true));
                File.WriteAllText(Path.Combine(output,"verified.txt"),"PASS: six actual saved terrain chunks; indexed geometry/color exact, hard walls unchanged, near/far shared positions have identical normals. Actual static near/far image difference reduced. No PCG/map preparation, scene/asset saves or runtime transition acceptance.\n");EditorApplication.Exit(0);

                Color32[] Capture(Mesh[] meshes,Material material,string name)
                {
                    var objects=new List<GameObject>();var bounds=meshes[0].bounds;bounds.Encapsulate(meshes[1].bounds);
                    foreach(var mesh in meshes){var go=new GameObject("Normal comparison");go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;objects.Add(go);}
                    var camera=new GameObject("Normal camera").AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.orthographicSize=50;camera.nearClipPlane=.1f;camera.farClipPlane=500;
                    var focus=bounds.center;focus.y=bounds.max.y;camera.transform.position=focus+new Vector3(45,65,-70);camera.transform.LookAt(focus);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.67f,.75f,.80f);
                    var sun=new GameObject("Normal sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.15f;sun.transform.rotation=Quaternion.Euler(38,-45,0);
                    var rt=RenderTexture.GetTemporary(1280,800,24);var texture=new Texture2D(1280,800,TextureFormat.RGB24,false);var previous=RenderTexture.active;
                    try{camera.targetTexture=rt;camera.Render();camera.Render();RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,1280,800),0,0);texture.Apply();File.WriteAllBytes(Path.Combine(output,name+".png"),texture.EncodeToPNG());return texture.GetPixels32();}
                    finally{camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(texture);Object.DestroyImmediate(camera.gameObject);Object.DestroyImmediate(sun.gameObject);foreach(var go in objects)Object.DestroyImmediate(go);}
                }
            }
            catch(Exception e){if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static double Error(Color32[] a,Color32[] b)
        {double sum=0;for(int i=0;i<a.Length;i++)sum+=Math.Abs(a[i].r-b[i].r)+Math.Abs(a[i].g-b[i].g)+Math.Abs(a[i].b-b[i].b);return sum/(a.Length*3);}
    }
}
