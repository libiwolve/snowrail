using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class WinterStopIdentity
    {
        const string Marker="停靠点用途与挡风设施";
        [MenuItem("Snowrail/聚落/登记停靠设施实际占地")]
        static void RegisterObstacles()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请在编辑状态登记。");
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            foreach(var stop in world.settlementStops)
            {
                var root=PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(stop.appearance.prefab));
                try
                {
                    var marker=root.transform.Find(Marker);if(!marker)throw new InvalidOperationException("尚未接入停靠设施。");
                    stop.accessObstacles=Enumerable.Range(0,marker.childCount).Select(i=>SettlementCompositionBaker.BoundsOf(marker.GetChild(i).gameObject)).ToArray();
                    stop.Validate(world.world,stop.curveHash,world.landscape.ContentFingerprint);
                    EditorUtility.SetDirty(stop);AssetDatabase.SaveAssetIfDirty(stop);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            Debug.Log("停靠设施实际占地已登记到停靠源；请同步场景停靠来源指纹。");
        }
        [MenuItem("Snowrail/聚落/接入两镇停靠点辨识外观")]
        static void Apply()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||EditorSceneManager.sceneCount!=1||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在单个已保存主沙盘编辑状态接入。");
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var rail=JsonUtility.FromJson<RailCurveFile>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,world.world.curveFile)));
            var files=world.settlementStops.SelectMany(s=>new[]{AssetDatabase.GetAssetPath(s.appearance.prefab),AssetDatabase.GetAssetPath(s.appearance),AssetDatabase.GetAssetPath(s)}).ToArray();
            string backup=Path.GetFullPath("../../美术/主项目集成-2026-11-13/journey-pacing/stop-identity-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            foreach(var file in files){string target=Path.Combine(backup,file);Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(file,target);}
            try
            {
                foreach(var stop in world.settlementStops)
                {
                    bool timber=stop.placeId=="p1-town-432320";
                    if(!timber&&stop.placeId!="p1-town-317256")throw new InvalidOperationException("未指定外观的停靠点。");
                    var shelter=WinterStopIdentityModels.Ensure(timber,false);var sign=WinterStopIdentityModels.Ensure(timber,true);
                    var curve=rail.curves.Single(c=>c.pathId==stop.pathId);
                    var spline=new TrainRailSpline(PcgBranchPresentation.Points(curve).Select(p=>p-world.world.mapSource.RootOffset).ToArray(),curve.step,1,0,0,0);
                    string path=AssetDatabase.GetAssetPath(stop.appearance.prefab);var prefab=PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        if(prefab.transform.Find(Marker))throw new InvalidOperationException("停靠点外观已接入，保留已有编辑。");
                        var marker=new GameObject(Marker);marker.transform.SetParent(prefab.transform,false);
                        void Place(GameObject model,float arc)
                        {
                            var p=spline.PositionAt(arc);var forward=spline.PositionAt(arc+.2f)-spline.PositionAt(arc-.2f);forward.y=0;
                            var away=Vector3.Cross(Vector3.up,forward.normalized);
                            if(Vector3.Dot(stop.settlementPosition-p,away)<0)away=-away;
                            var instance=(GameObject)PrefabUtility.InstantiatePrefab(model,marker.transform);
                            instance.transform.SetPositionAndRotation(p+away*(world.stationPlatform.InnerOffset+world.stationPlatform.width-.24f)+
                                Vector3.up*(RailCurveContract.RailTopOffset+stop.floorAboveRail),Quaternion.LookRotation(away,Vector3.up));
                            var points=instance.GetComponentsInChildren<MeshFilter>().SelectMany(f=>f.sharedMesh.vertices.Select(v=>f.transform.TransformPoint(v))).ToArray();
                            foreach(var point in points)
                            {
                                float s=spline.Project(point);var center=spline.PositionAt(s);var tangent=spline.PositionAt(s+.1f)-spline.PositionAt(s-.1f);tangent.y=0;
                                float lateral=Vector3.Dot(point-center,Vector3.Cross(Vector3.up,tangent.normalized));
                                if(s<stop.platformStart+.1f||s>stop.platformEnd-.1f||Mathf.Abs(lateral)<world.stationPlatform.InnerOffset+.56f||
                                    Mathf.Abs(lateral)>world.stationPlatform.InnerOffset+world.stationPlatform.width+.005f)
                                    throw new InvalidOperationException("停靠设施超出台面或占用通行带："+stop.name);
                            }
                            var b=SettlementCompositionBaker.BoundsOf(instance);
                            bool covered=false;
                            for(int i=0;i<stop.appearance.zones.Length;i++)
                            {
                                var zone=stop.appearance.zones[i];var z=zone.bounds;
                                if(z.max.x<b.min.x||z.min.x>b.max.x||z.max.z<b.min.z||z.min.z>b.max.z)continue;
                                var max=z.max;max.y=Mathf.Max(max.y,b.max.y);z.SetMinMax(z.min,max);zone.bounds=z;stop.appearance.zones[i]=zone;covered=true;
                            }
                            if(!covered)throw new InvalidOperationException("设施没有对应已登记站台占地。");
                            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
                        }
                        Place(shelter,stop.platformStart+2.2f);Place(sign,stop.platformEnd-1.3f);
                        stop.accessObstacles=Enumerable.Range(0,marker.transform.childCount).Select(i=>SettlementCompositionBaker.BoundsOf(marker.transform.GetChild(i).gameObject)).ToArray();
                        EditorUtility.SetDirty(stop);AssetDatabase.SaveAssetIfDirty(stop);
                        if(!PrefabUtility.SaveAsPrefabAsset(prefab,path))throw new IOException("停靠点外观保存失败。");
                        EditorUtility.SetDirty(stop.appearance);AssetDatabase.SaveAssetIfDirty(stop.appearance);
                        File.AppendAllText(backup+"/applied.txt",stop.name+": windbreak and role sign nested in source exterior; road access/track/footprint XZ unchanged; zone top raised to actual art bounds.\n");
                    }
                    finally{PrefabUtility.UnloadPrefabContents(prefab);}
                }
                AssetDatabase.SaveAssets();
            }
            catch{foreach(var file in files){File.Copy(Path.Combine(backup,file),file,true);AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceUpdate);}throw;}
            Debug.Log("两镇停靠外观已保存；需同步场景停靠来源指纹："+backup);
        }
    }
}
