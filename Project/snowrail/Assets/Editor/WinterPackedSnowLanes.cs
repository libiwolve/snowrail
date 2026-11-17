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
    // Adds surface coordinates to existing fitted geometry. No relocation, resampling or clearance changes.
    internal static class WinterPackedSnowLanes
    {
        const string MaterialPath="Assets/Art/WinterJourneyPacing/Stops/PackedSnow.mat";
        internal static Material Material()
        {
            var saved=AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);if(saved)return saved;
            var shader=Shader.Find("Snowrail/Packed Snow Lane");if(!shader)throw new InvalidOperationException("缺少压实雪路材质程序。");
            Directory.CreateDirectory(Path.GetDirectoryName(MaterialPath));AssetDatabase.Refresh();
            saved=new Material(shader){name="压实雪路与雪橇磨痕"};AssetDatabase.CreateAsset(saved,MaterialPath);return saved;
        }
        internal static void SetCoordinates(Mesh mesh,IReadOnlyList<Vector3> path)
        {
            if(path==null||path.Count<2)throw new InvalidOperationException("雪路缺少实际路径。");
            var lengths=new float[path.Count];
            for(int i=1;i<path.Count;i++)lengths[i]=lengths[i-1]+Vector3.Distance(path[i-1],path[i]);
            var vertices=mesh.vertices;var uv=new Vector2[vertices.Length];
            for(int v=0;v<vertices.Length;v++)
            {
                var point=new Vector2(vertices[v].x,vertices[v].z);float best=float.PositiveInfinity;
                for(int i=1;i<path.Count;i++)
                {
                    var a=new Vector2(path[i-1].x,path[i-1].z);var d=new Vector2(path[i].x-path[i-1].x,path[i].z-path[i-1].z);
                    if(d.sqrMagnitude<.000001f)continue;
                    float t=Mathf.Clamp01(Vector2.Dot(point-a,d)/d.sqrMagnitude);var delta=point-(a+d*t);float distance=delta.sqrMagnitude;
                    if(distance>=best)continue;best=distance;
                    var right=new Vector2(d.y,-d.x).normalized;
                    uv[v]=new Vector2(Vector2.Dot(delta,right),Mathf.Lerp(lengths[i-1],lengths[i],t));
                }
                if(float.IsInfinity(best))throw new InvalidOperationException("雪路路径没有有效线段。");
            }
            mesh.uv=uv;
        }
        [MenuItem("Snowrail/聚落/将两镇入镇路改为压实雪路")]
        static void Apply()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||EditorSceneManager.sceneCount!=1||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在单个已保存主沙盘编辑状态更新雪路。");
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var stops=world.settlementStops;if(stops.Length!=2)throw new InvalidOperationException("需要现役两镇停靠源。");
            string backup=Path.GetFullPath("../../美术/主项目集成-2026-11-13/journey-pacing/snow-lanes-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            var files=stops.SelectMany(s=>new[]{Path.GetDirectoryName(AssetDatabase.GetAssetPath(s))+"/Road.asset",AssetDatabase.GetAssetPath(s.appearance.prefab)}).ToArray();
            foreach(var path in files){var target=Path.Combine(backup,path);Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(path,target);}
            string before=PcgSettlementStopRegions.ContentFingerprint(stops);
            var material=Material();
            try
            {
                foreach(var stop in stops)
                {
                    var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Path.GetDirectoryName(AssetDatabase.GetAssetPath(stop))+"/Road.asset");
                    if(!mesh)throw new InvalidOperationException("缺少已拟合道路网格。");
                    SetCoordinates(mesh,stop.accessPath);EditorUtility.SetDirty(mesh);AssetDatabase.SaveAssetIfDirty(mesh);
                    string prefabPath=AssetDatabase.GetAssetPath(stop.appearance.prefab);var prefab=PrefabUtility.LoadPrefabContents(prefabPath);
                    try
                    {
                        var filter=prefab.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.sharedMesh==mesh);
                        filter.GetComponent<MeshRenderer>().sharedMaterial=material;
                        if(!PrefabUtility.SaveAsPrefabAsset(prefab,prefabPath))throw new IOException("雪路外观保存失败。");
                    }
                    finally{PrefabUtility.UnloadPrefabContents(prefab);}
                    File.AppendAllText(backup+"/applied.txt",stop.name+": existing road vertices/triangles unchanged; snow material and lane UV saved.\n");
                }
                if(PcgSettlementStopRegions.ContentFingerprint(stops)!=before)throw new InvalidOperationException("外观更新意外改变停靠语义来源。");
                AssetDatabase.SaveAssets();File.AppendAllText(backup+"/applied.txt","Stop positions, road footprint and place ownership unchanged.\n");
            }
            catch
            {
                foreach(var path in files){File.Copy(Path.Combine(backup,path),path,true);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);}throw;
            }
            Debug.Log("两镇压实雪路已保存并接回现役源外观："+backup);
        }
    }
}
