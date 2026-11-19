using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Core;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgTundraSnowArt
    {
        const string Folder="Assets/LocalSandboxCache/EastTundraSnow";
        static string Output => Environment.GetEnvironmentVariable("P1_TUNDRA_ART");
        public static void Run()
        {
            try
            {
                if(!Application.isBatchMode || string.IsNullOrEmpty(Output) || !Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")) throw new Exception("Independent art scene required");
                if(File.Exists(Folder+"/EastTundraSnow.unity"))throw new Exception("Use the saved art scene");
                var scene=EditorSceneManager.OpenScene(PcgSnowReliefArt.ScenePath);
                var source=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgSnowReliefArt.Folder+"/WindSnowLandscape.asset");
                var map=source.world.LoadMapData();source.world.LoadFinalRail(map);
                var lichen=map.ResourceIndexOf(ResourceIds.Lichen);
                if(lichen<0)throw new Exception("Missing lichen distribution");
                var mat=new Material(source.terrainMaterial);var rect=mat.GetVector("_FieldRect");
                int w=(int)rect.z*2,h=(int)rect.w*2;
                var mask=new Texture2D(w,h,TextureFormat.RGBA32,false,true){name="EastLichen",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                var pixels=new Color32[w*h];var accepted=new Dictionary<int,bool>();var pockets=new Dictionary<Vector2Int,List<MapCell>>();
                for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                {
                    var c=PcgWorldTerrainGeometry.SampleCell(map,rect.x+(x+.5f)/2,rect.y+(y+.5f)/2);
                    if(!accepted.TryGetValue(c.Index,out bool ok)){
                        ok=!c.HasWater && c.Settlement==0 && (c.Terrain==1||c.Terrain==2) &&
                           source.world.settings.biome.RuleOf(c.Biome)?.name=="冻土苔原" &&
                           PcgResource.AmountOf(c,lichen)>0 && !map.Placement.Blocks(c.X,c.Z,false,1);
                        accepted.Add(c.Index,ok);
                        if(ok && Mathf.Abs(c.X-1800)<145 && Mathf.Abs(c.Z-565)<108){
                            var tile=new Vector2Int(Mathf.FloorToInt(c.X/20),Mathf.FloorToInt(c.Z/20));
                            if(!pockets.TryGetValue(tile,out var list))pockets.Add(tile,list=new List<MapCell>());
                            list.Add(c);
                        }
                    }
                    pixels[y*w+x]=ok?new Color32(255,255,255,255):new Color32(0,0,0,255);
                }
                if(pockets.Count==0)throw new Exception("No eligible tundra in eastern study area");
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();mask.SetPixels32(pixels);mask.Apply(false,true);
                AssetDatabase.CreateAsset(mask,Folder+"/EastLichen.asset");mat.SetTexture("_LichenMask",mask);mat.SetFloat("_LichenAmount",.53f);
                AssetDatabase.CreateAsset(mat,Folder+"/EasternTundra.mat");
                var recipe=Object.Instantiate(source);recipe.terrainMaterial=mat;AssetDatabase.CreateAsset(recipe,Folder+"/EasternTundra.asset");
                foreach(var r in GameObject.Find("东岭 · 雪地与成片树林").GetComponentsInChildren<MeshRenderer>())
                    if(r.sharedMaterial==source.terrainMaterial)r.sharedMaterial=mat;
                var cam=GameObject.Find("东岭画面").GetComponent<Camera>();
                var patch=pockets.OrderByDescending(k=>k.Value.Count).ThenBy(k=>k.Key.x).ThenBy(k=>k.Key.y).First().Value;
                var mid=patch[patch.Count/2];var focus=new Vector3(mid.X,mid.Height,mid.Z);var offset=new Vector3(12,33,-32);
                mat.SetVector("_LichenGlade",new Vector4(mid.X,mid.Z,35,19));EditorUtility.SetDirty(mat);
                PcgShoreSurfaceReview.Capture(cam,Path.Combine(Output,"east-ridge.png"));
                cam.orthographic=true;cam.orthographicSize=24;cam.transform.SetPositionAndRotation(focus+offset,Quaternion.LookRotation(-offset));
                PcgShoreSurfaceReview.Capture(cam,Path.Combine(Output,"lichen-and-snow.png"));
                if(!EditorSceneManager.SaveScene(scene,Folder+"/EastTundraSnow.unity"))throw new IOException("Cannot save tundra art");
                AssetDatabase.SaveAssets();File.WriteAllText(Path.Combine(Output,"art.txt"),"G1c local tundra, lichen resource, clear land. Picture at XZ "+focus+".");
                EditorSceneManager.OpenScene(PcgSnowGroveWorld.ScenePath);SessionState.SetBool("P1ThreeCars",true);EditorApplication.EnterPlaymode();
            }
            catch(Exception e){Fail(e);}
        }
        // Repaint the saved material without rebuilding the world, forest, or habitat mask.
        public static void Reframe(){
            try{
                if(!Application.isBatchMode || string.IsNullOrEmpty(Output) || !Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent art scene required");
                EditorSceneManager.OpenScene(Folder+"/EastTundraSnow.unity");
                var cam=GameObject.Find("东岭画面").GetComponent<Camera>();
                var focus=cam.transform.position-new Vector3(12,33,-32);
                var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/EasternTundra.mat");
                mat.SetVector("_LichenGlade",new Vector4(focus.x,focus.z,35,19));EditorUtility.SetDirty(mat);AssetDatabase.SaveAssets();
                PcgShoreSurfaceReview.Capture(cam,Path.Combine(Output,"lichen-and-snow.png"));
                var off=new Vector3(55,104,-104);cam.transform.SetPositionAndRotation(new Vector3(1810,13,574)+off,Quaternion.LookRotation(-off));cam.orthographicSize=84;
                PcgShoreSurfaceReview.Capture(cam,Path.Combine(Output,"east-ridge.png"));EditorApplication.Exit(0);
            }catch(Exception e){Fail(e);}
        }
        [InitializeOnLoadMethod]static void Watch(){
            if(Application.isBatchMode&&!string.IsNullOrEmpty(Output))EditorApplication.update+=SeeTrain;
        }
        static void SeeTrain(){
            if(!SessionState.GetBool("P1ThreeCars",false)||!EditorApplication.isPlaying||!Application.isPlaying||Time.time<1)return;
            try{
                var j=Object.FindObjectOfType<PcgTrainJourney>();if(!j||!j.Convoy||j.Convoy.cars.Length!=3)throw new Exception("Three-car journey did not start: "+j?.Failure);
                var cars=j.Convoy.cars;var mid=cars[1];if((cars[0].position-cars[2].position).magnitude<5)throw new Exception("Cars did not occupy distinct positions");
                var cam=new GameObject("Three-car portrait").AddComponent<Camera>();cam.enabled=false;cam.orthographic=true;cam.orthographicSize=5.8f;cam.nearClipPlane=.1f;cam.farClipPlane=800;cam.aspect=16f/9;
                var target=mid.position+Vector3.up*.8f;var offset=mid.right*12+Vector3.up*9-mid.forward*4;
                cam.transform.SetPositionAndRotation(target+offset,Quaternion.LookRotation(-offset));
                PcgShoreSurfaceReview.Capture(cam,Path.Combine(Output,"three-car-departure.png"));
                File.WriteAllText(Path.Combine(Output,"departure.txt"),"Play: "+string.Join(", ",cars.Select(c=>c.name+" "+c.position))+"; "+j.Departure.StationId);
                SessionState.SetBool("P1ThreeCars",false);EditorApplication.Exit(0);
            }catch(Exception e){Fail(e);}
        }
        static void Fail(Exception e){SessionState.SetBool("P1ThreeCars",false);Debug.LogException(e);if(!string.IsNullOrEmpty(Output))File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
    }
}
