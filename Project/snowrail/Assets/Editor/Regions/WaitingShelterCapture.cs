using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class WaitingShelterCapture
    {
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台候车亭制作。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var rule=p.traces.rules.Single(r=>r.id=="rail-shelter");
            var selected=plan.traces.Where(t=>t.ruleId==rule.id&&t.variant==0).ToArray();
            string output="../../美术/地区远征-无人候车亭";Directory.CreateDirectory(output);
            string scene=EditorSceneManager.GetActiveScene().path;
            File.Copy(scene,output+"/scene-before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity");
            var camera=Camera.main;var pos=camera.transform.position;var rot=camera.transform.rotation;
            float size=camera.orthographicSize,aspect=camera.aspect;bool ortho=camera.orthographic;int mask=camera.cullingMask;
            var sample=selected.First(t=>world.initialRegions.Any(r=>r.index==t.regionIndex));
            camera.cullingMask&=~(1<<31);Close(sample);RegionSceneCapture.Capture(camera,output+"/01-before.png");
            Directory.CreateDirectory(WaitingShelterArt.Folder);AssetDatabase.Refresh();
            rule.variants[0]=WaitingShelterArt.Make(p,rule);EditorUtility.SetDirty(rule);p.Validate();
            int changed=0;
            foreach(var trace in selected){
                var initial=world.initialRegions.FirstOrDefault(r=>r.index==trace.regionIndex);if(initial==null)continue;
                string name=trace.name+" ["+trace.id+"]";var previous=initial.visual.transform.Find(name);
                if(!previous)throw new InvalidDataException("保存场景缺少候车亭："+trace.id);
                var next=(GameObject)PrefabUtility.InstantiatePrefab(rule.variants[0],initial.visual.transform);
                next.name=name;next.transform.localPosition=trace.position;next.transform.localRotation=Quaternion.Euler(0,trace.yaw,0);
                Object.DestroyImmediate(previous.gameObject);changed++;
            }
            try{
                foreach(var trace in selected.Where(t=>world.initialRegions.Any(r=>r.index==t.regionIndex))){
                    Close(trace);RegionSceneCapture.Capture(camera,output+"/"+trace.id+"-close.png");
                    RegionSceneCapture.Frame(camera,trace.position,19);RegionSceneCapture.Capture(camera,output+"/"+trace.id+"-wide.png");
                }
            }finally{camera.transform.SetPositionAndRotation(pos,rot);camera.orthographicSize=size;camera.aspect=aspect;camera.orthographic=ortho;camera.cullingMask=mask;}
            AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("候车亭保存失败。");
            File.WriteAllText(output+"/result.txt",plan.worldId+"\nvariant0 total="+selected.Length+" initialUpdated="+changed+
                "\nAll trace identities, placements, footprints, scenarios and hooks retained; variant1 unchanged. No route intelligence, resident, reward or event added.\n"+string.Join("\n",selected.Select(t=>t.id+" region="+t.regionIndex)));
            Debug.Log("WAITING_SHELTER_SAVED total="+selected.Length+" initial="+changed);
            void Close(AtlasTrace trace){var focus=trace.position+Vector3.up*.8f;camera.orthographic=true;camera.orthographicSize=4.8f;camera.aspect=16f/9;
                camera.transform.position=focus+Quaternion.Euler(0,trace.yaw,0)*new Vector3(7,7,-10);camera.transform.LookAt(focus);}
        }
    }
}
