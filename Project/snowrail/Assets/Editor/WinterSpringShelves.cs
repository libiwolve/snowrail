using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools {
 public static class WinterSpringShelves {
    const string Kit="Assets/Art/WinterSpringShelves",BaseKit="Assets/Art/WinterHighlands/Presentation.asset",BaseFolder="Assets/LocalWinterHighlands",Folder="Assets/LocalWinterSpringBanks";
    const string Normal="/G1cSnowJourney.unity",Demo="/G1cClassroomDemo.unity";
    static string D=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
    static PcgWorldPresentation Recipe(){
        string path=Kit+"/Presentation.asset";
        if(File.Exists(path)){var ready=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(path);if(!ready||!ready.thermalShore||!ready.thermalShore.shelves)throw new IOException("矿华配置丢失");return ready;}
        if(Directory.Exists(Kit))throw new IOException("不覆盖不完整的配置");
        var old=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(BaseKit);
        if(!old||!old.thermalShore||!old.thermalShore.approach)throw new IOException("需要V05泉岸源");
        Directory.CreateDirectory(Kit);AssetDatabase.Refresh();
        var style=ScriptableObject.CreateInstance<PcgSpringShelfProfile>();AssetDatabase.CreateAsset(style,Kit+"/Sinter.asset");
        var shore=Object.Instantiate(old.thermalShore);shore.shelves=style;AssetDatabase.CreateAsset(shore,Kit+"/Shore.asset");
        var p=Object.Instantiate(old);p.thermalShore=shore;AssetDatabase.CreateAsset(p,path);AssetDatabase.SaveAssets();return p;
    }
    static void Check(string name,PcgWorldPresentation p){
        PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(Folder+name));var layer=Object.FindObjectOfType<PcgThermalShoreLayer>();
        if(!layer||layer.profile!=p.thermalShore||layer.ventCells.Length!=14||!layer.transform.Find(PcgSpringShelfBuilder.Name)||!layer.transform.Find("风雪里的旧脚印")||layer.GetComponentsInChildren<ParticleSystem>().Length!=14)throw new IOException("保存场景缺少泉岸表示");
    }
    static void Derive(PcgWorldPresentation p){
        string orig=BaseFolder+Normal,cl=BaseFolder+Demo,h=PcgGenerationFingerprint.HashFile(orig),dc=PcgGenerationFingerprint.HashFile(cl);
        var map=p.world.LoadMapData();p.world.LoadFinalRail(map);var surf=new MapProtectedSurface(map,p.sharedSurface);
        Directory.CreateDirectory(Folder);AssetDatabase.Refresh();var scene=EditorSceneManager.OpenScene(orig);PcgSavedWorldScene.Verify(scene);
        if(!EditorSceneManager.SaveScene(scene,Folder+Normal,true))throw new IOException("无法另存");
        scene=EditorSceneManager.OpenScene(Folder+Normal);var old=Object.FindObjectOfType<PcgThermalShoreLayer>();var parent=old.transform.parent;
        var ids=old.ventCells.ToArray();string oldPrint=AssetDatabase.GetAssetPath(old.transform.Find("风雪里的旧脚印").GetComponent<MeshFilter>().sharedMesh);
        Object.DestroyImmediate(old.gameObject);var layer=PcgThermalShoreBuilder.BuildInto(parent,p,map,surf,Folder+"/ThermalShore");
        if(!ids.SequenceEqual(layer.GetComponent<PcgThermalShoreLayer>().ventCells)||PcgGenerationFingerprint.HashFile(oldPrint)!=PcgGenerationFingerprint.HashFile(Folder+"/ThermalShore/Footprints.asset"))throw new Exception("原泉口或步道改变");
        AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(scene,Folder+Normal))throw new IOException("保存泉岸失败");
        var timing=AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>(BaseFolder+"/ClassroomTiming.asset");
        if(!timing||!timing.useDemoTiming)throw new IOException("原课堂配置不完整");
        var demo=Object.Instantiate(timing);AssetDatabase.CreateAsset(demo,Folder+"/ClassroomTiming.asset");
        Object.FindObjectOfType<PcgTrainJourney>(true).profile=demo;
        if(!EditorSceneManager.SaveScene(scene,Folder+Demo,true))throw new IOException("保存课堂场景失败");
        if(h!=PcgGenerationFingerprint.HashFile(orig)||dc!=PcgGenerationFingerprint.HashFile(cl))throw new Exception("原场景发生改变");
    }
    [MenuItem("Snowrail/泉岸矿华/打开或首次生成")]
    public static void Open(){
        if(Application.isPlaying||(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()))return;
        var p=Recipe();if(!Directory.Exists(Folder)){using(var hold=new PcgGenerationAssetLease(p)){
            if(File.Exists(BaseFolder+Normal)&&File.Exists(BaseFolder+Demo))Derive(p);else PcgSourceWorldBuilder.Build(p,Folder,"WinterSpringShelves",Debug.Log);
        }}
        Check(Demo,p);Check(Normal,p);
    }
    public static void Drive(){Check(Demo,Recipe());EditorApplication.EnterPlaymode();}
    public static void Stage(){try{Open();Capture();File.WriteAllText(Path.Combine(D,"passed.txt"),"Both persistent scenes reopened; 14 vents and steam systems, same footprint mesh, photographed at three fixed distances.");EditorApplication.Exit(0);}
        catch(Exception e){File.WriteAllText(Path.Combine(D,"failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}}
    static void Capture(){
        var p=Recipe();var path=JsonUtility.FromJson<PcgShoreApproachPlanner.PathData>(File.ReadAllText(Folder+"/ThermalShore/approach.json"));
        var cr=JsonUtility.FromJson<RailCurveFile>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,p.world.curveFile))).curves.Single();
        var layer=Object.FindObjectOfType<PcgThermalShoreLayer>();var ps=layer.GetComponentsInChildren<ParticleSystem>();
        foreach(var system in ps){system.Simulate(4,true,true);system.Pause();}
        var vent=layer.transform.Find("泉岸气 "+path.vent);var target=vent.position-Vector3.up*p.thermalShore.steam.steamLift;
        var car=Object.FindObjectOfType<PcgTrainJourney>(true).profile.cars;var last=path.points.Last()+layer.transform.position;
        var dir=(last-target);dir.y=0;dir.Normalize();var cam=Camera.main;var chunks=Object.FindObjectsOfType<MapStreamChunk>();
        var points=Enumerable.Range(0,cr.p.Length/3).Select(i=>new Vector3(cr.p[i*3],cr.p[i*3+1]+RailCurveContract.RailTopOffset,cr.p[i*3+2])).ToArray();
        var spline=new TrainRailSpline(points,Mathf.Max(.2f,cr.step),1,0,0,0);float arc=spline.Project(target);spline.Sample(arc,out var at,out var fw);
        var side=Vector3.Cross(Vector3.up,fw).normalized;if(Vector3.Dot(target-at,side)<0)side=-side;
        var eye=at+side*(car.width*.5f+.12f)+Vector3.up*(car.floorClearance+car.height*.65f);
        var art=layer.transform.Find(PcgSpringShelfBuilder.Name).gameObject;
        foreach(bool on in new[]{false,true}){
            art.SetActive(on);string label=on?"new-":"old-";
            WinterTeamViews.Close(cam,chunks,label+"lip",target+dir*1.65f+Vector3.up*.87f,target+Vector3.up*.10f,48);
            WinterTeamViews.Close(cam,chunks,label+"trail",last+Vector3.up*1.55f,target+Vector3.up*.18f,58);
            WinterTeamViews.Close(cam,chunks,label+"rail",eye,eye+side+fw*.18f-Vector3.up*.035f,64);
        }
        File.WriteAllText(Path.Combine(D,"view.txt"),FormattableString.Invariant($"Trail vent {path.vent}; published rail projection arc {arc:F2}, horizontal separation {Vector2.Distance(new Vector2(target.x,target.z),new Vector2(eye.x,eye.z)):F2}. Same scene, near/far materials and lighting; old disables the optional shelf mesh only; same simulated steam t=4. Fixed rail camera, not aboard a running train."));
    }
 }
}
