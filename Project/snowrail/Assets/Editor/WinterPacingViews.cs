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
    internal static class WinterPacingViews
    {
        [MenuItem("Snowrail/旅行节奏/查看两镇轨旁停靠台")]
        static void Stops()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")throw new InvalidOperationException("请在已保存主沙盘编辑状态取景。");
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var roots=scene.GetRootGameObjects();var root=roots.Single(r=>r.name=="白雪长途世界").transform;
            var chunks=roots.SelectMany(r=>r.GetComponentsInChildren<MapStreamChunk>(true)).ToArray();
            var rail=JsonUtility.FromJson<RailCurveFile>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,world.world.curveFile)));
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-13/journey-pacing/stops/views");Directory.CreateDirectory(output);
            var prior=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");var go=new GameObject("临时停靠台取景"){hideFlags=HideFlags.HideAndDontSave};
            try
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);var camera=go.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;
                foreach(var stop in world.settlementStops)
                {
                    if(root.GetComponentsInChildren<PcgSettlementStopLayer>(true).Count(l=>l.source==stop)!=1)throw new InvalidOperationException("停靠外观未唯一接入："+stop.name);
                    var curve=rail.curves.Single(c=>c.pathId==stop.pathId);var spline=new TrainRailSpline(PcgBranchPresentation.Points(curve),curve.step,1,0,0,0);
                    var center=spline.PositionAt((stop.platformStart+stop.platformEnd)*.5f);
                    var toward=root.TransformPoint(stop.settlementPosition)-center;toward.y=0;toward.Normalize();
                    WinterTeamViews.Close(camera,chunks,stop.name+"-platform",center+toward*18+Vector3.up*13,center,58);
                    WinterTeamViews.Close(camera,chunks,stop.name+"-identity",center-toward*9+Vector3.up*5,center+Vector3.up*.5f,58);
                    var middle=(center+root.TransformPoint(stop.settlementPosition))*.5f;float distance=Vector3.Distance(center,root.TransformPoint(stop.settlementPosition));
                    WinterTeamViews.Close(camera,chunks,stop.name+"-access",middle+new Vector3(0,distance*.85f,-distance*.5f),middle,60);
                    var road=root.TransformPoint(stop.accessPath[stop.accessPath.Length/3]);
                    WinterTeamViews.Close(camera,chunks,stop.name+"-snow-road",road+new Vector3(8,7,-8),road,58);
                }
            }
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prior);Object.DestroyImmediate(go);}
            Debug.Log("已记录主场景停靠台与入镇路："+output);
        }
        [MenuItem("Snowrail/旅行节奏/查看迁移后的两镇与旧址")]
        static void Capture()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在已保存主沙盘编辑状态取景。");
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var fit=JsonUtility.FromJson<WinterPacingSiting.FitReceipt>(File.ReadAllText(WinterPacingSiting.Folder+"/SupplyCandidate/Fit.json"));
            var supply=world.places.bindings.Single(b=>b.placeId==fit.placeId).appearance;
            if(supply.centerCell!=fit.newCell||!world.normalJourney||(!world.normalJourney.departureStop&&Mathf.Abs(world.normalJourney.speed-fit.normalSpeed)>.0001f))
                throw new InvalidDataException("当前场景尚未接入拟合新址与正常旅程配置。");
            world.normalJourney.Validate();
            var roots=scene.GetRootGameObjects();
            var root=roots.Single(r=>r.name=="白雪长途世界").transform;
            var boot=roots.SelectMany(r=>r.GetComponentsInChildren<PcgWorldBootstrap>(true)).Single();
            var journey=roots.SelectMany(r=>r.GetComponentsInChildren<PcgTrainJourney>(true)).Single();
            if(boot.expectedPlaceFingerprint!=world.places.ContentFingerprint||journey.profile!=world.normalJourney)
                throw new InvalidDataException("已保存场景与地点或旅程配置不一致。");
            var chunks=roots.SelectMany(r=>r.GetComponentsInChildren<MapStreamChunk>(true)).ToArray();
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-13/journey-pacing/views");Directory.CreateDirectory(output);
            var prior=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            var go=new GameObject("临时站间取景"){hideFlags=HideFlags.HideAndDontSave};
            try
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);
                var camera=go.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;
                var old=root.TransformPoint(fit.oldPosition);
                WinterTeamViews.Close(camera,chunks,"Supply-old-restored",old+new Vector3(70,95,-90),old,60);
                var timber=world.places.bindings.Single(b=>b.placeId==fit.anchorId).appearance;
                var center=root.TransformPoint((timber.position+supply.position)*.5f);
                float distance=Vector3.Distance(timber.position,supply.position);
                WinterTeamViews.Close(camera,chunks,"Timber-Supply-spacing",center+new Vector3(0,distance*.95f,-distance*.6f),center,60);
                float interval=journey.profile.departureStop?journey.profile.arrivalStop.stopArc-journey.profile.departureStop.stopArc:fit.newArc-fit.anchorArc;
                File.WriteAllText(output+"/capture.txt",$"{scene.path}\nSupply cell {supply.centerCell}; stable ID {fit.placeId}; scene fingerprint {boot.expectedPlaceFingerprint}\nNormal profile {AssetDatabase.GetAssetPath(journey.profile)}, speed {journey.profile.speed}\nCurrent configured interval {interval:F3}m; cruise estimate {interval/journey.profile.speed:F3}s. This capture is not a travel timing measurement; use the leg-run receipt for actual elapsed time.");
            }
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prior);Object.DestroyImmediate(go);}
            Debug.Log("两镇间距与补给镇旧址画面："+output);
        }
    }
}
