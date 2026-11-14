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
    public static class PcgRainForestArt
    {
        const string Folder="Assets/LocalSandboxCache/RainForestArt";
        public static void Views(){
            string output=Environment.GetEnvironmentVariable("P1_RAIN_FOREST_ART");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent picture required");
                EditorSceneManager.OpenScene(Folder+"/RainForestArt.unity");
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Folder+"/RainLandscape.asset");
                var cam=GameObject.Find("东岭画面").GetComponent<Camera>();cam.orthographic=false;cam.fieldOfView=64;
                var forward=new Vector3(.51601f,0,.85658f);var side=new Vector3(-.85658f,0,.51601f);
                cam.transform.SetPositionAndRotation(new Vector3(1799.47f,7.12f,480.29f),Quaternion.LookRotation(forward+side*.18f-Vector3.up*.03f));
                PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"track-forward.png"));
                var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var surface=new MapProtectedSurface(map,p.sharedSurface);
                var poles=PcgTracksideLineArt.Plan(map,surface,rail,p.tracksideLine);var fallen=poles.First(t=>t.fallen);
                var focus=Vector3.Lerp(fallen.root,fallen.top,.5f);
                var offset=side*9-forward*15+Vector3.up*9;
                cam.orthographic=true;cam.orthographicSize=10;cam.transform.SetPositionAndRotation(focus+offset,Quaternion.LookRotation(-offset));
                PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"fallen-close.png"));
                var standing=poles.Where(t=>!t.fallen&&t.arc>fallen.arc).First();focus=standing.root+Vector3.up*2;
                offset=side*11-forward*18+Vector3.up*6;cam.orthographicSize=9;cam.transform.SetPositionAndRotation(focus+offset,Quaternion.LookRotation(-offset));
                PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"standing-line.png"));
                EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(output,"views-failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        public static void Run(){
            string output=Environment.GetEnvironmentVariable("P1_RAIN_FOREST_ART");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||Directory.Exists(Folder))throw new Exception("Fresh independent rain-forest art required");
                var scene=EditorSceneManager.OpenScene("Assets/LocalSandboxCache/SnowFootArt/SnowFoot.unity");
                var source=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/LocalSandboxCache/SnowFootArt/SnowFoot.asset");
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                T Copy<T>(T original,string name)where T:ScriptableObject{var clone=Object.Instantiate(original);clone.name=name;AssetDatabase.CreateAsset(clone,Folder+"/"+name+".asset");return clone;}
                var p=Copy(source,"RainLandscape");var f=Copy(source.vegetation,"RainForest");var distribution=Copy(f.woodland,"TwoLayerForest");
                var rain=ScriptableObject.CreateInstance<PcgPrecipitationWoodland>();rain.originalRain=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Settings/LongJourneyP1/OriginalRainField.json");
                rain.CheckSourceSamples();AssetDatabase.CreateAsset(rain,Folder+"/Precipitation.asset");distribution.precipitation=rain;distribution.groves=new PcgWoodlandDistribution.Grove[0];
                f.woodland=distribution;p.vegetation=f;
                var line=ScriptableObject.CreateInstance<PcgTracksideLineProfile>();AssetDatabase.CreateAsset(line,Folder+"/TracksideLine.asset");p.tracksideLine=line;
                EditorUtility.SetDirty(distribution);EditorUtility.SetDirty(f);EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
                var cam=GameObject.Find("东岭画面").GetComponent<Camera>();
                void Window(Vector3 eye){
                    cam.orthographic=false;cam.fieldOfView=64;var side=new Vector3(-.85658f,0,.51601f);var forward=new Vector3(.51601f,0,.85658f);
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(side+forward*.18f-Vector3.up*.035f));
                }
                Window(new Vector3(1832.60f,7,536.12f));PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"before.png"));
                var root=GameObject.Find("东岭 · 雪地与成片树林");
                foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("EastTrees")).ToArray())Object.DestroyImmediate(renderer.gameObject);
                var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var ground=new MapProtectedSurface(map,p.sharedSurface);
                var poles=PcgTracksideLineArt.Plan(map,ground,rail,line);var lineMesh=PcgTracksideLineArt.Build(poles,line);
                AssetDatabase.CreateAsset(lineMesh,Folder+"/TracksideLineMesh.asset");
                var lineObject=new GameObject("沿线旧电线 · 等弧长布点");lineObject.AddComponent<MeshFilter>().sharedMesh=lineMesh;lineObject.AddComponent<MeshRenderer>().sharedMaterial=f.nearMaterial;
                int size=p.chunkCells,cols=Mathf.CeilToInt(map.Cols/(float)size);int total=0,interior=0;
                for(int row=8;row<=14;row++)for(int col=28;col<=36;col++){
                    int x=col*size,z=row*size,id=row*cols+col;
                    var trees=PcgForestScatter.Ground(map,PcgForestScatter.Filter(map,PcgForestScatter.Candidates(map,p.world.settings.biome,f,x,z,size,size),f),f,ground)
                        .Where(t=>PcgTracksideLineArt.ClearsTree(t,poles)).ToList();
                    if(trees.Count==0)continue;total+=trees.Count;interior+=trees.Count(t=>map.Cells[t.cellId].WaterDist>=20);
                    var mesh=PcgWorldForest.Detail(trees,f,"EastTrees"+id);AssetDatabase.CreateAsset(mesh,Folder+"/"+mesh.name+".asset");
                    var go=new GameObject(mesh.name);go.transform.SetParent(root.transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=f.nearMaterial;
                }
                PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"window.png"));
                Window(new Vector3(1766.27f,7.14f,424.33f));PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"approach.png"));
                Window(new Vector3(1799.47f,7.12f,480.29f));PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"between.png"));
                var off=new Vector3(55,104,-104);cam.orthographic=true;cam.orthographicSize=84;cam.transform.SetPositionAndRotation(new Vector3(1810,13,574)+off,Quaternion.LookRotation(-off));
                PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"ridge.png"));
                var fallen=poles.FirstOrDefault(t=>t.fallen);
                if(fallen!=null){
                    var focus=Vector3.Lerp(fallen.root,fallen.top,.5f);var offset=new Vector3(14,22,-18);cam.orthographicSize=19;cam.transform.SetPositionAndRotation(focus+offset,Quaternion.LookRotation(-offset));
                    PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,"fallen-line.png"));
                }
                if(!EditorSceneManager.SaveScene(scene,Folder+"/RainForestArt.unity"))throw new IOException("Cannot save art");
                AssetDatabase.SaveAssets();File.WriteAllText(Path.Combine(output,"saved.txt"),Folder+"/RainForestArt.unity; STATIC eastern study; "+total+" trees, "+interior+" at water-distance >=20 cells; no hand groves; original rain source samples match. "+poles.Count+" poles from actual curve, "+poles.Count(t=>t.fallen)+" fallen.");
                EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
