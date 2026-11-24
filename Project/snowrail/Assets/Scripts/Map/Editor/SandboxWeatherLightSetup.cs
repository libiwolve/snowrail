using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Interior;

namespace Snowrail.ArtTools.Regions {
 public static class SandboxWeatherLightSetup {
  [MenuItem("Snowrail/沙盘/交接/同步Intro天气球照明")]
  public static void Sync(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出 Play。");
   const string scenePath="Assets/Scenes/intro-cabin.unity",prefabPath="Assets/Resources/Sandbox/WeatherInstrument.prefab";
   var scene=SceneManager.GetSceneByPath(scenePath);bool existed=scene.IsValid(),opened=!existed||!scene.isLoaded;
   if(opened)scene=EditorSceneManager.OpenScene(scenePath,OpenSceneMode.Additive);
   GameObject root=null;
   try{
    var source=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<WeatherBallDriver>(true)).Single();
    using(var input=new SerializedObject(source)){
     var original=input.FindProperty("_glowLight").objectReferenceValue as Light;if(!original)throw new InvalidOperationException("Intro天气球没有绑定照明。");
     root=PrefabUtility.LoadPrefabContents(prefabPath);var target=root.GetComponent<WeatherBallDriver>();
     using(var output=new SerializedObject(target)){
      var field=output.FindProperty("_glowLight");var light=field.objectReferenceValue as Light;
      if(!light){var go=new GameObject("Weather glow · Intro");var path=AnimationUtility.CalculateTransformPath(original.transform.parent,source.transform);var parent=string.IsNullOrEmpty(path)?root.transform:root.transform.Find(path);if(!parent)throw new InvalidOperationException("天气球灯的模型父节点不匹配。");go.transform.SetParent(parent,false);light=go.AddComponent<Light>();}
      EditorUtility.CopySerialized(original,light);light.transform.localPosition=original.transform.localPosition;light.transform.localRotation=original.transform.localRotation;light.transform.localScale=original.transform.localScale;
      field.objectReferenceValue=light;output.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.SaveAsPrefabAsset(root,prefabPath);
     }
    }
   }finally{if(root)PrefabUtility.UnloadPrefabContents(root);if(opened)EditorSceneManager.CloseScene(scene,!existed);}
  }
 }
}
