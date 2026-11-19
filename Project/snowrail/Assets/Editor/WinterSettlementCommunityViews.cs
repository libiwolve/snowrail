using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterSettlementCommunityViews
    {
        [MenuItem("Snowrail/聚落/查看林村暖房与农区供热站")]
        public static void WarmPlaces()
        {
            if(Application.isPlaying||UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")throw new InvalidOperationException("请打开正常沙盘编辑场景。");
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-13/settlement-living");Directory.CreateDirectory(output);
            string prior=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            var root=new GameObject("临时供暖设施镜头"){hideFlags=HideFlags.HideAndDontSave};
            try
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);
                var cam=root.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
                var chunks=Object.FindObjectsOfType<MapStreamChunk>();
                foreach(string name in new[]{"village","farm"})
                {
                    string path=name=="village"?"Assets/Art/WinterSettlementVariedCityV04/Village.prefab":"Assets/Art/WinterGrainDepotV02/FarmWithGrainLoading.prefab";
                    var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    var site=Object.FindObjectsOfType<Transform>().Single(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==source);
                    var host=site.GetComponentsInChildren<Transform>().Single(t=>t.name=="heat/0");
                    var renderers=host.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();
                    var b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);
                    float size=Mathf.Max(b.size.x,b.size.z);
                    WinterTeamViews.Close(cam,chunks,name+"-heat",b.center+host.right*size*.7f-host.forward*size*1.3f+Vector3.up*size*.6f,b.center,55);
                    WinterTeamViews.Close(cam,chunks,name+"-whole",site.position+(name=="village"?new Vector3(21,19,-26):new Vector3(60,55,-70)),site.position,59);
                }
            }
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prior);Object.DestroyImmediate(root);}
        }

        [MenuItem("Snowrail/聚落/查看聚落公共生活外观")]
        public static void Capture()
        {
            if(Application.isPlaying||UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")throw new InvalidOperationException("请打开正常沙盘编辑场景。");
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-13/settlement-community");Directory.CreateDirectory(output);
            string prior=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            var root=new GameObject("临时公共生活镜头"){hideFlags=HideFlags.HideAndDontSave};
            try
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);
                var cam=root.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
                var chunks=Object.FindObjectsOfType<MapStreamChunk>();
                Transform Site(string path)=>Object.FindObjectsOfType<Transform>().Single(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&
                    PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==AssetDatabase.LoadAssetAtPath<GameObject>(path));
                Transform Host(Transform site,string name)=>site.GetComponentsInChildren<Transform>().Single(t=>t.name==name);
                void Shot(string file,Transform host,Vector3 eye,Vector3 target,float fov=55)=>WinterTeamViews.Close(cam,chunks,file,host.TransformPoint(eye),host.TransformPoint(target),fov);
                var west=Site("Assets/Art/WinterSettledStations/WestDepot/Town.prefab");
                var shop=Host(west,"西站街角补给铺");Shot("west-shop",shop,new Vector3(6,4,-9),new Vector3(0,1.6f,0));
                var east=Site("Assets/Art/WinterSettledStations/EastOutpost/Town.prefab");
                Shot("east-watch",Host(east,"station/0"),new Vector3(7,4.8f,-10),new Vector3(0,1.5f,0));
                var city=Site("Assets/Art/WinterSettlementVariedCityV04/City.prefab");
                var clinic=Host(city,"ward0_0_2/0");var kitchen=Host(city,"ward0_0_3/0");
                var mid=(clinic.position+kitchen.position)*.5f+Vector3.up*2;
                WinterTeamViews.Close(cam,chunks,"city-community",mid+new Vector3(0,7,-16),mid,55);
                Shot("city-clinic",clinic,new Vector3(-4,3.7f,-8),new Vector3(0,1.5f,-1));
                Shot("city-kitchen",kitchen,new Vector3(4,3.7f,-8),new Vector3(0,1.5f,-1));
                var farm=Site("Assets/Art/WinterGrainDepotV02/FarmWithGrainLoading.prefab");
                for(int i=0;i<3;i++)Shot("farm-store-"+i,Host(farm,"grain/"+i),new Vector3(4.2f,3.6f,-7),new Vector3(0,1.5f,0));
                var grain=Host(farm,"grain/1");Shot("farm-stores",grain,new Vector3(18,14,-24),Vector3.zero,59);
            }
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prior);Object.DestroyImmediate(root);}
        }
    }
}
