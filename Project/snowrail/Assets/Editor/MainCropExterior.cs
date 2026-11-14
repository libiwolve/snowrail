using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class MainCropExterior
    {
        const string Farm="Assets/Art/WinterGrainDepotV02/Appearance.asset";
        [MenuItem("Snowrail/聚落/更新粮食区作物与暖棚")]
        public static void Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying||SceneManager.sceneCount!=1||scene.isDirty||!scene.path.StartsWith("Assets/LocalWinterFoodWorldV01/"))
                throw new InvalidOperationException("请在已保存的主长途地图编辑模式使用。");
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-12/crop-exterior");Directory.CreateDirectory(output);
            var notes=new List<string>();
            try
            {
                if(!File.Exists(output+"/farm-before.png"))Photos(output,"before");
                foreach(bool wheat in new[]{true,false})
                {
                    string name=wheat?"小麦暖棚":"土豆暖棚";string path=WinterGreenhouseExterior.Folder+name+".prefab";
                    foreach(string suffix in new[]{".prefab","-种植.asset"})
                        if(!File.Exists(output+"/"+name+"-before"+suffix))File.Copy(WinterGreenhouseExterior.Folder+name+suffix,output+"/"+name+"-before"+suffix);
                    var root=PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        var before=SettlementCompositionBaker.BoundsOf(root);WinterGreenhouseExterior.Apply(root,wheat);
                        var after=SettlementCompositionBaker.BoundsOf(root);
                        if(after.min.x<before.min.x-.002f||after.min.y<before.min.y-.002f||after.min.z<before.min.z-.002f||
                           after.max.x>before.max.x+.002f||after.max.y>before.max.y+.002f||after.max.z>before.max.z+.002f)
                            throw new InvalidDataException(name+" 外饰超出原有包围范围："+before+" -> "+after);
                        if(!PrefabUtility.SaveAsPrefabAsset(root,path))throw new IOException("暖棚保存失败。");
                        notes.Add(name+": same source GUID and bounds "+before+" -> "+after);
                    }
                    finally{PrefabUtility.UnloadPrefabContents(root);}
                }
                AssetDatabase.SaveAssets();
                foreach(string name in new[]{"小麦暖棚","土豆暖棚"})AssetDatabase.ImportAsset(WinterGreenhouseExterior.Folder+name+"-种植.asset",ImportAssetOptions.ForceUpdate);
                notes.Add(PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(scene.path)));
                Photos(output,"after");File.WriteAllLines(output+"/applied.txt",notes);Debug.Log("主地图作物与暖棚外观已更新："+output);
            }
            catch(Exception e){File.WriteAllText(output+"/error.txt",e.ToString());throw;}
        }
        [MenuItem("Snowrail/聚落/接入暖棚下檐局部积雪")]
        static void SnowEaves()
        {
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||SceneManager.sceneCount!=1||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")throw new InvalidOperationException("需要已保存的正常主沙盘。");
            var output=Path.GetFullPath("../../美术/主项目集成-2026-11-13/greenhouse-eaves/"+DateTime.Now.ToString("HHmmss"));Directory.CreateDirectory(output);
            Photos(output,"before");
            foreach(bool wheat in new[]{true,false}){
                string name=wheat?"小麦暖棚":"土豆暖棚",path=WinterGreenhouseExterior.Folder+name+"-薄雪檐.asset";
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(WinterGreenhouseExterior.Folder+name+".prefab");
                if(!mesh||prefab.transform.Find("薄雪檐").GetComponent<MeshFilter>().sharedMesh!=mesh)throw new InvalidDataException("暖棚下檐来源不符："+name);
                File.Copy(path,Path.Combine(output,name+"-原雪檐.asset"));
                var built=WinterGreenhouseSnow.Build(wheat).Mesh(mesh.name);
                try{
                    var envelope=SettlementCompositionBaker.BoundsOf(prefab);
                    if(!envelope.Contains(built.bounds.min)||!envelope.Contains(built.bounds.max))throw new InvalidDataException("积雪超出既有暖棚包围盒："+name);
                    mesh.Clear();mesh.indexFormat=built.indexFormat;mesh.vertices=built.vertices;mesh.normals=built.normals;
                    mesh.uv=built.uv;mesh.colors32=built.colors32;mesh.triangles=built.triangles;mesh.bounds=built.bounds;
                    mesh.UploadMeshData(false);EditorUtility.SetDirty(mesh);AssetDatabase.SaveAssetIfDirty(mesh);
                }finally{Object.DestroyImmediate(built);}
            }
            Photos(output,"after");File.WriteAllText(output+"/applied.txt",PcgSavedWorldScene.Verify(scene)+" Existing two frost meshes updated in place, source builder connected. No footprint or terrain change.");
        }
        [MenuItem("Snowrail/聚落/贴合六边暖棚地基")]
        static void FitBases(){
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||SceneManager.sceneCount!=1||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")throw new InvalidOperationException("需要已保存的正常主沙盘。");
            var output=Path.GetFullPath("../../美术/主项目集成-2026-11-13/greenhouse-bases/"+DateTime.Now.ToString("HHmmss"));Directory.CreateDirectory(output);
            Photos(output,"before");
            var farm=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(Farm);var farmPath=AssetDatabase.GetAssetPath(farm.prefab);
            File.Copy(farmPath,output+"/农区原件.prefab");
            foreach(string name in new[]{"土豆暖棚","小麦暖棚"}){
                var modulePath=WinterGreenhouseExterior.Folder+name+".prefab";File.Copy(modulePath,output+"/"+name+".prefab");
                var module=PrefabUtility.LoadPrefabContents(modulePath);
                try{WinterCropFooting.Bind(module,WinterGreenhouseExterior.Folder);if(!PrefabUtility.SaveAsPrefabAsset(module,modulePath))throw new IOException(modulePath);}
                finally{PrefabUtility.UnloadPrefabContents(module);}
            }
            var root=PrefabUtility.LoadPrefabContents(farmPath);
            try{
                var shapes=root.GetComponentsInChildren<PcgFootingShape>();if(shapes.Length!=12)throw new InvalidDataException("农区应有十二个暖棚模块，实际 "+shapes.Length);
                foreach(var shape in shapes){
                    var footing=shape.transform.parent.Cast<Transform>().Single(t=>t.name==shape.name+" - stone footing").GetComponent<MeshFilter>();
                    var before=footing.GetComponent<Renderer>().bounds;shape.ApplyTo(footing);
                    if(!before.Equals(footing.GetComponent<Renderer>().bounds))throw new InvalidDataException("地基边界发生变化："+shape.name);
                }
                if(!PrefabUtility.SaveAsPrefabAsset(root,farmPath))throw new IOException(farmPath);
            }finally{PrefabUtility.UnloadPrefabContents(root);}
            var live=Object.FindObjectsOfType<PcgFootingShape>();if(live.Length!=12||live.Any(shape=>shape.transform.parent.Cast<Transform>().Single(t=>t.name==shape.name+" - stone footing").GetComponent<MeshFilter>().sharedMesh!=shape.mesh))throw new InvalidDataException("主场景地基未接线。");
            Photos(output,"after");File.WriteAllText(output+"/verified.txt",PcgSavedWorldScene.Verify(scene)+" 12 live crop footings share the normalized hex mesh; original world AABBs exact; both source modules configured and baker connected. No change to rail or reserved cells.");
        }
        static void Photos(string output,string phase)
        {
            var appearance=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(Farm);
            var site=Object.FindObjectsOfType<Transform>().Single(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==appearance.prefab);
            var chunks=Object.FindObjectsOfType<MapStreamChunk>();var root=new GameObject("粮食区观察镜头"){hideFlags=HideFlags.HideAndDontSave};
            string prior=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            try
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);var cam=root.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
                cam.orthographic=true;cam.orthographicSize=110;cam.transform.SetPositionAndRotation(site.position+Vector3.up*450,Quaternion.LookRotation(Vector3.down,Vector3.forward));WinterTeamViews.Save(cam,"basin-plan-"+phase,1280,720);
                WinterTeamViews.Close(cam,chunks,"farm-"+phase,site.position+new Vector3(-42,35,-46),site.position+new Vector3(0,0,3),56);
                foreach(string name in new[]{"小麦暖棚","土豆暖棚"})
                {
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(WinterGreenhouseExterior.Folder+name+".prefab");
                    var house=site.GetComponentsInChildren<Transform>().Where(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&PrefabUtility.GetCorrespondingObjectFromOriginalSource(t.gameObject)==prefab).OrderBy(t=>t.position.z).First();
                    WinterTeamViews.Close(cam,chunks,name+"-"+phase,house.TransformPoint(new Vector3(6,6,-10)),house.TransformPoint(new Vector3(0,1.25f,0)),55);
                }
            }
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prior);Object.DestroyImmediate(root);}
        }
    }
}
