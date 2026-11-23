using System;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgLakeBankReview
    {
        [Serializable] sealed class Shot {public int crossing;public Vector3 target,eye;}
        [Serializable] sealed class Views {public Shot[] shots;}
        public static void Run()
        {
            bool guard=Environment.GetEnvironmentVariable("P1_GUARD_BANK")=="1";
            string folder="Assets/LocalSandboxCache/LakeBankShoulder"+(guard?"Guarded":"");
            string output=Environment.GetEnvironmentVariable("P1_BANK_REVIEW");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||Directory.Exists(folder)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Fresh independent review required");
                var shots=JsonUtility.FromJson<Views>(File.ReadAllText(Path.Combine(output,"../river-crossing-view-v01/views.json"))).shots;
                var scene=EditorSceneManager.OpenScene("Assets/LocalSandboxCache/RiverCrossingView/RiverCrossingView.unity");
                var profile=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var old=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>("Assets/LocalSandboxCache/RiverForestReview/RiverWithShoreOverview.asset");
                if(old.world!=profile.world||old.shoreRings!=0||old.lakeBankWidth!=0)throw new Exception("Incorrect reference surface");
                Directory.CreateDirectory(folder);AssetDatabase.Refresh();
                var recipe=UnityEngine.Object.Instantiate(old);recipe.name="LakeBankShoulder";recipe.lakeBankWidth=4.8f;recipe.lakeBankClearance=guard?4.8f:0;
                AssetDatabase.CreateAsset(recipe,folder+"/LakeBankShoulder.asset");
                var map=recipe.world.LoadMapData();recipe.world.LoadFinalRail(map);
                var src=new MapProtectedSurface(map,old);var dst=new MapProtectedSurface(map,recipe);
                var camera=scene.GetRootGameObjects().Select(x=>x.GetComponent<Camera>()).Single(c=>c);
                int samples=0;float maxSeat=0;
                using(var table=new StreamWriter(Path.Combine(output,"section.csv"))){
                    table.WriteLine("x,z,cell,kind,protected,rawHeight,originalCentre,shoulderCentre,originalSurface,shoulderSurface");
                    for(int i=0;i<=112;i++){
                        float x=198+i*.25f,z=112.5f;
                        var c=PcgWorldTerrainGeometry.SampleCell(map,x,z);
                        if(!src.TrySample(x,z,out float a)||!dst.TrySample(x,z,out float b))throw new Exception("Section leaves surface");
                        table.WriteLine(FormattableString.Invariant($"{x},{z},{c.Index},{(c.IsLake?"lake":c.HasWater?"wet":"dry")},{dst.IsProtected(c.Index)},{c.Height:R},{src.Centre(c.Index).y:R},{dst.Centre(c.Index).y:R},{a:R},{b:R}"));
                    }
                }
                for(int i=0;i<shots.Length;i++){
                    var s=shots[i];var root=scene.GetRootGameObjects().Single(g=>g.name==$"Crossing {s.crossing} endpoint {i}");
                    foreach(var o in scene.GetRootGameObjects().Where(g=>g.name.StartsWith("Crossing ")))o.SetActive(o==root);
                    var baseline=root.transform.Find($"Terrain{i}-1").gameObject;
                    int col,row;var cell=PcgWorldTerrainGeometry.SampleCell(map,s.target.x,s.target.z);
                    col=Mathf.Clamp(cell.Index%map.Cols-24,0,map.Cols-48);row=Mathf.Clamp(cell.Index/map.Cols-24,0,map.Rows-48);
                    camera.transform.position=s.eye;camera.transform.LookAt(s.target);
                    foreach(var f in root.GetComponentsInChildren<MeshFilter>().Where(f=>f.name.StartsWith("Existing"))){
                        var m=f.sharedMesh;var v=m.vertices;var t=m.triangles;
                        void Check(Vector3 p){
                            if(!src.TrySample(p.x,p.z,out float a)||!dst.TrySample(p.x,p.z,out float b))throw new Exception("Missing engineering seat "+p);
                            samples++;maxSeat=Mathf.Max(maxSeat,Mathf.Abs(a-b));
                        }
                        foreach(var point in v)Check(point);
                        for(int j=0;j<t.Length;j+=3)Check((v[t[j]]+v[t[j+1]]+v[t[j+2]])/3);
                    }
                    if(maxSeat>.0002f)throw new Exception("Roadbed or engineering seat moved: "+maxSeat);
                    baseline.SetActive(false);
                    var mesh=PcgProtectedTerrainGeometry.Detail(dst,col,row,48,map.MinHeight-5,"Apron"+i);
                    PcgTerrainMeshAppearance.Apply(mesh,map,profile);new PcgTerrainNormalField(new[]{mesh}).Apply(mesh);PcgTerrainMeshAppearance.Compact(mesh);
                    AssetDatabase.CreateAsset(mesh,folder+"/"+mesh.name+".asset");
                    var go=new GameObject(mesh.name);go.transform.SetParent(root.transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=profile.terrainMaterial;
                    PcgShoreSurfaceReview.Capture(camera,Path.Combine(output,$"shoulder-{i}.png"));
                }
                var first=shots[0];foreach(var o in scene.GetRootGameObjects().Where(g=>g.name.StartsWith("Crossing ")))o.SetActive(o.name==$"Crossing {first.crossing} endpoint 0");
                camera.transform.position=first.eye;camera.transform.LookAt(first.target);AssetDatabase.SaveAssets();
                if(!EditorSceneManager.SaveScene(scene,folder+"/LakeBankReview.unity"))throw new Exception("Save failed");
                File.WriteAllText(Path.Combine(output,"review.txt"),$"4 paired poses from existing review, 4.8m shoulder, clearance={recipe.lakeBankClearance}, 113 section samples. {samples} actual rail/engineering vertex and face-centre locations (includes repeats across endpoints); max change {maxSeat:R}. No whole-world meshes or daily scene regenerated. Profile="+AssetDatabase.GetAssetPath(recipe));EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
