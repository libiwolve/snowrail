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
    public static class PcgWindowGroveArt
    {
        const string Folder="Assets/LocalSandboxCache/WindowGroves";
        public static void Run(){
            string output=Environment.GetEnvironmentVariable("P1_WINDOW_GROVES");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||Directory.Exists(Folder))throw new Exception("Fresh independent grove art required");
                var scene=EditorSceneManager.OpenScene("Assets/LocalSandboxCache/SnowFootArt/SnowFoot.unity");
                var source=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/LocalSandboxCache/SnowFootArt/SnowFoot.asset");
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                T Copy<T>(T original,string name)where T:ScriptableObject{
                    var clone=Object.Instantiate(original);clone.name=name;AssetDatabase.CreateAsset(clone,Folder+"/"+name+".asset");return clone;
                }
                var p=Copy(source,"WindowLandscape");var f=Copy(source.vegetation,"WindowForest");var distribution=Copy(f.woodland,"WindowGroves");
                distribution.groves=new[]{
                    new PcgWoodlandDistribution.Grove{name="驶入林缘",centre=new Vector2(1744,444),radii=new Vector2(25,27),weight=.83f},
                    new PcgWoodlandDistribution.Grove{name="贴近车窗的林角",centre=new Vector2(1813,546),radii=new Vector2(18,20),weight=.84f},
                    new PcgWoodlandDistribution.Grove{name="山前中景林团",centre=new Vector2(1767,578),radii=new Vector2(40,23),weight=.81f},
                    new PcgWoodlandDistribution.Grove{name="林缘疏树",centre=new Vector2(1795,565),radii=new Vector2(22,18),weight=.59f}
                };
                f.woodland=distribution;p.vegetation=f;EditorUtility.SetDirty(distribution);EditorUtility.SetDirty(f);EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
                var cam=GameObject.Find("东岭画面").GetComponent<Camera>();
                void Window(Vector3 eye){
                    cam.orthographic=false;cam.fieldOfView=64;
                    var side=new Vector3(-.85658f,0,.51601f);var forward=new Vector3(.51601f,0,.85658f);
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(side+forward*.18f-Vector3.up*.035f));
                }
                Window(new Vector3(1832.60f,7,536.12f));PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"before.png"));
                var root=GameObject.Find("东岭 · 雪地与成片树林");
                foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("EastTrees")).ToArray())Object.DestroyImmediate(renderer.gameObject);
                var map=p.world.LoadMapData();p.world.LoadFinalRail(map);var ground=new MapProtectedSurface(map,p.sharedSurface);
                int size=p.chunkCells,cols=Mathf.CeilToInt(map.Cols/(float)size);var all=new List<PcgForestTree>();
                for(int row=8;row<=14;row++)for(int col=28;col<=36;col++){
                    int x=col*size,z=row*size,id=row*cols+col;
                    var trees=PcgForestScatter.Ground(map,PcgForestScatter.Filter(map,PcgForestScatter.Candidates(map,p.world.settings.biome,f,x,z,size,size),f),f,ground);
                    if(trees.Count==0)continue;all.AddRange(trees);
                    var mesh=PcgWorldForest.Detail(trees,f,"EastTrees"+id);AssetDatabase.CreateAsset(mesh,Folder+"/"+mesh.name+".asset");
                    var go=new GameObject(mesh.name);go.transform.SetParent(root.transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=f.nearMaterial;
                }
                PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"window.png"));
                Window(new Vector3(1766.27f,7.14f,424.33f));PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"approach.png"));
                Window(new Vector3(1799.47f,7.12f,480.29f));PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"between.png"));
                var offset=new Vector3(55,104,-104);cam.orthographic=true;cam.orthographicSize=84;cam.transform.SetPositionAndRotation(new Vector3(1810,13,574)+offset,Quaternion.LookRotation(-offset));
                PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"ridge.png"));
                if(!EditorSceneManager.SaveScene(scene,Folder+"/WindowGroves.unity"))throw new IOException("Could not save grove art");
                AssetDatabase.SaveAssets();File.WriteAllText(Path.Combine(output,"saved.txt"),Folder+"/WindowGroves.unity; static art only. Shared ecological/terrain/rail clearance applied; "+all.Count+" trees in eastern study area. Local land tint unchanged.");EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
