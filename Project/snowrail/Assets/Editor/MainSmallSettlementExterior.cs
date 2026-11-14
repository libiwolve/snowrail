using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class MainSmallSettlementExterior
    {
        const string Models="Assets/Art/WinterSmallSettlements/Modules/";
        const string Sites="Assets/Art/WinterSettlementVariedCityV04/";
        [MenuItem("Snowrail/聚落/更新村庄与独居屋外观")]
        public static void Apply(){
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying||SceneManager.sceneCount!=1||scene.isDirty||!scene.path.StartsWith("Assets/LocalWinterFoodWorldV01/"))
                throw new InvalidOperationException("请在已保存的主长途地图编辑模式使用。");
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-12/small-settlements");Directory.CreateDirectory(output);
            string original=scene.path;
            var roots=new List<(GameObject root,string path,Bounds before)>();
            string[] names={"林屋","保温矮屋","储粮仓","公共炉房","柴棚"};
            var notes=new List<string>();
            try{
                Photos(output,"before");
                foreach(string name in names){
                    string path=Models+name+".prefab";
                    if(!File.Exists(output+"/"+name+"-before.prefab"))File.Copy(path,output+"/"+name+"-before.prefab");
                    var root=PrefabUtility.LoadPrefabContents(path);var before=SettlementCompositionBaker.BoundsOf(root);
                    roots.Add((root,path,before));
                    var detail=new WinterSmallExteriorDetail(root);
                    switch(name){case "林屋":detail.House(false);break;case "保温矮屋":detail.House(true);break;case "储粮仓":detail.Utility(false);break;case "公共炉房":detail.Utility(true);break;case "柴棚":detail.Wood();break;}
                    var after=SettlementCompositionBaker.BoundsOf(root);
                    if(after.min.x<before.min.x-.002f||after.min.y<before.min.y-.002f||after.min.z<before.min.z-.002f||
                        after.max.x>before.max.x+.002f||after.max.y>before.max.y+.002f||after.max.z>before.max.z+.002f)
                        throw new InvalidDataException(name+" 新外饰超出原有模块包围范围。before="+before+" after="+after);
                    // The lower face still supports the pre-fitted prefab instance.
                    if(Mathf.Abs(after.min.y-before.min.y)>.002f)throw new InvalidDataException(name+" 的落地基准改变。");
                    notes.Add(name+": bounds before "+before+"; after "+after+"; root identity "+GlobalObjectId.GetGlobalObjectIdSlow(AssetDatabase.LoadAssetAtPath<GameObject>(path)));
                }
                foreach(var item in roots)if(!PrefabUtility.SaveAsPrefabAsset(item.root,item.path))throw new IOException("模型保存失败："+item.path);
                AssetDatabase.SaveAssets();
            }catch(Exception e){File.WriteAllText(output+"/error.txt",e.ToString());throw;}
            finally{foreach(var item in roots)PrefabUtility.UnloadPrefabContents(item.root);}
            // Reopen existing scenes to verify nested prefab references and source contracts.
            try{
                foreach(var file in new[]{"G1cSnowJourney.unity","G1cClassroomDemo.unity","G1cExplorationJourney.unity","GrainDelivery.unity"})
                    notes.Add(file+": "+PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene("Assets/LocalWinterFoodWorldV01/"+file)));
                EditorSceneManager.OpenScene(original);
                Photos(output,"after");File.WriteAllLines(output+"/applied.txt",notes);
                Debug.Log("村庄与独居屋共享外观已更新："+output);
            }finally{if(SceneManager.GetActiveScene().path!=original)EditorSceneManager.OpenScene(original);}
        }

        [MenuItem("Snowrail/聚落/更新村中六角雪庭")]
        static void VillageStreets()
        {
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在已保存的正常长途沙盘中更新。");
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-12/village-street");Directory.CreateDirectory(output);
            var appearance=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(Sites+"VillageAppearance.asset");
            string path=AssetDatabase.GetAssetPath(appearance.prefab),recipePath=Sites+"VillageStreetComposition.asset";
            var root=PrefabUtility.LoadPrefabContents(path);
            SettlementComposition pending=null;SettlementCompositionBaker.Result built=null;
            try{
                if(!File.Exists(output+"/Village-before.prefab"))File.Copy(path,output+"/Village-before.prefab");
                Photos(output,"before");
                var roads=root.transform.Find("Paths and stepped approaches");
                if(!roads)throw new InvalidDataException("村庄缺少原雪路组。");
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
                var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
                var landscape=p.landscape.Read(map,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                var surface=new MapProtectedSurface(map,p.sharedSurface,landscape.Delta);
                var recipe=AssetDatabase.LoadAssetAtPath<SettlementComposition>(recipePath);
                if(!recipe){
                    pending=recipe=ScriptableObject.CreateInstance<SettlementComposition>();
                    recipe.centerCell=appearance.centerCell;recipe.displayName="村中六角雪庭";
                    recipe.designNotes="只替换村庄公共雪路；建筑、地基和统一占地保持。雪庭沿共同六边网格方向，路端保留原接点。";
                    var lanes=new List<SettlementLane>();
                    foreach(var group in roads.Cast<Transform>().GroupBy(t=>t.name)){
                        var first=group.First();var direction=first.forward;
                        var ordered=group.OrderBy(t=>Vector3.Dot(t.position,direction)).ToArray();
                        var a=root.transform.InverseTransformPoint(ordered[0].position-direction*(ordered[0].lossyScale.z-.02f)*.5f);
                        var b=root.transform.InverseTransformPoint(ordered.Last().position+direction*(ordered.Last().lossyScale.z-.02f)*.5f);
                        lanes.Add(new SettlementLane{name=group.Key,width=first.lossyScale.x,points=new[]{new Vector2(a.x,a.z),new Vector2(b.x,b.z)}});
                        recipe.pathMaterial=first.GetComponent<Renderer>().sharedMaterial;
                    }
                    var main=lanes.Single(l=>l.name=="村中雪路");
                    var wanted=Vector2.Lerp(main.points[0],main.points[1],.4f);
                    var cell=SettlementCompositionBaker.CellAt(map,appearance.position.x+wanted.x,appearance.position.z+wanted.y);
                    var center=new Vector2(cell.X-appearance.position.x,cell.Z-appearance.position.z);
                    float radius=map.CellW/Mathf.Sqrt(3)*2;
                    var ring=Enumerable.Range(0,6).Select(i=>center+new Vector2(Mathf.Sin(i*Mathf.PI/3),Mathf.Cos(i*Mathf.PI/3))*radius).ToArray();
                    var hits=new List<(float t,Vector2 point)>();var start=main.points[0];var delta=main.points[1]-start;
                    for(int i=0;i<6;i++){
                        var edge=ring[(i+1)%6]-ring[i];float det=Cross(delta,edge);if(Mathf.Abs(det)<.00001f)continue;
                        var offset=ring[i]-start;float t=Cross(offset,edge)/det,u=Cross(offset,delta)/det;
                        if(t>=0&&t<=1&&u>=0&&u<=1)hits.Add((t,start+delta*t));
                    }
                    if(hits.Count!=2)throw new InvalidDataException("村道与雪庭没有两个明确接点。");
                    hits.Sort((a,b)=>a.t.CompareTo(b.t));lanes.Remove(main);
                    lanes.Add(new SettlementLane{name="村中雪路南段",width=main.width,points=new[]{main.points[0],hits[0].point}});
                    lanes.Add(new SettlementLane{name="村中雪路北段",width=main.width,points=new[]{hits[1].point,main.points[1]}});
                    lanes.Add(new SettlementLane{name="六角雪庭环路",width=main.width,points=ring.Concat(new[]{ring[0]}).ToArray()});
                    recipe.lanes=lanes.Where(l=>l.name.StartsWith("村中雪路",StringComparison.Ordinal)||l.name=="六角雪庭环路").ToArray();recipe.foundationMaterial=recipe.pathMaterial;
                }
                built=SettlementCompositionBaker.Build(recipe,map,surface);
                var fresh=built.root.transform.Find("Paths and stepped approaches");
                var buildings=root.GetComponentsInChildren<Transform>().Where(t=>t!=root.transform&&PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
                    .Select(t=>SettlementCompositionBaker.BoundsOf(t.gameObject)).ToArray();
                var reserved=new HashSet<int>(appearance.reservedCells);
                var oldMain=roads.Cast<Transform>().Where(t=>t.name.StartsWith("村中雪路",StringComparison.Ordinal)).ToArray();
                var oldDirection=oldMain[0].forward;
                var oldSorted=oldMain.OrderBy(t=>Vector3.Dot(t.position,oldDirection)).ToArray();
                var oldA=root.transform.InverseTransformPoint(oldSorted[0].position-oldDirection*oldSorted[0].lossyScale.z*.5f);
                var oldB=root.transform.InverseTransformPoint(oldSorted.Last().position+oldDirection*oldSorted.Last().lossyScale.z*.5f);
                var line=new Vector2(oldB.x-oldA.x,oldB.z-oldA.z);float lineLength=line.magnitude;line/=lineLength;
                bool OnOriginalLane(Renderer r){
                    var mesh=r.GetComponent<MeshFilter>().sharedMesh.bounds;
                    foreach(float x in new[]{mesh.min.x,mesh.max.x})foreach(float z in new[]{mesh.min.z,mesh.max.z}){
                        var local=r.transform.TransformPoint(new Vector3(x,mesh.center.y,z))-built.root.transform.position;
                        var offset=new Vector2(local.x-oldA.x,local.z-oldA.z);float along=Vector2.Dot(offset,line);
                        if(along<-.03f||along>lineLength+.03f||Mathf.Abs(Cross(offset,line))>oldMain[0].lossyScale.x*.5f+.03f)return false;
                    }
                    return true;
                }
                foreach(var r in fresh.GetComponentsInChildren<Renderer>()){
                    var bounds=r.bounds;
                    if(PcgFootprintCells.Cover(map,new[]{bounds},Array.Empty<int>()).Any(id=>!reserved.Contains(id)))
                        throw new InvalidDataException("新雪路超出现有统一占地。");
                    bounds.center-=built.root.transform.position-root.transform.position;
                    // Retained straight runs may already touch a rotated building's broad bounds.
                    // Accept only geometry wholly inside the original road strip in that case.
                    if(!OnOriginalLane(r)&&buildings.Any(b=>bounds.min.x<b.max.x&&bounds.max.x>b.min.x&&bounds.min.z<b.max.z&&bounds.max.z>b.min.z))
                        throw new InvalidDataException("新雪路与既有建筑相交："+r.name);
                }
                // Keep the three existing cross-streets byte-for-byte; only replace the central run.
                foreach(var old in roads.Cast<Transform>().Where(t=>t.name.StartsWith("村中雪路",StringComparison.Ordinal)||t.name=="六角雪庭环路").ToArray())Object.DestroyImmediate(old.gameObject);
                foreach(var segment in fresh.Cast<Transform>().ToArray())segment.SetParent(roads,false);
                if(pending){AssetDatabase.CreateAsset(pending,recipePath);pending=null;}
                if(!PrefabUtility.SaveAsPrefabAsset(root,path))throw new IOException("村庄雪路保存失败。");
                AssetDatabase.SaveAssets();
                File.WriteAllText(output+"/applied.txt","Village streets use saved composition. Original building instances, root identity and appearance footprint retained. No scene/world regeneration or train edits.");
            }
            finally{if(pending)Object.DestroyImmediate(pending);if(built!=null)Object.DestroyImmediate(built.root);PrefabUtility.UnloadPrefabContents(root);}
            Photos(output,"after");
        }
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;

        internal static void Photos(string output,string phase){
            var chunks=Object.FindObjectsOfType<MapStreamChunk>();var root=new GameObject("小聚落外观观察镜头"){hideFlags=HideFlags.HideAndDontSave};
            string prior=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            try{
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);var cam=root.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
                foreach(string name in new[]{"Village","Dwelling"}){
                    var appearance=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(Sites+name+"Appearance.asset");
                    var objects=Object.FindObjectsOfType<Transform>().Where(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==appearance.prefab).ToArray();
                    if(objects.Length!=1)throw new InvalidDataException(name+" 场景实例不唯一。");
                    var site=objects[0];
                    var at=site.position;
                    WinterTeamViews.Close(cam,chunks,name+"-"+phase,at+new Vector3(16,14.4f,-16),at,58);
                    var cabin=site.GetComponentsInChildren<Transform>().First(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&
                        PrefabUtility.GetCorrespondingObjectFromOriginalSource(t.gameObject)==AssetDatabase.LoadAssetAtPath<GameObject>(Models+"林屋.prefab"));
                    WinterTeamViews.Close(cam,chunks,name+"-door-"+phase,cabin.TransformPoint(new Vector3(5,3.6f,-7.5f)),cabin.TransformPoint(new Vector3(0,1.6f,-.8f)),58);
                }
            }finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prior);Object.DestroyImmediate(root);}
        }
    }
}
