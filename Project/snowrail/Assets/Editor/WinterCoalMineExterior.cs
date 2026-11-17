using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    public static class WinterCoalMineExterior
    {
        const string Root="Assets/Art/WinterRuralTemplates/CoalWorkersVillage";
        [MenuItem("Snowrail/聚落/查看煤村矿井外观")]
        public static void Capture()
        {
            var scene=UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在已保存的主沙盘编辑状态查看。");
            var a=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(Root+"/Site/Appearance.asset");
            var at=Object.FindObjectsOfType<Transform>().Single(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==a.prefab);
            var mine=at.GetComponentsInChildren<Transform>().Single(t=>t.name=="work/0");
            var coal=at.GetComponentsInChildren<Transform>().Single(t=>t.name=="work/1");
            var b=SettlementCompositionBaker.BoundsOf(mine.gameObject);b.Encapsulate(SettlementCompositionBaker.BoundsOf(coal.gameObject));
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-13/coal-mine/views");Directory.CreateDirectory(output);
            string previous=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            var go=new GameObject("临时煤井取景"){hideFlags=HideFlags.HideAndDontSave};
            try{
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);
                var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
                var chunks=Object.FindObjectsOfType<Snowrail.Map.Presentation.MapStreamChunk>();
                WinterTeamViews.Close(cam,chunks,"mine",b.center+new Vector3(13,9,17),b.center,56);
                WinterTeamViews.Close(cam,chunks,"village",at.position+new Vector3(30,34,-40),at.position+Vector3.forward*6,57);
            }
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",previous);Object.DestroyImmediate(go);}
            Debug.Log("煤村矿井实景："+output);
        }
        [MenuItem("Snowrail/聚落/接入煤村矿井与煤棚外观")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请在编辑状态接入外观。");
            var sources=WinterCoalMineModels.Ensure();
            if(sources==null||sources.Length!=2||sources.Any(s=>!s))throw new InvalidOperationException("需要井口和煤棚两个模型。");
            string sitePath=Root+"/Site/Settlement.prefab";
            var paths=new[]{sitePath,Root+"/Composition.asset",Root+"/Site/Composition.asset"};
            var recipes=paths.Skip(1).Select(AssetDatabase.LoadAssetAtPath<SettlementComposition>).ToArray();
            var appearance=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(Root+"/Site/Appearance.asset");
            if(!appearance||recipes.Any(r=>!r)||!appearance.prefab)throw new InvalidOperationException("煤村源未完整落位。");
            string backup=Path.GetFullPath("../../美术/主项目集成-2026-11-13/coal-mine/backup/"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(backup);
            for(int i=0;i<paths.Length;i++)File.Copy(paths[i],Path.Combine(backup,i+"-"+Path.GetFileName(paths[i])));
            var site=PrefabUtility.LoadPrefabContents(sitePath);
            try
            {
                for(int i=0;i<2;i++)
                {
                    string name="work/"+i;
                    var host=site.GetComponentsInChildren<Transform>().Single(t=>t.name==name);
                    if(PrefabUtility.GetCorrespondingObjectFromSource(host.gameObject)==sources[i])continue;
                    var old=SettlementCompositionBaker.BoundsOf(host.gameObject);
                    var next=(GameObject)PrefabUtility.InstantiatePrefab(sources[i],host.parent);
                    next.name=name;next.transform.SetPositionAndRotation(host.position,host.rotation);
                    var b=SettlementCompositionBaker.BoundsOf(next);
                    float scale=Mathf.Min(1,old.size.x/b.size.x*.985f,old.size.z/b.size.z*.985f);
                    next.transform.localScale=Vector3.one*scale;b=SettlementCompositionBaker.BoundsOf(next);
                    next.transform.position+=new Vector3(old.center.x-b.center.x,old.min.y-b.min.y,old.center.z-b.center.z);
                    b=SettlementCompositionBaker.BoundsOf(next);
                    if(b.min.x<old.min.x-.002f||b.max.x>old.max.x+.002f||b.min.z<old.min.z-.002f||b.max.z>old.max.z+.002f)
                        throw new InvalidOperationException("采煤模型超出原工区平面占地。");
                    Vector3 delta=next.transform.position-host.position;
                    foreach(var recipe in recipes){
                        var module=recipe.modules.Single(m=>m.name==name);module.prefab=sources[i];module.scale=Vector3.one*scale;
                        module.offset+=new Vector3(delta.x,0,delta.z);
                    }
                    PrefabUtility.RecordPrefabInstancePropertyModifications(next.transform);
                    Object.DestroyImmediate(host.gameObject);
                }
                // The original workshop prop was much smaller than its available service yard.
                // Keep the headframe at its authored scale inside the shared village envelope.
                var head=site.GetComponentsInChildren<Transform>().Single(t=>t.name=="work/0");
                var before=SettlementCompositionBaker.BoundsOf(head.gameObject);var priorPosition=head.position;
                head.localScale=Vector3.one;
                var tall=SettlementCompositionBaker.BoundsOf(head.gameObject);
                var yard=appearance.zones.Single().bounds;yard.center-=appearance.position;
                float xShift=Mathf.Max(0,yard.min.x+.12f-tall.min.x)+Mathf.Min(0,yard.max.x-.12f-tall.max.x);
                float zShift=Mathf.Max(0,yard.min.z+.12f-tall.min.z)+Mathf.Min(0,yard.max.z-.12f-tall.max.z);
                head.position+=new Vector3(xShift,before.min.y-tall.min.y,zShift);
                var footprint=SettlementGenerationChecks.Footprint(head);
                foreach(var module in recipes[1].modules.Where(m=>m.name!="work/0")){
                    var other=site.GetComponentsInChildren<Transform>().Single(t=>t.name==module.name);
                    if(SettlementGenerationChecks.Overlap(footprint,SettlementGenerationChecks.Footprint(other)))throw new InvalidOperationException("提升架碰到其他建筑："+module.name);
                }
                var roads=site.transform.Find("Paths and stepped approaches");
                if(roads)foreach(var road in roads.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name!="Stair support"))
                    if(SettlementGenerationChecks.Overlap(footprint,SettlementGenerationChecks.Footprint(road.transform)))throw new InvalidOperationException("提升架碰到公共小路。");
                var shift=head.position-priorPosition;
                foreach(var recipe in recipes){var module=recipe.modules.Single(m=>m.name=="work/0");module.scale=Vector3.one;module.offset+=new Vector3(shift.x,0,shift.z);}
                PrefabUtility.RecordPrefabInstancePropertyModifications(head);
                var actual=SettlementCompositionBaker.BoundsOf(site);
                actual.center+=appearance.position;
                var zone=appearance.zones.Single().bounds;
                if(actual.min.x<zone.min.x||actual.max.x>zone.max.x||actual.min.z<zone.min.z||actual.max.z>zone.max.z)
                    throw new InvalidOperationException("矿井或煤棚超出煤村统一平面占地。");
                // Height changes the silhouette; the registered footprint is a horizontal exclusion.
                foreach(var recipe in recipes){
                    recipe.displayName="煤井工人村";
                    const string note=" Coal shaft headframe and coal handling shelter replace workshop/storage inside the existing shared village XZ footprint; exterior only, no underground scene or added coal resources.";
                    if(!recipe.designNotes.Contains(note))recipe.designNotes+=note;
                    EditorUtility.SetDirty(recipe);
                }
                if(!PrefabUtility.SaveAsPrefabAsset(site,sitePath))throw new IOException("煤村外观保存失败。");
                foreach(var recipe in recipes)AssetDatabase.SaveAssetIfDirty(recipe);
                File.WriteAllText(Path.GetDirectoryName(backup)+"/applied.txt","Saved coal village source prefab and both composition inputs. XZ envelope, position, reserved cells and route unchanged. Added surface shaft headframe and coal handling shelter; mining mechanics not implemented. Backup="+backup);
                Debug.Log("煤井工人村外观已接入："+sitePath);
            }
            catch{
                for(int i=0;i<paths.Length;i++){File.Copy(Path.Combine(backup,i+"-"+Path.GetFileName(paths[i])),paths[i],true);AssetDatabase.ImportAsset(paths[i],ImportAssetOptions.ForceUpdate);}
                throw;
            }
            finally{PrefabUtility.UnloadPrefabContents(site);}
        }
    }
}
