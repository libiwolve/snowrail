using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterSettlementIdentityViews
    {
        [MenuItem("Snowrail/聚落/查看本轮聚落生计外观")]
        public static void Capture()
        {
            var scene=UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            if(Application.isPlaying||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请打开原正常沙盘编辑场景。");
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-13/settlement-identity");
            Directory.CreateDirectory(output);
            string previous=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            var cameraRoot=new GameObject("临时聚落美术镜头"){hideFlags=HideFlags.HideAndDontSave};
            try
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);
                var camera=cameraRoot.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;
                var chunks=Object.FindObjectsOfType<MapStreamChunk>();
                Transform Site(string path)
                {
                    var appearance=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(path);
                    if(!appearance)throw new InvalidDataException(path);
                    return Object.FindObjectsOfType<Transform>().Single(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==appearance.prefab);
                }
                foreach(string name in new[]{"WestDepot","EastOutpost"})
                {
                    var site=Site("Assets/Art/WinterSettledStations/"+name+"/Appearance.asset");
                    string role=name=="WestDepot"?"depot/0":"workshop/0";
                    var host=site.GetComponentsInChildren<Transform>().Single(t=>t.name==role);
                    var renderers=host.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();
                    var b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);
                    float size=Mathf.Max(b.size.x,b.size.z);
                    var target=b.center-Vector3.up*b.extents.y*.2f;
                    WinterTeamViews.Close(camera,chunks,name+"-work",target+host.right*size*.8f-host.forward*size*1.35f+Vector3.up*size*.5f,target,54);
                    WinterTeamViews.Close(camera,chunks,name+"-whole",site.position+new Vector3(18,22,-26),site.position,58);
                }
                foreach(string name in new[]{"Village","Dwelling","City"})
                {
                    var site=Site("Assets/Art/WinterSettlementVariedCityV04/"+name+"Appearance.asset");
                    bool city=name=="City";
                    WinterTeamViews.Close(camera,chunks,name+"-whole",site.position+(city?new Vector3(65,58,-65):new Vector3(19,16,-21)),site.position,58);
                    if(city)
                    {
                        var heat=site.GetComponentsInChildren<Transform>().First(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&
                            AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromOriginalSource(t.gameObject)).EndsWith("/集中供热厂.prefab",StringComparison.Ordinal));
                        var target=heat.position+Vector3.up*3;
                        WinterTeamViews.Close(camera,chunks,"City-work",target+new Vector3(16,12,-17),target,56);
                        continue;
                    }
                    string role=name=="Village"?"store/0":"home/0 detail wood";
                    var host=site.GetComponentsInChildren<Transform>().Single(t=>t.name==role);
                    var rs=host.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();
                    var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
                    float size=Mathf.Max(b.size.x,b.size.z);
                    WinterTeamViews.Close(camera,chunks,name+"-work",b.center+host.right*size*.75f-host.forward*size*1.3f+Vector3.up*size*.45f,b.center,56);
                }
            }
            finally { Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",previous);Object.DestroyImmediate(cameraRoot); }
        }
    }
}
