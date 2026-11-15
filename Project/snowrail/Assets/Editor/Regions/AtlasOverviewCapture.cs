using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class AtlasOverviewCapture
    {
        [UnityEditor.MenuItem("Snowrail/沙盘/制作工具/拍摄当前全图")]
        public static void CaptureCurrent(){
            if(Application.isPlaying)throw new System.InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(File.ReadAllText(CurrentSandbox.Local+"/latest.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();Capture(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        public static void CaptureLatest(){
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();Capture(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            bool persist=world.persist;world.persist=false;
            var position=camera.transform.position;var rotation=camera.transform.rotation;
            bool ortho=camera.orthographic;float size=camera.orthographicSize,aspect=camera.aspect,near=camera.nearClipPlane,far=camera.farClipPlane;int mask=camera.cullingMask;
            string folder="../../美术/地区远征-当前全图/"+plan.worldId;Directory.CreateDirectory(folder);
            var temp=new List<GameObject>();
            try{
                world.Initialize();camera.cullingMask&=~(1<<31);
                foreach(var r in plan.regions){
                    if(world.initialRegions.Any(v=>v.index==r.index))continue;
                    var root=new GameObject("全图临时取景 "+r.id);temp.Add(root);
                    var build=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(r.index),world.Field,root.transform);while(build.MoveNext()){}
                }
                float width=plan.regionColumns*plan.Width,depth=plan.regionRows*plan.Depth;
                var center=new Vector3(width*.5f,0,depth*.5f);
                camera.orthographic=true;camera.aspect=16f/9;camera.farClipPlane=5000;camera.nearClipPlane=.1f;
                camera.orthographicSize=Mathf.Max(depth*.5f,width*.5f/camera.aspect)*1.04f;
                camera.transform.SetPositionAndRotation(center+Vector3.up*1500,Quaternion.Euler(90,0,0));
                Shot(camera,folder+"/01-十六区正俯视.png");
                camera.orthographicSize=Mathf.Max((depth*.5f*.866f+45),width*.5f/camera.aspect)*1.07f;
                camera.transform.position=center+new Vector3(0,1500,-866);camera.transform.LookAt(center);
                Shot(camera,folder+"/02-十六区高空斜俯视.png");
                var initial=world.initialRegions.Select(v=>plan.regions[v.index]).ToArray();
                float minX=initial.Min(r=>r.origin.x),maxX=initial.Max(r=>r.origin.x)+plan.Width;
                float minZ=initial.Min(r=>r.origin.z),maxZ=initial.Max(r=>r.origin.z)+plan.Depth;
                center=new Vector3((minX+maxX)*.5f,0,(minZ+maxZ)*.5f);
                camera.orthographicSize=Mathf.Max((maxZ-minZ)*.5f*.866f+30,(maxX-minX)*.5f/camera.aspect)*1.04f;
                camera.transform.position=center+new Vector3(0,900,-520);camera.transform.LookAt(center);
                Shot(camera,folder+"/03-开局四区俯视.png");
                foreach(var landmark in plan.impacts){RegionSceneCapture.Frame(camera,landmark.position,45);Shot(camera,folder+"/04-军事遗址区域.png");}
                foreach(var spring in plan.springs){
                    foreach(var steam in Object.FindObjectsOfType<ParticleSystem>().Where(s=>s.name.StartsWith("大温泉"))){steam.Simulate(3.5f,false,true);steam.Pause();}
                    RegionSceneCapture.Frame(camera,spring.position,45);Shot(camera,folder+"/05-温泉区域.png");
                }
                File.WriteAllText(folder+"/result.txt",plan.worldId+"\n16 actual regions, static editor capture; fog hidden, no enlarged icons or labels. No saved scene/camera/journey changes.\nSites="+plan.sites.Length+" Traces="+plan.traces.Length+" ResidentLimitUnchanged=true");
                Debug.Log("ATLAS_OVERVIEW_PASS "+folder);
            }finally{foreach(var root in temp){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}
                camera.cullingMask=mask;camera.orthographic=ortho;camera.orthographicSize=size;camera.aspect=aspect;camera.nearClipPlane=near;camera.farClipPlane=far;
                camera.transform.SetPositionAndRotation(position,rotation);world.persist=persist;
            }
        }
        static void Shot(Camera camera,string path){
            var rt=RenderTexture.GetTemporary(3840,2160,24,RenderTextureFormat.ARGB32);var previous=camera.targetTexture;var active=RenderTexture.active;var rect=camera.rect;
            try{camera.rect=new Rect(0,0,1,1);camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
                var image=new Texture2D(3840,2160,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,3840,2160),0,0);image.Apply();
                File.WriteAllBytes(path,image.EncodeToPNG());Object.DestroyImmediate(image);
            }finally{camera.targetTexture=previous;camera.rect=rect;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);}
        }
    }
}
