using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    public static class ForestAtlasLightingReview
    {
        [Serializable] public sealed class Sample {public string name;public double meanErrorAgainstNear;public double luminance;public int pixels;}
        [Serializable] public sealed class Report {public string scope;public Sample[] samples;}
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("SNOWRAIL_ATLAS_REVIEW");
            try{
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterZoom/Presentation.asset");
                using(var lease=new PcgGenerationAssetLease(p)){
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                    var old=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/WinterBirch/Baked/ForestAngles.mat");
                    var trees=new List<PcgForestTree>();
                    for(int species=0;species<3;species++)for(int variant=0;variant<3;variant++)
                        trees.Add(new PcgForestTree{position=new Vector3(species*4,0,variant*5),height=3,variant=variant,palette=p.vegetation.palette.Pick(4+species,.5f)});
                    var near=new GameObject("Same nine near trees");near.AddComponent<MeshFilter>().sharedMesh=PcgWorldForest.Detail(trees,p.vegetation,"Nine near trees");
                    var nr=near.AddComponent<MeshRenderer>();nr.sharedMaterial=p.vegetation.nearMaterial;
                    var far=new GameObject("Same nine far cards");far.AddComponent<MeshFilter>().sharedMesh=PcgForestAngleCards.Build(trees,"Nine cards");
                    var fr=far.AddComponent<MeshRenderer>();fr.enabled=false;
                    var sun=new GameObject("Reference sun").AddComponent<Light>();sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(35,-35,0);sun.intensity=1.1f;
                    var cam=new GameObject("Exact atlas angle").AddComponent<Camera>();cam.enabled=false;cam.orthographic=true;cam.orthographicSize=9;
                    cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.05f,.07f,.09f);
                    var at=new Vector3(4,1.5f,5);var offset=new Vector3(0,20,-20);
                    cam.transform.SetPositionAndRotation(at+offset,Quaternion.LookRotation(-offset));
                    var rt=new RenderTexture(960,960,24);rt.Create();cam.targetTexture=rt;cam.aspect=1;
                    Color32[] Capture(string name){
                        cam.Render();var previous=RenderTexture.active;RenderTexture.active=rt;
                        var image=new Texture2D(960,960,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,960,960),0,0);image.Apply();RenderTexture.active=previous;
                        var data=image.GetPixels32();File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());Object.DestroyImmediate(image);return data;
                    }
                    nr.enabled=false;var background=Capture("background");nr.enabled=true;
                    var results=new List<Sample>();
                    for(int lighting=0;lighting<2;lighting++){
                        sun.intensity=lighting==0?1.1f:0;
                        nr.enabled=true;fr.enabled=false;var actual=Capture("near-"+lighting);
                        results.Add(Measure("near-"+lighting,actual,actual,background));
                        nr.enabled=false;fr.enabled=true;
                        fr.sharedMaterial=old;var previous=Capture("old-far-"+lighting);results.Add(Measure("old-far-"+lighting,previous,actual,background));
                        fr.sharedMaterial=p.groundForestOverviewMaterial;var relit=Capture("relit-far-"+lighting);results.Add(Measure("relit-far-"+lighting,relit,actual,background));
                    }
                    File.WriteAllText(Path.Combine(output,"lighting.json"),JsonUtility.ToJson(new Report{scope="Same nine source tree records, exact baked angle; fixed bright and zero-direct-light cases. Image error includes silhouette resampling; this is not whole-world or performance acceptance.",samples=results.ToArray()},true));
                    double nearDrop=results[0].luminance-results[3].luminance;
                    double newDrop=results[2].luminance-results[5].luminance;
                    double oldDrop=Math.Abs(results[1].luminance-results[4].luminance);
                    if(nearDrop<10||newDrop<10||oldDrop>1||results[2].meanErrorAgainstNear>=results[1].meanErrorAgainstNear)
                        throw new Exception("Relit atlas did not improve daylight agreement or track direct light.");
                    File.WriteAllText(Path.Combine(output,"passed.txt"),$"Near luminance drop={nearDrop:F3}; relit drop={newDrop:F3}; old atlas change={oldDrop:F3}. Daylight error reduced. Same exact-angle geometry and 9 records.");
                    cam.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);
                }
                EditorApplication.Exit(0);
            }catch(Exception e){File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static Sample Measure(string name,Color32[] image,Color32[] near,Color32[] background)
        {
            double total=0,error=0;int pixels=0;
            for(int i=0;i<image.Length;i++){
                bool visible=Math.Abs(image[i].r-background[i].r)+Math.Abs(image[i].g-background[i].g)+Math.Abs(image[i].b-background[i].b)>8;
                bool reference=Math.Abs(near[i].r-background[i].r)+Math.Abs(near[i].g-background[i].g)+Math.Abs(near[i].b-background[i].b)>8;
                if(visible){total+=image[i].r*.2126+image[i].g*.7152+image[i].b*.0722;pixels++;}
                if(visible||reference)error+=Math.Abs(image[i].r-near[i].r)+Math.Abs(image[i].g-near[i].g)+Math.Abs(image[i].b-near[i].b);
            }
            if(pixels<100)throw new Exception("Empty tree raster");
            return new Sample{name=name,pixels=pixels,luminance=total/pixels,meanErrorAgainstNear=error/(image.Length*3)};
        }
    }
}
