using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Replaceable wall details on existing service prefabs; no changes to their footprint.
    internal static class WinterUtilityExterior
    {
        const string Folder="Assets/Art/WinterCityVariedV03/Modules/";
        const string Marker="配套房外墙细节";
        [MenuItem("Snowrail/聚落/补齐配套房外墙")]
        static void Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在已保存的正常长途沙盘中操作。");
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-12/farm-services");Directory.CreateDirectory(output);
            var roots=new List<(GameObject root,string path)>();var notes=new List<string>();
            try{
                Photos(output,"before");
                foreach(string name in new[]{"集中供热厂","维修与生产库","独立发电房"}){
                    string path=Folder+name+".prefab";
                    if(!File.Exists(output+"/"+name+"-before.prefab"))File.Copy(path,output+"/"+name+"-before.prefab");
                    var root=PrefabUtility.LoadPrefabContents(path);roots.Add((root,path));
                    if(root.transform.Find(Marker))throw new InvalidOperationException("已有外墙细节，请直接编辑预制体："+name);
                    var before=SettlementCompositionBaker.BoundsOf(root);
                    Dress(root,name=="集中供热厂",name=="独立发电房");
                    var after=SettlementCompositionBaker.BoundsOf(root);
                    if(after.min.x<before.min.x-.002f||after.min.y<before.min.y-.002f||after.min.z<before.min.z-.002f||
                       after.max.x>before.max.x+.002f||after.max.y>before.max.y+.002f||after.max.z>before.max.z+.002f)
                        throw new InvalidDataException("外饰超出原尺寸："+name);
                    notes.Add(name+": original bounds "+before+"; updated "+after);
                }
                foreach(var item in roots)if(!PrefabUtility.SaveAsPrefabAsset(item.root,item.path))throw new IOException("预制体保存失败："+item.path);
                AssetDatabase.SaveAssets();File.WriteAllLines(output+"/applied.txt",notes);
            }finally{foreach(var item in roots)PrefabUtility.UnloadPrefabContents(item.root);}
            Photos(output,"after");
        }
        static void Dress(GameObject root,bool boiler,bool power)
        {
            Material Mat(string name){var m=AssetDatabase.LoadAssetAtPath<Material>(Folder+name+".mat");if(!m)throw new FileNotFoundException(name);return m;}
            var iron=Mat("暗铁");var edge=Mat("旧混凝土");var glass=Mat("保温窗暖色");
            var wall=root.transform.Find("封闭外墙");if(!wall)throw new InvalidDataException("缺少原建筑外墙。");
            var dimensions=wall.localScale;float w=dimensions.x,d=dimensions.z,h=dimensions.y;
            var group=new GameObject(Marker).transform;group.SetParent(root.transform,false);
            void Box(string name,Vector3 point,Vector3 size,Material mat){
                var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(group,false);go.transform.localPosition=point;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=mat;
            }
            // Narrow additions remain under the existing snow-roof overhang.
            foreach(int sign in new[]{-1,1}){
                float z=sign*(d*.5f+.025f);
                foreach(float x in new[]{-w*.39f,w*.39f}){
                    Box("墙面保温压条",new Vector3(x,h*.5f,z),new Vector3(.11f,h-.12f,.055f),edge);
                    Box("高窗暗框",new Vector3(x,h*.77f,sign*(d*.5f+.06f)),new Vector3(w*.14f,.55f,.05f),iron);
                    Box("高窗玻璃",new Vector3(x,h*.77f,sign*(d*.5f+.09f)),new Vector3(w*.115f,.38f,.025f),glass);
                    Box("高窗中梃",new Vector3(x,h*.77f,sign*(d*.5f+.106f)),new Vector3(.045f,.40f,.015f),iron);
                }
                Box("背墙下沿",new Vector3(0,.35f,z),new Vector3(w,.20f,.055f),edge);
                if(sign==1){
                    Box("背面检修盖",new Vector3(w*.12f,h*.47f,z+.025f),new Vector3(1.25f,1.1f,.055f),iron);
                    foreach(float y in new[]{h*.47f-.27f,h*.47f+.27f})Box("检修盖横筋",new Vector3(w*.12f,y,z+.065f),new Vector3(1.16f,.045f,.025f),edge);
                }
            }
            foreach(int sign in new[]{-1,1}){
                float x=sign*(w*.5f+.025f);
                foreach(float z in new[]{-d*.39f,d*.39f})Box("侧墙护角",new Vector3(x,h*.5f,z),new Vector3(.055f,h-.12f,.13f),edge);
                // Existing boiler/power grilles occupy one side; keep them visible.
                if((boiler&&sign==-1)||(power&&sign==1))continue;
                for(int i=0;i<3;i++){
                    float z=(i-1)*d*.25f;
                    Box("侧面高窗框",new Vector3(x,h*.74f,z),new Vector3(.07f,.64f,d*.15f),iron);
                    Box("侧面高窗",new Vector3(x+sign*.047f,h*.74f,z),new Vector3(.025f,.45f,d*.12f),glass);
                }
                Box("侧墙下沿",new Vector3(x,.35f,0),new Vector3(.06f,.20f,d),edge);
            }
        }
        static void Photos(string output,string phase)
        {
            var boot=Object.FindObjectOfType<PcgWorldBootstrap>();var app=boot.places.bindings.Single(b=>b.placeId.Contains("farm")).appearance;
            var site=Object.FindObjectsOfType<Transform>().Single(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==app.prefab);
            var chunks=Object.FindObjectsOfType<MapStreamChunk>();var go=new GameObject("临时农区配套取景"){hideFlags=HideFlags.HideAndDontSave};
            string prior=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            try{
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
                foreach(string name in new[]{"repair/0","power/0","grain/1"}){
                    var part=site.GetComponentsInChildren<Transform>().Single(t=>t.name==name);
                    var target=part.TransformPoint(new Vector3(0,1.7f,0));
                    WinterTeamViews.Close(cam,chunks,name.Split('/')[0]+"-"+phase,target+part.TransformDirection(new Vector3(10,7,12)),target,52);
                }
                var at=site.position;
                WinterTeamViews.Close(cam,chunks,"farm-"+phase,at+new Vector3(48,38,-50),at,58);
            }finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prior);Object.DestroyImmediate(go);}
        }
    }
}
