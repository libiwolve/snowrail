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
    public static class LoggingWorkCapture
    {
        public static void Run()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.OpenScene(File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();string facts=world.document.text;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(facts);var rule=world.profile.traces.rules.Single(r=>r.id=="logging-sled");
            var hits=plan.traces.Where(t=>t.ruleId==rule.id).ToArray();
            var selected=hits.First(t=>t.variant==1&&world.initialRegions.Any(r=>r.index==t.regionIndex));
            string output="../../美术/地区远征-林缘锯木点/"+plan.worldId;Directory.CreateDirectory(output);
            string backup=output+"/before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(backup);
            foreach(string path in Directory.GetFiles(RoadsideWorkArt.Folder,"logging-sled-1*"))File.Copy(path,backup+"/"+Path.GetFileName(path));
            var cam=Camera.main;var pos=cam.transform.position;var rot=cam.transform.rotation;
            float size=cam.orthographicSize,aspect=cam.aspect;bool ortho=cam.orthographic;int mask=cam.cullingMask;
            string source=AssetDatabase.GetAssetPath(rule.variants[1]);string guid=AssetDatabase.AssetPathToGUID(source);
            try{
                cam.cullingMask&=~(1<<31);Close(selected);RegionSceneCapture.Capture(cam,output+"/01-之前.png");
                var refreshed=RoadsideWorkArt.Make(world.profile,rule,1,true);
                if(refreshed!=rule.variants[1]||AssetDatabase.AssetPathToGUID(source)!=guid)throw new InvalidDataException("锯木点源身份改变。");
                AssetDatabase.SaveAssets();
                RegionSceneCapture.Capture(cam,output+"/02-空橇与长锯.png");
                var loaded=hits.First(t=>t.variant==0&&world.initialRegions.Any(r=>r.index==t.regionIndex));
                Close(loaded);RegionSceneCapture.Capture(cam,output+"/03-保留的运材橇.png");
                RegionSceneCapture.Frame(cam,selected.position,23);RegionSceneCapture.Capture(cam,output+"/04-林缘沙盘.png");
            }finally{cam.transform.SetPositionAndRotation(pos,rot);cam.orthographic=ortho;cam.orthographicSize=size;cam.aspect=aspect;cam.cullingMask=mask;}
            if(world.document.text!=facts)throw new InvalidDataException("纯外观修改不应改变世界事实。");
            File.WriteAllText(output+"/result.txt",plan.worldId+"\nlogging-work-v2; changed variant=1; total="+hits.Length+" affected="+hits.Count(t=>t.variant==1)+
                " initial="+hits.Count(t=>t.variant==1&&world.initialRegions.Any(r=>r.index==t.regionIndex))+"\nphoto="+selected.id+" region="+selected.regionIndex+
                "\nOriginal source identities retained; vertices within original radius. Facts unchanged. Source mesh references update existing instances; no local scene transform changes. Camera restored. No full regeneration or journey/performance test.\n");
            Debug.Log("LOGGING_WORK_SAVED "+plan.worldId);
            void Close(AtlasTrace t){var focus=t.position+Vector3.up*.6f;cam.orthographic=true;cam.orthographicSize=4.3f;cam.aspect=16f/9;
                cam.transform.position=focus+Quaternion.Euler(0,t.yaw,0)*new Vector3(-7,7,-10);cam.transform.LookAt(focus);}
        }
    }
}
