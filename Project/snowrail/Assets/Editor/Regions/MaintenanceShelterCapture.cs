using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class MaintenanceShelterCapture
    {
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            world.persist=false;world.Initialize();camera.cullingMask&=~(1<<31);
            string memory=JsonUtility.ToJson(world.Memory);
            var reports=plan.reports.Where(r=>!r.departureBoard&&!r.dispatchCabinet).ToArray();
            if(reports.Length==0)throw new InvalidDataException("没有实际养路记录亭");
            string folder="../../美术/地区远征-养路旧亭/"+plan.worldId;Directory.CreateDirectory(folder);
            foreach(var r in reports){
                GameObject preview=null;
                try{
                    var root=world.initialRegions.FirstOrDefault(b=>b.index==r.regionIndex)?.visual;
                    if(!root){
                        root=preview=new GameObject("记录亭临时取景");var build=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(r.regionIndex),world.Field,root.transform);while(build.MoveNext()){}
                    }
                    var model=root.transform.Find(r.ObjectName+" ["+r.id+"]").gameObject;
                    if(!model.GetComponentsInChildren<MeshFilter>().Any(m=>m.name=="遮檐下的记录"))throw new InvalidDataException("实际记录亭仍使用旧模型");
                    RegionSceneCapture.Frame(camera,r.position,16);RegionSceneCapture.Capture(camera,folder+"/"+r.id+"-沿线.png");
                    var focus=r.position+Vector3.up*1.1f;camera.orthographicSize=3;
                    camera.transform.position=focus+Quaternion.Euler(0,r.yaw,0)*new Vector3(3,2.5f,6);camera.transform.LookAt(focus);
                    RegionSceneCapture.Capture(camera,folder+"/"+r.id+"-近处.png");
                    if(r==reports[0]){
                        model.SetActive(false);var old=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(RegionAtlasScene.Art+"/RouteReports/MaintenanceRecord.prefab"));
                        try{old.transform.SetPositionAndRotation(r.position,Quaternion.Euler(0,r.yaw,0));RegionSceneCapture.Capture(camera,folder+"/之前.png");}
                        finally{Object.DestroyImmediate(old);model.SetActive(true);}
                    }
                    if(AtlasRouteIntel.Nearby(world,r.railPosition,true,false)?.id!=r.id)throw new InvalidDataException("原停车查阅距离未覆盖记录亭");
                    if(!RegionAtlasExploration.TryCapture(world,r.position,0,Vector2.zero,Vector2.up,1,"shelter-art",0,out var area,out string error)||!area.Area.Places.Any(p=>p.PlaceId==plan.worldId+"/"+r.id))throw new InvalidDataException("记录亭交接丢失："+error);
                }finally{
                    if(preview){foreach(var owner in preview.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                    }Object.DestroyImmediate(preview);}
                }
            }
            if(memory!=JsonUtility.ToJson(world.Memory))throw new InvalidDataException("查看外观不应授予路线情报");
            File.WriteAllText(folder+"/result.txt",plan.worldId+"\n"+string.Join("\n",reports.Select(r=>r.id+" region="+r.regionIndex+" radius="+world.profile.reports.footprintRadius))+
                "\nActual scene instances, original reading proximity and place identity retained; memory unchanged. Static photographs; no new clues, rewards, lights or journey simulation.");
            Debug.Log("MAINTENANCE_SHELTER_PASS "+folder);
        }
    }
}
