using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    public static class WinterRegionalCityViews
    {
        [MenuItem("Snowrail/聚落/查看已落位的区域城市")]
        public static void Capture()=>CaptureSites(new[]{"Transport","Mining"}.Select(k=>(k,WinterRegionalCityTemplates.Folder+"/"+k+"/Site/Appearance.asset")).ToArray(),"regional-cities");
        [MenuItem("Snowrail/聚落/查看已落位的村庄与散居")]
        public static void Rural()=>CaptureSites(WinterRuralTemplates.Keys.Select(k=>(k,WinterRuralTemplates.Folder+"/"+k+"/Site/Appearance.asset")).Where(x=>File.Exists(x.Item2)).ToArray(),"rural-settlements");
        [MenuItem("Snowrail/聚落/查看已落位的新增城镇")]
        public static void Towns()=>CaptureSites(new[]{"Timber","Supply"}.Select(k=>(k,"Assets/Art/WinterAdditionalTowns/"+k+"/Site/Appearance.asset")).Where(x=>File.Exists(x.Item2)).ToArray(),"additional-towns");
        internal static void CaptureSites((string kind,string path)[] sites,string batch,string[] focusModules=null)
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在已保存主沙盘中取景。");
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-13/"+batch+"/views");
            Directory.CreateDirectory(output);
            var old=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            var go=new GameObject("临时区域城市取景"){hideFlags=HideFlags.HideAndDontSave};
            try{
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);
                var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
                var roots=scene.GetRootGameObjects();
                var transforms=roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
                var chunks=roots.SelectMany(r=>r.GetComponentsInChildren<MapStreamChunk>(true)).ToArray();
                foreach(var input in sites){
                    string kind=input.kind;
                    var appearance=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(input.path);
                    if(!appearance||!appearance.prefab)throw new InvalidOperationException("缺少已落位城市："+kind);
                    var site=transforms.Single(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&
                        PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==appearance.prefab);
                    var rs=focusModules==null?site.GetComponentsInChildren<Renderer>():site.GetComponentsInChildren<Transform>()
                        .Where(t=>focusModules.Contains(t.name)).SelectMany(t=>t.GetComponentsInChildren<Renderer>()).Distinct().ToArray();
                    if(rs.Length==0)throw new InvalidOperationException("没有可取景的建筑："+kind);
                    var bounds=rs[0].bounds;
                    foreach(var r in rs)bounds.Encapsulate(r.bounds);
                    var center=bounds.center;float width=Mathf.Max(bounds.size.x,bounds.size.z);
                    WinterTeamViews.Close(cam,chunks,kind+"-whole",center+new Vector3(width*.72f,width*.9f,-width*.9f),center,56);
                    WinterTeamViews.Close(cam,chunks,kind+"-street",center+new Vector3(width*.36f,width*.26f,-width*.45f),center,60);
                }
                File.WriteAllText(output+"/capture.txt",scene.path+"; actual registered city instances and saved nearby landscape. Editor cameras only; no scene or world changes.");
            }
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",old);Object.DestroyImmediate(go);}
            Debug.Log("区域城市实景："+output);
        }
    }
}
