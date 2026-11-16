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
    public static class CoalYardRefreshCapture
    {
        public static void Run()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string scene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();
            EditorSceneManager.OpenScene(scene);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();
            string facts=world.document.text;var plan=JsonUtility.FromJson<RegionAtlasPlan>(facts);
            var trace=plan.traces.Single(t=>t.ruleId=="coal-town-yard");
            var rule=world.profile.traces.rules.Single(r=>r.id==trace.ruleId);
            var region=world.initialRegions.Single(r=>r.index==trace.regionIndex);
            string label=trace.name+" ["+trace.id+"]";
            var previous=region.visual.transform.Find(label);
            if(!previous)throw new InvalidDataException("当前采装场模型缺失。");
            string output="../../美术/地区远征-煤仓与矿车/"+plan.worldId;
            string backup=output+"/before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(backup);
            File.Copy(scene,backup+"/Expedition.unity");
            foreach(string path in Directory.GetFiles(MajorMineArt.Folder))
                if(path.EndsWith(".asset")||path.EndsWith(".prefab")||path.EndsWith(".mat"))File.Copy(path,backup+"/"+Path.GetFileName(path));
            var prefab=rule.variants[trace.variant];string prefabPath=AssetDatabase.GetAssetPath(prefab),guid=AssetDatabase.AssetPathToGUID(prefabPath);
            var before=SettlementArtAssets.Bounds(prefab);
            var cam=Camera.main;var pos=cam.transform.position;var rot=cam.transform.rotation;
            float size=cam.orthographicSize,aspect=cam.aspect;bool ortho=cam.orthographic;int mask=cam.cullingMask;
            try{
                cam.cullingMask&=~(1<<31);Close();RegionSceneCapture.Capture(cam,output+"/01-采装场之前.png");
                MajorMineArt.RefreshCoalYard(world.profile);
                prefab=AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);var after=SettlementArtAssets.Bounds(prefab);
                if(AssetDatabase.AssetPathToGUID(prefabPath)!=guid)throw new InvalidDataException("采装场源身份改变。");
                if(Mathf.Abs(before.min.x-after.min.x)>.001f||Mathf.Abs(before.max.x-after.max.x)>.001f||
                   Mathf.Abs(before.min.z-after.min.z)>.001f||Mathf.Abs(before.max.z-after.max.z)>.001f)
                    throw new InvalidDataException("采装场平面范围改变。");
                foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>())
                    if(filter.sharedMesh.vertices.Any(v=>new Vector2(v.x,v.z).magnitude>rule.radius||v.y<-.1f))
                        throw new InvalidDataException("采装场越出原占地。");
                if(prefab.GetComponentsInChildren<MeshRenderer>().Any(r=>!r.sharedMaterial||!r.sharedMaterial.shader))
                    throw new InvalidDataException("采装场材质缺失。");
                var next=(GameObject)PrefabUtility.InstantiatePrefab(prefab,previous.parent);next.name=label;
                next.transform.localPosition=previous.localPosition;next.transform.localRotation=previous.localRotation;next.transform.localScale=previous.localScale;
                Object.DestroyImmediate(previous.gameObject);
                Close();RegionSceneCapture.Capture(cam,output+"/02-采装场现在.png");
                var focus=trace.position+Quaternion.Euler(0,trace.yaw,0)*new Vector3(-1.8f,.8f,-1.5f);
                cam.orthographicSize=2.2f;cam.transform.position=focus+Quaternion.Euler(0,trace.yaw,0)*new Vector3(4,3,-6);cam.transform.LookAt(focus);
                RegionSceneCapture.Capture(cam,output+"/03-矿车轮轴.png");
                RegionSceneCapture.Frame(cam,trace.position,23);RegionSceneCapture.Capture(cam,output+"/04-采装场与支线.png");
            }finally{
                cam.transform.SetPositionAndRotation(pos,rot);cam.orthographic=ortho;cam.orthographicSize=size;cam.aspect=aspect;cam.cullingMask=mask;
            }
            if(world.document.text!=facts)throw new InvalidDataException("外观更新改变了地图事实。");
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("采装场保存失败。");
            File.WriteAllText(output+"/result.txt",plan.worldId+"\ncoal-yard-v2; "+trace.id+"; region="+trace.regionIndex+"\nSource GUID, XZ bounds and saved facts unchanged; radius="+rule.radius+". Existing instance replaced with refreshed source prefab; camera restored. No regeneration, ride or performance test.\n");
            Debug.Log("COAL_YARD_SAVED "+plan.worldId);
            void Close(){var focus=trace.position+Vector3.up;cam.orthographic=true;cam.orthographicSize=6.2f;cam.aspect=16f/9;
                cam.transform.position=focus+Quaternion.Euler(0,trace.yaw,0)*new Vector3(8,9,-13);cam.transform.LookAt(focus);}
        }
    }
}
