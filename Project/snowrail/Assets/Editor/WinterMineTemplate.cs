using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterMineTemplate
    {
        const string Art="Assets/Art/WinterMineTemplate",Local="Assets/LocalWinterMineTemplate";
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
        public static void Build()
        {
            try
            {
                if(Directory.Exists(Art)||Directory.Exists(Local))throw new IOException("矿洞模板已存在；保留已有美术修改。");
                Directory.CreateDirectory(Output);Directory.CreateDirectory(Art);Directory.CreateDirectory(Local);AssetDatabase.Refresh();
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var root=new GameObject("大矿洞外观模板_尚未接入权威地图");
                string[] names={"岩洞与支护","装矿架","废矿车"};
                var positions=new[]{Vector3.zero,new Vector3(8.7f,0,-1.7f),new Vector3(0,0,-4.4f)};
                for(int i=0;i<3;i++)
                {
                    string folder=Art+"/"+names[i];Directory.CreateDirectory(folder);AssetDatabase.Refresh();
                    var go=new GameObject(names[i]);var model=new WinterMineModels(go.transform,folder);
                    if(i==0)model.Portal();else if(i==1)model.Loading();else model.Cart();
                    var prefab=PrefabUtility.SaveAsPrefabAsset(go,folder+"/"+names[i]+".prefab");Object.DestroyImmediate(go);
                    var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root.transform);instance.transform.localPosition=positions[i];
                }
                var assembly=PrefabUtility.SaveAsPrefabAssetAndConnect(root,Art+"/MineExterior.prefab",InteractionMode.AutomatedAction);
                if(!assembly)throw new IOException("矿洞组合预制体保存失败。");
                var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));material.SetColor("_BaseColor",new Color(.82f,.87f,.89f));AssetDatabase.CreateAsset(material,Art+"/样板雪地.mat");
                var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);ground.name="样板地面_不是PCG地形";ground.transform.position=new Vector3(0,-.31f,0);ground.transform.localScale=new Vector3(180,.4f,150);ground.GetComponent<Renderer>().sharedMaterial=material;Object.DestroyImmediate(ground.GetComponent<Collider>());
                var sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.1f;sun.transform.rotation=Quaternion.Euler(35,-35,0);
                RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.72f,.78f);
                var cam=new GameObject("Main Camera").AddComponent<Camera>();cam.tag="MainCamera";cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.67f,.75f,.80f);cam.farClipPlane=500;cam.nearClipPlane=.04f;
                cam.transform.SetPositionAndRotation(new Vector3(-17,11,-24),Quaternion.LookRotation(new Vector3(3,2,0)-new Vector3(-17,11,-24)));cam.fieldOfView=49;
                AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(scene,Local+"/MineExteriorReview.unity"))throw new IOException("模板场景未保存。");
                EditorSceneManager.OpenScene(Local+"/MineExteriorReview.unity");
                var saved=Object.FindObjectsOfType<Transform>().Single(t=>t.name=="大矿洞外观模板_尚未接入权威地图");
                if(PrefabUtility.GetCorrespondingObjectFromSource(saved.gameObject)!=assembly||saved.childCount!=3)throw new Exception("模板重开引用失败。");
                cam=Camera.main;WinterTeamViews.Save(cam,"mine-exterior",1600,900);
                cam.transform.SetPositionAndRotation(new Vector3(-5,3.7f,-10),Quaternion.LookRotation(new Vector3(0,1.7f,1)-new Vector3(-5,3.7f,-10)));cam.fieldOfView=57;WinterTeamViews.Save(cam,"mine-mouth",1600,900);
                cam.transform.SetPositionAndRotation(new Vector3(17,8,-13),Quaternion.LookRotation(new Vector3(8.7f,2,-1.7f)-new Vector3(17,8,-13)));cam.fieldOfView=49;WinterTeamViews.Save(cam,"mine-loading",1600,900);
                var bounds=PcgLandmarkPlacement.PrefabBounds(assembly);
                File.WriteAllText(Path.Combine(Output,"saved.txt"),"Three modular source prefabs and MineExterior assembly, persisted and reopened in Unity. Bounds="+bounds+". Local +Z points into hillside; origin at portal floor, approach anchor at (0,0,-8). Decorative mine rails are not train routes. No authoritative site assigned, no terrain excavation, no exploration gameplay, no map scene modified.");
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        [MenuItem("Snowrail/地标/打开大矿洞外观模板")]
        public static void Open()
        {
            if(Application.isPlaying||!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string path=Local+"/MineExteriorReview.unity";
            if(!File.Exists(path))throw new FileNotFoundException("先生成矿洞模板场景。",path);
            EditorSceneManager.OpenScene(path);
        }
    }
}
