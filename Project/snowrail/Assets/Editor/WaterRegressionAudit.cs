using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Snowrail.Map.PCG;
public static class WaterRegressionAudit {
 const string Folder="E:/Desktop/my-project/snowrail/美术/沙盘轻量交付-v01/";
 public static void Run(){
 var scene=EditorSceneManager.OpenScene("Assets/Scenes/WaterBaseline.unity");
 var root=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Single(t=>t.name=="[PCG]");
 var lines=new System.Collections.Generic.List<string>();
 Collect(lines,"BEFORE",root); Capture("water-before"); root.gameObject.SetActive(false);
 var recipe=AssetDatabase.LoadAssetAtPath<PcgSceneRecipe>("Assets/Settings/PcgSettings/SandboxSceneRecipe.asset");
 var settings=UnityEngine.Object.Instantiate(recipe.settings); settings.climate=UnityEngine.Object.Instantiate(settings.climate);
 Snowrail.ArtTools.PcgWaterValidation.Verify(); foreach(var mode in new[]{"fixed"}){
 settings.climate.applyOnLoad=mode!="json-ice";settings.climate.valleyTemp=0;
 var data=MapDataLoader.LoadFromStreamingAssets();
 var generated=new PcgMapGenerator().Generate(data,settings,recipe.terrainMaterials,recipe.waterMaterials,true);generated.transform.position=root.position;
 Collect(lines,mode,generated.transform); Capture("water-"+mode);
 generated.GetComponent<PcgGeneratedContent>().Release(); UnityEngine.Object.DestroyImmediate(generated);
 }
 File.WriteAllLines(Folder+"water-fixed.txt",lines); Debug.Log("WATER_FIXED_COMPLETE");
 }
 static void Collect(System.Collections.Generic.List<string> lines,string mode,Transform root){
 foreach(var layer in new[]{"[PCG水面]","[PCG湖泊]"})foreach(var f in root.Find(layer).GetComponentsInChildren<MeshFilter>()) lines.Add(mode+" "+f.name+" vertices="+f.sharedMesh.vertexCount+" bounds="+f.sharedMesh.bounds);
 }
 static void Capture(string name){
 var go=new GameObject("AuditCamera"); var c=go.AddComponent<Camera>();c.transform.position=new Vector3(0,500,-220);c.transform.LookAt(new Vector3(0,15,0));c.orthographic=true;c.orthographicSize=190;c.nearClipPlane=.1f;c.farClipPlane=1500;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=Color.gray;
 var rt=RenderTexture.GetTemporary(1600,1000,24);var active=RenderTexture.active;try{c.targetTexture=rt;c.Render();RenderTexture.active=rt;var tex=new Texture2D(1600,1000,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1600,1000),0,0);tex.Apply();File.WriteAllBytes(Folder+name+".png",tex.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tex);}finally{c.targetTexture=null;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(go);}
 }
}

