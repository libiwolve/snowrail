using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    internal static class MainCityStreetView
    {
        [MenuItem("Snowrail/聚落/查看城市中心街道")]
        static void Capture(){
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请先打开已保存的正常长途沙盘。");
            var boot=UnityEngine.Object.FindObjectOfType<PcgWorldBootstrap>();
            var city=boot.places.bindings.Single(b=>b.placeId.Contains("city")).appearance;
            var streets=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true))
                .Single(t=>t.name=="Paths and stepped approaches"&&PrefabUtility.GetCorrespondingObjectFromSource(t.parent.gameObject)==city.prefab);
            bool updated=streets.Cast<Transform>().Any(t=>t.name=="六角雪庭环巷");
            string folder=Path.GetFullPath("../../美术/主项目集成-2026-11-12/city-hex-street");
            Directory.CreateDirectory(folder);
            string prev=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            var go=new GameObject("临时街心观察相机",typeof(Camera)){hideFlags=HideFlags.HideAndDontSave};
            try{
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",folder);
                var cam=go.GetComponent<Camera>();cam.CopyFrom(Camera.main);
                var focus=streets.position;
                cam.orthographic=true;cam.orthographicSize=15;cam.farClipPlane=240;
                go.transform.SetPositionAndRotation(focus+new Vector3(0,90,-8),Quaternion.LookRotation(new Vector3(0,-90,8)));
                WinterTeamViews.Save(cam,updated?"street-after":"street-before",1400,900);
            }finally{UnityEngine.Object.DestroyImmediate(go);Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prev);}
        }
    }
}
