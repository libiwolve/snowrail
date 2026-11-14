using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Compare the same rail-height sight lines to actual greenhouse crowns, without swapping any scene mesh.
    internal static class PeachBasinApproach
    {
        [MenuItem("Snowrail/开发诊断/检查粮运线上暖棚何时可见")]
        static void Measure()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在当前保存的正常旅程中检查进山路线。");
            var dir=Path.GetFullPath("../../美术/主项目集成-2026-11-13/farm-approach");Directory.CreateDirectory(dir);
            var recipe=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var boot=Object.FindObjectOfType<PcgWorldBootstrap>();var farm=recipe.branches.Single().destination;
            if(boot.landscape!=recipe.landscape||boot.expectedLandscapeFingerprint!=recipe.landscape.ContentFingerprint)throw new InvalidDataException("场景地表版本不匹配。");
            var site=Object.FindObjectsOfType<Transform>().Single(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==farm.prefab);
            var houses=site.GetComponentsInChildren<Transform>().Where(t=>t.Find("六边种植床")&&t.Find("种植")).OrderBy(t=>t.name).ToArray();
            if(houses.Length!=12)throw new InvalidDataException("未找到预期的十二座暖棚。");
            var offset=recipe.world.mapSource.RootOffset;
            var crowns=houses.Select(t=>{var b=SettlementCompositionBaker.BoundsOf(t.gameObject);return new Vector3(b.center.x,b.max.y,b.center.z)-offset;}).ToArray();
            var data=recipe.world.LoadMapData();var rail=recipe.world.LoadFinalRail(data);var stations=recipe.world.LoadStations(data,rail);
            var landscape=recipe.landscape.Read(data,recipe.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
            var current=new MapProtectedSurface(data,recipe.sharedSurface,landscape.Delta);
            var alternate=PeachBasinSurface.Prepare(recipe,data,landscape,dir,out _);
            var route=recipe.branches.Single().Read(rail);var track=new TrainRailSpline(PcgBranchPresentation.Points(route.curve),route.step,1,0,0,0);
            var trainPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/GrainBranchTrain/GrainBranchTrain.prefab");
            var operating=trainPrefab.GetComponent<Snowrail.Train.Runtime.GrainBranchTrainDriver>().Route;
            if(!operating||PcgPlaceSource.Hash(operating.branch.bytes)!=recipe.branches.Single().expectedCurveSha256)
                throw new InvalidDataException("实际粮运列车与取景线路不同源。");
            float stop=operating.headStopBranchArc;
            float Margin(MapProtectedSurface ground,Vector3 a,Vector3 b){float min=float.PositiveInfinity;
                int steps=Mathf.CeilToInt(Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z))/.75f);
                for(int i=1;i<steps;i++){var p=Vector3.Lerp(a,b,i/(float)steps);if(!ground.TrySample(p.x,p.z,out float y))throw new InvalidDataException("视线离开实际地表。");min=Mathf.Min(min,p.y-y);}return min;}
            var rows=new List<string>{"branch_arc_m,current_clear_crowns,candidate_clear_crowns,current_best_margin_m,candidate_best_margin_m"};
            var go=new GameObject("临时粮运线取景"){hideFlags=HideFlags.HideAndDontSave};var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
            var chunks=Object.FindObjectsOfType<MapStreamChunk>();var old=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            try{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",dir);
                var arcs=new SortedSet<float>(new[]{stop,24f,225f,326f});for(float s=track.Length;s>=stop;s-=5)arcs.Add(s);
                foreach(float s in arcs.Reverse()){
                    var eye=track.PositionAt(s)+Vector3.up*2.6f;var left=crowns.Select(c=>Margin(current,eye-offset,c)).ToArray();var right=crowns.Select(c=>Margin(alternate,eye-offset,c)).ToArray();
                    rows.Add(FormattableString.Invariant($"{s:F2},{left.Count(v=>v>0)},{right.Count(v=>v>0)},{left.Max():F3},{right.Max():F3}"));
                    if(s==stop||s==24||s==225||s==326){var forward=(track.PositionAt(Mathf.Max(0,s-8))-track.PositionAt(s)).normalized;
                        var turn=s==326?.33f:s==225?.66f:.82f;var look=Vector3.Slerp(forward,(site.position+Vector3.up*2.4f-eye).normalized,turn);
                        WinterTeamViews.Close(cam,chunks,s==stop?"current-stop":"current-"+((int)s).ToString(CultureInfo.InvariantCulture),eye,eye+look*20,62);}
                }
                File.WriteAllLines(Path.Combine(dir,"clearance.csv"),rows);
                File.WriteAllText(Path.Combine(dir,"scope.txt"),"Current saved Unity scene and protected V07 candidate. Same curve, +2.6 m eye, 12 bounding-box roof crowns, 0.75 m terrain samples, every 5 m of branch plus 326/225/24 and actual source head stop "+stop.ToString("R",CultureInfo.InvariantCulture)+". Positive margin = terrain does not block sight to that crown, not proof of screen visibility or full-building occlusion. No trees, buildings, weather or fog in ray test. PNGs show actual current baseline with those scene features. No scene or input modification.");
            }finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",old);Object.DestroyImmediate(go);}
        }
    }
}
