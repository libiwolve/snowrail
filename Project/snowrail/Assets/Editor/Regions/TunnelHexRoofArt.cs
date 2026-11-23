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
    public static class TunnelHexRoofArt
    {
        const string Output="../../美术/地区远征-六边山口";
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台制作。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var before=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            string previous=EditorSceneManager.GetActiveScene().path;
            var tunnel=plan.tunnels.Single();Directory.CreateDirectory(Output);
            Capture(tunnel,"before");
            AtlasTunnelRoof.RestoreHexEdges(tunnel,plan.hexRadius);
            if(tunnel.caps.Any(c=>c.outline.Length<3))throw new InvalidDataException("洞顶出现空轮廓。");
            var check=JsonUtility.FromJson<RegionAtlasPlan>(JsonUtility.ToJson(plan));
            for(int i=0;i<tunnel.caps.Length;i++)check.tunnels[0].caps[i].outline=before.tunnels[0].caps[i].outline;
            if(JsonUtility.ToJson(check)!=JsonUtility.ToJson(before))throw new InvalidDataException("改动超出洞顶轮廓。");
            using(var sha=System.Security.Cryptography.SHA256.Create())
                plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(plan)+"hex-roof-v1"))).Replace("-","").Substring(0,12);
            string folder=CurrentSandbox.Local+"/"+plan.worldId;
            if(Directory.Exists(folder))throw new IOException("本轮保存目录已存在，不覆盖。");
            Directory.CreateDirectory(folder+"/Meshes");AssetDatabase.Refresh();
            string atlas=folder+"/Atlas.json";File.WriteAllText(atlas,JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(atlas);
            world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(atlas);
            foreach(var entry in world.initialRegions){
                var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);data.worldId=plan.worldId;
                string path=folder+"/"+data.regionId+".json";File.WriteAllText(path,JsonUtility.ToJson(data));AssetDatabase.ImportAsset(path);
                entry.document=AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            }
            var region=world.initialRegions.Single(r=>r.index==tunnel.regionIndex);
            var old=region.visual.transform.Find("山口铁路隧道 ["+tunnel.id+"]");
            if(!old)throw new InvalidDataException("没有原隧道表现。");
            foreach(var owner in old.GetComponentsInChildren<AtlasGeneratedMeshOwner>())owner.transient=false;
            Object.DestroyImmediate(old.gameObject);
            AtlasTunnelView.Build(plan,world.profile,region.index,region.visual.transform);
            var current=region.visual.transform.Find("山口铁路隧道 ["+tunnel.id+"]");int number=0;
            foreach(var owner in current.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                AssetDatabase.CreateAsset(owner.GetComponent<MeshFilter>().sharedMesh,folder+"/Meshes/tunnel-"+number+++".asset");owner.transient=false;
            }
            AssetDatabase.SaveAssets();
            string scene=folder+"/Expedition.unity";
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("六边洞顶保存失败。");
            Capture(tunnel,"after");
            File.WriteAllText(Output+"/candidate.txt",scene);
            File.WriteAllText(Output+"/result.txt",plan.worldId+"\nprevious="+previous+"\nOnly cap outlines and world identity changed. All cell identities/heights, railway, clearance and other facts preserved. Initial region meshes reused except tunnel. Daily entry not yet switched.\n");
            Debug.Log("TUNNEL_HEX_ROOF_SAVED "+plan.worldId);
        }
        static void Capture(AtlasRailTunnel tunnel,string tag){
            var camera=Camera.main;var position=camera.transform.position;var rotation=camera.transform.rotation;
            float size=camera.orthographicSize,aspect=camera.aspect;int mask=camera.cullingMask;
            try{
                camera.aspect=16f/9;camera.cullingMask&=~(1<<31);
                RegionSceneCapture.Frame(camera,(tunnel.start+tunnel.end)*.5f,22);
                RegionSceneCapture.Capture(camera,Output+"/"+tag+"-mountain.png");
                var dir=(tunnel.end-tunnel.start).normalized;var right=Vector3.Cross(Vector3.up,dir);
                camera.orthographicSize=7;camera.transform.position=tunnel.start-dir*12+right*8+Vector3.up*7;
                camera.transform.LookAt(tunnel.start+Vector3.up*.7f);RegionSceneCapture.Capture(camera,Output+"/"+tag+"-portal.png");
            }finally{
                camera.transform.SetPositionAndRotation(position,rotation);camera.orthographicSize=size;camera.aspect=aspect;camera.cullingMask=mask;
            }
        }
    }
}
