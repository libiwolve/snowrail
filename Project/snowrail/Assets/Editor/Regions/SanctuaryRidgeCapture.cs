using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class SanctuaryRidgeCapture
    {
        public static void Run()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string originalScene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();EditorSceneManager.OpenScene(originalScene);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var profile=world.profile;
            var prior=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var site=plan.sanctuaries.Single();
            if(world.initialRegions.Any(r=>r.index==site.regionIndex))throw new InvalidOperationException("此局部迁移仅适用于未烘焙的后续地区。");
            var trial=Object.Instantiate(profile);trial.sanctuary=Object.Instantiate(profile.sanctuary);trial.sanctuary.ridgeStagger=1;
            string output="../../美术/地区远征-错落围山/"+prior.worldId;Directory.CreateDirectory(output);
            File.Copy(AssetDatabase.GetAssetPath(profile.sanctuary),output+"/before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".asset");
            var cam=Camera.main;var pos=cam.transform.position;var rot=cam.transform.rotation;
            float size=cam.orthographicSize,aspect=cam.aspect;bool ortho=cam.orthographic;int mask=cam.cullingMask;
            int changed;
            try{
                cam.cullingMask&=~(1<<31);Photos(prior,profile,"之前");
                AtlasSanctuaryRidge.Refit(plan,trial,site);changed=Check(prior,plan,trial);
                Photos(plan,trial,"现在");
            }finally{
                cam.transform.SetPositionAndRotation(pos,rot);cam.orthographic=ortho;cam.orthographicSize=size;cam.aspect=aspect;cam.cullingMask=mask;
                Object.DestroyImmediate(trial.sanctuary);Object.DestroyImmediate(trial);
            }
            // Save a new fact identity while reusing all unchanged initial visuals and the user's camera/train objects.
            string inputs=JsonUtility.ToJson(plan)+"sanctuary-ridge-v1";
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(inputs))).Replace("-","").Substring(0,12);
            string folder=WatershedBaseline.Local+"/RidgeStudy/"+plan.worldId;Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            string atlas=folder+"/Atlas.json";File.WriteAllText(atlas,JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(atlas);world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(atlas);
            foreach(var entry in world.initialRegions){
                var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);data.worldId=plan.worldId;
                string path=folder+"/"+data.regionId+".json";File.WriteAllText(path,JsonUtility.ToJson(data));AssetDatabase.ImportAsset(path);entry.document=AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            }
            profile.sanctuary.ridgeStagger=1;EditorUtility.SetDirty(profile.sanctuary);AssetDatabase.SaveAssets();
            string scene=folder+"/Expedition.unity";
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("新山脊场景保存失败。");
            // Read the persisted new facts through the same public bundle used by exploration consumers.
            world.persist=false;world.Initialize();
            if(!AtlasExplorationBundle.TryCapture(world,site.position,18,Vector2.zero,Vector2.up,1,"staggered-ridge",0,out var bundle,out var error))throw new InvalidDataException(error);
            File.WriteAllText(output+"/exploration.json",bundle.ToJson(true));
            File.WriteAllText(WatershedBaseline.Local+"/latest.txt",scene);
            File.WriteAllText(output+"/result.txt",plan.worldId+"\nbaseline="+prior.worldId+"\nchangedHeights="+changed+" region="+site.regionIndex+
                "\nFarm, road, entrance, water and heat identities retained; other plan facts unchanged. Open pass reaches exterior; blocking entrance isolates basin; sunlight preserved; earthwork within original limit. Exploration bundle reads new same-source heights. Initial region facts changed identity only; visuals, train and camera reused. No full generation, journey or performance test.\nscene="+scene);
            Debug.Log("SANCTUARY_RIDGE_SAVED "+plan.worldId+" changed="+changed);

            void Photos(RegionAtlasPlan data,RegionAtlasProfile p,string suffix){
                var field=new RegionAtlasField(data,p);var root=new GameObject("桃花源山形临时取景");
                try{var build=RegionAtlasVisuals.Build(data,p,field.Generate(site.regionIndex),field,root.transform);while(build.MoveNext()){}
                    RegionSceneCapture.Frame(cam,site.position,40);RegionSceneCapture.Capture(cam,output+"/山形-"+suffix+".png");
                    RegionSceneCapture.Frame(cam,site.position,22);RegionSceneCapture.Capture(cam,output+"/粮谷-"+suffix+".png");
                }finally{foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}
            }
        }
        static int Check(RegionAtlasPlan old,RegionAtlasPlan plan,RegionAtlasProfile p)
        {
            var a=old.sanctuaries.Single();var b=plan.sanctuaries.Single();
            var before=a.modifiedCells.Select((id,i)=>new{id,y=a.heights[i]}).ToDictionary(v=>v.id,v=>v.y);
            var after=b.modifiedCells.Select((id,i)=>new{id,y=b.heights[i]}).ToDictionary(v=>v.id,v=>v.y);
            foreach(int id in b.roadCells.Concat(b.interiorCells))if(before[id]!=after[id])throw new InvalidDataException("粮谷或道路高度改变。");
            var check=JsonUtility.FromJson<AtlasSanctuary>(JsonUtility.ToJson(a));check.heights=b.heights;check.modifiedCells=b.modifiedCells;check.maximumEarthwork=b.maximumEarthwork;
            if(JsonUtility.ToJson(check)!=JsonUtility.ToJson(b))throw new InvalidDataException("山脊改变了粮谷其他事实。");
            var copy=JsonUtility.FromJson<RegionAtlasPlan>(JsonUtility.ToJson(old));copy.sanctuaries=plan.sanctuaries;
            if(JsonUtility.ToJson(copy)!=JsonUtility.ToJson(plan))throw new InvalidDataException("山脊改变了其他地图事实。");
            int width=plan.regionColumns*plan.cellColumns;
            IEnumerable<int> Neighbours(int id){int row=id/width,col=id%width,o=(row&1)-1;
                return new[]{id-1,id+1,(row-1)*width+col+o,(row-1)*width+col+o+1,(row+1)*width+col+o,(row+1)*width+col+o+1};}
            HashSet<int> Reach(bool closed){var seen=new HashSet<int>{b.centerCell};var q=new Queue<int>();q.Enqueue(b.centerCell);
                while(q.Count>0){int id=q.Dequeue();foreach(int n in Neighbours(id))
                    if((!closed||n!=b.entranceCell)&&after.ContainsKey(n)&&Mathf.Abs(after[id]-after[n])<=1.5f&&seen.Add(n))q.Enqueue(n);}return seen;}
            var boundary=after.Keys.Where(id=>Neighbours(id).Any(n=>!after.ContainsKey(n))).ToHashSet();
            if(!Reach(false).Overlaps(boundary)||Reach(true).Overlaps(boundary))throw new InvalidDataException("窄口不通或产生第二条出谷路。");
            var field=new RegionAtlasField(plan,p);
            for(float t=2;t<90;t+=2){var ray=b.position+Vector3.up*.6f+b.sunlightDirection*t;if(field.HeightAt(ray)>ray.y)throw new InvalidDataException("山脊遮挡日照。");}
            return after.Count(v=>!before.ContainsKey(v.Key)||Mathf.Abs(before[v.Key]-v.Value)>.001f);
        }
    }
}
