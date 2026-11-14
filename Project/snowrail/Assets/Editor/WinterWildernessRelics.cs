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
    public static class WinterWildernessRelics
    {
        const string Kit="Assets/Art/WinterSettledStations";
        const string Art=Kit+"/WildernessRelics";
        const string Local="Assets/LocalWinterSettledStations";
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
        static readonly string[] Scenes={"G1cSnowJourney.unity","G1cClassroomDemo.unity"};

        static PcgLandmarkProfile Make(PcgLandmarkProfile source,List<string> report)
        {
            if(AssetDatabase.LoadAssetAtPath<PcgLandmarkProfile>(Art+"/Landmarks.asset"))
                throw new InvalidOperationException("遗迹资产已存在；保留手工修改，请使用 Capture 查看。");
            Directory.CreateDirectory(Art);AssetDatabase.Refresh();
            var profile=Object.Instantiate(source);profile.name="雪原遗迹";
            foreach(var request in profile.landmarks)
            {
                var old=PcgLandmarkPlacement.PrefabBounds(request.prefab);
                var go=new GameObject(request.id);
                try
                {
                    PrefabUtility.InstantiatePrefab(request.prefab,go.transform);
                    var details=new GameObject("可编辑遗迹细节");details.transform.SetParent(go.transform,false);
                    var model=new WinterRelicModels(details.transform,Art);
                    switch(request.id)
                    {
                        case "p1-route-marker":model.RoadMarker();break;
                        case "p1-fallen-line":model.FallenLine();break;
                        case "p1-relay-remains":model.Relay();break;
                        default:throw new InvalidOperationException("未知遗迹："+request.id);
                    }
                    var bounds=PcgLandmarkPlacement.PrefabBounds(go);
                    if((bounds.min-old.min).sqrMagnitude>1e-8f||(bounds.max-old.max).sqrMagnitude>1e-8f)
                        throw new InvalidOperationException(request.id+" 超出原占地/基础/高度："+old+" -> "+bounds);
                    request.prefab=PrefabUtility.SaveAsPrefabAsset(go,Art+"/"+request.id+".prefab");
                    if(!request.prefab)throw new IOException("保存遗迹失败："+request.id);
                    report.Add(request.id+" exact source bounds retained: "+bounds);
                }
                finally{Object.DestroyImmediate(go);}
            }
            profile.Validate();AssetDatabase.CreateAsset(profile,Art+"/Landmarks.asset");AssetDatabase.SaveAssets();return profile;
        }

        static void Connect(PcgWorldPresentation p,PcgLandmarkProfile profile,List<PcgLandmarkPlacement> placements,List<string> report)
        {
            foreach(string name in Scenes)
            {
                string path=Local+"/"+name;
                File.Copy(path,Path.Combine(Output,"before-"+name),false);
                var scene=EditorSceneManager.OpenScene(path);
                var layer=Object.FindObjectOfType<PcgLandmarkLayer>();
                if(!layer)throw new InvalidOperationException("场景缺少沿途景观层。");
                foreach(var request in profile.landmarks)
                {
                    var old=layer.transform.Find(request.id);
                    if(!old)throw new InvalidOperationException("场景遗迹缺失："+request.id);
                    var placement=placements.Single(x=>x.id==request.id);
                    if(Vector3.Distance(old.localPosition,placement.position)>.005f)
                        throw new InvalidOperationException("保存落点与源规划不一致："+request.id+" "+old.localPosition+" / "+placement.position);
                    var fresh=(GameObject)PrefabUtility.InstantiatePrefab(request.prefab,layer.transform);
                    fresh.name=request.id;fresh.transform.SetLocalPositionAndRotation(old.localPosition,old.localRotation);fresh.transform.localScale=old.localScale;
                    report.Add(name+" "+request.id+" retained position="+old.localPosition+" yaw="+old.localEulerAngles.y);
                    Object.DestroyImmediate(old.gameObject);
                }
                layer.profile=profile;EditorUtility.SetDirty(layer);
                if(!EditorSceneManager.SaveScene(scene))throw new IOException("遗迹场景保存失败："+path);
            }
            p.landmarks=profile;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
        }

        static void VerifyAndCapture(PcgWorldPresentation p,List<string> report)
        {
            var profile=PcgSourceWorldBuilder.ResolveLandmarks(p);
            foreach(string name in Scenes)
            {
                EditorSceneManager.OpenScene(Local+"/"+name);
                var layer=Object.FindObjectOfType<PcgLandmarkLayer>();
                if(!layer||layer.profile!=profile)throw new Exception("保存场景与源地标配方不一致："+name);
                foreach(var request in profile.landmarks)
                {
                    var go=layer.transform.Find(request.id);
                    if(!go||PrefabUtility.GetCorrespondingObjectFromSource(go.gameObject)!=request.prefab)
                        throw new Exception("预制体引用未保存："+request.id);
                }
                report.Add(name+" reopened: all three source prefab references match");
            }
            EditorSceneManager.OpenScene(Local+"/"+Scenes[0]);
            var live=Object.FindObjectOfType<PcgLandmarkLayer>();
            var chunks=Object.FindObjectsOfType<MapStreamChunk>();
            foreach(var request in profile.landmarks)
            {
                var t=live.transform.Find(request.id);var center=t.position+Vector3.up*1.5f;
                float distance=request.id=="p1-route-marker"?7:request.id=="p1-fallen-line"?14:11;
                var direction=t.TransformDirection(new Vector3(-.65f,.5f,-1).normalized);
                WinterTeamViews.Close(Camera.main,chunks,request.id+"-near",center+direction*distance,center,50);
                WinterTeamViews.Close(Camera.main,chunks,request.id+"-context",center+direction*32,center,55);
            }
            File.WriteAllLines(Path.Combine(Output,"relics.txt"),report);
        }

        public static void Build()
        {
            try
            {
                Directory.CreateDirectory(Output);
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Kit+"/Presentation.asset");
                if(!p)throw new InvalidOperationException("找不到双站表现配方："+Kit+"/Presentation.asset");
                using(var lease=new PcgGenerationAssetLease(p))
                {
                    var source=AssetDatabase.LoadAssetAtPath<PcgLandmarkProfile>(PcgLandmarkKit.ProfilePath);
                    if(!source)throw new InvalidOperationException("缺少基线地标配置。");
                    var report=new List<string>();var profile=Make(source,report);
                    using(var retained=new PcgGenerationAssetLease(profile))
                    {
                        var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);
                        var before=PcgLandmarkPlacement.Plan(map,p,source,rail);
                        var after=PcgLandmarkPlacement.Plan(map,p,profile,rail);
                        if(JsonUtility.ToJson(new Placements{items=before.ToArray()})!=JsonUtility.ToJson(new Placements{items=after.ToArray()}))
                            throw new Exception("遗迹升级改变了源生成落点/占地。");
                        File.WriteAllText(Path.Combine(Output,"placements.json"),JsonUtility.ToJson(new Placements{items=after.ToArray()},true));
                        report.Add("Source placement before/after exactly equal, including footprint cells. No tree/terrain/rail generation.");
                        Connect(p,profile,after,report);VerifyAndCapture(p,report);
                    }
                }
                File.WriteAllText(Path.Combine(Output,"complete.txt"),"Three source relic prefabs, explicit presentation profile and both saved scenes connected. No exploration gameplay; no full-world cold generation or drive in this pass.");
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }

        public static void Capture()
        {
            try
            {
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Kit+"/Presentation.asset");
                using(var lease=new PcgGenerationAssetLease(p))VerifyAndCapture(p,new List<string>());
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        [Serializable] sealed class Placements {public PcgLandmarkPlacement[] items;}
    }
}
