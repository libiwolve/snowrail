using System;using System.IO;using System.Linq;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using Snowrail.Train;using Snowrail.Map.Presentation;using Object=UnityEngine.Object;
namespace Snowrail.ArtTools{
 public static class WinterTerrainHazeControl{
    static string D=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
    public static void Run(){try{Inspect();EditorApplication.Exit(0);}catch(Exception e){File.WriteAllText(Path.Combine(D,"failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}}
    static void Inspect(){
        const string file="Assets/LocalWinterHighlands/G1cSnowJourney.unity";
        var hash=PcgGenerationFingerprint.HashFile(file);PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(file));var cam=Camera.main;
        var chunks=Object.FindObjectsOfType<MapStreamChunk>();var terrain=chunks.Where(c=>c.relativeFile.Contains("/Terrain/")).ToArray();
        var mat=terrain.First().material;var asset=AssetDatabase.GetAssetPath(mat);var mh=PcgGenerationFingerprint.HashFile(asset);
        if(terrain.Length!=836||terrain.Any(c=>c.material!=mat||c.overview.sharedMaterial!=mat)||!mat.HasProperty("_HazeStart"))throw new Exception("地表材质不一致");
        var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterHighlands/Presentation.asset");
        var cr=JsonUtility.FromJson<RailCurveFile>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,p.world.curveFile))).curves.Single();
        var pts=Enumerable.Range(0,cr.p.Length/3).Select(i=>new Vector3(cr.p[3*i],cr.p[3*i+1]+RailCurveContract.RailTopOffset,cr.p[3*i+2])).ToArray();
        var track=new TrainRailSpline(pts,Mathf.Max(.2f,cr.step),1,0,0,0);var car=Object.FindObjectOfType<PcgTrainJourney>(true).profile.cars;
        var no=new Material(mat);no.SetFloat("_HazeStart",cam.farClipPlane*2+10000);no.SetFloat("_HazeEnd",cam.farClipPlane*2+11000);
        var dense=new Material(mat);dense.SetFloat("_HazeStart",0);dense.SetFloat("_HazeEnd",1);var mask=new Material(Shader.Find("Universal Render Pipeline/Unlit"));mask.SetColor("_BaseColor",Color.magenta);
        try{
            foreach(var v in new[]{("442",442.35f),("594",594.35f)}){
                track.Sample(v.Item2,out var at,out var f);var side=-Vector3.Cross(Vector3.up,f).normalized;
                var eye=at+side*(car.width*.5f+.12f)+Vector3.up*(car.floorClearance+car.height*.65f);var look=side+f*.18f-Vector3.up*.035f;
                foreach(var pair in new[]{("normal",mat),("without-ground-haze",no),("terrain-mask",mask),("forced-ground-haze",dense)}){
                    foreach(var c in terrain){c.material=pair.Item2;c.overview.sharedMaterial=pair.Item2;}
                    WinterTeamViews.Close(cam,chunks,v.Item1+"-"+pair.Item1,eye,eye+look*50,64);
                }
            }
        }finally{foreach(var c in terrain){c.material=mat;c.overview.sharedMaterial=mat;}Object.DestroyImmediate(no);Object.DestroyImmediate(dense);Object.DestroyImmediate(mask);}
        if(hash!=PcgGenerationFingerprint.HashFile(file)||mh!=PcgGenerationFingerprint.HashFile(asset))throw new Exception("保存场景或原材质已改变");
        File.WriteAllText(Path.Combine(D,"passed.txt"),$"Two published rail poses, four renders each (includes forced near haze positive control). Haze start {mat.GetFloat("_HazeStart")}, end {mat.GetFloat("_HazeEnd")}, Unity scene fog {RenderSettings.fog}. Mask tags actually visible terrain, not just mountain faces. No source material or scene saved.");
    }
 }
}
