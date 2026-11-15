using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor.SceneManagement;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class SettlementExpansionCapture
    {
        public static void CaptureLatest(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionAtlasWorld>();Capture(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera,bool tradeOnly=false){
            world.persist=false;world.Initialize();camera.cullingMask&=~(1<<31);
            string folder="../../美术/地区远征-新增村镇与大矿场/"+plan.worldId+(tradeOnly?"/trade":"");Directory.CreateDirectory(folder);
            var sites=plan.sites.Where(s=>s.supplemental&&(!tradeOnly||!string.IsNullOrEmpty(s.fishTradeRole))).ToArray();var notes=new List<string>{plan.worldId,"added="+sites.Length};
            var roots=new Dictionary<int,GameObject>();
            try{foreach(var site in sites){
                foreach(var module in world.profile.Modules(site)){
                    var b=AtlasSettlementEdges.ModuleBounds(module);
                    float x=Mathf.Max(Mathf.Abs(b.min.x),Mathf.Abs(b.max.x)),z=Mathf.Max(Mathf.Abs(b.min.z),Mathf.Abs(b.max.z));
                    if(new Vector2(x,z).magnitude>site.radius||b.min.y<-.1f)throw new InvalidDataException("新增聚落模型越出统一占地："+site.id);
                }
                if(!RegionAtlasExploration.TryCapture(world,site.position,9,Vector2.zero,Vector2.up,1,"additional-sites",0,out var context,out string error)||
                    !context.Area.Places.Any(p=>p.PlaceId==plan.worldId+"/"+site.id))throw new InvalidDataException("新增聚落探险身份缺失："+error);
                if(tradeOnly&&(site.fishHaulCells==null||site.fishHaulCells.Length<2||
                    !context.Area.Places.Any(p=>p.PlaceId==plan.worldId+"/"+site.id&&p.DesignStatus==site.fishTradeRole+"InventoryUnknown")))
                    throw new InvalidDataException("鱼货集散地点的短驳地格或探险状态不一致："+site.id);
                File.WriteAllText(folder+"/"+site.id+"-site.json",JsonUtility.ToJson(site,true));
                foreach(var region in plan.regions){
                    if(roots.ContainsKey(region.index)||world.initialRegions.Any(b=>b.index==region.index)||site.position.x+55<region.origin.x||site.position.x-55>region.origin.x+plan.Width||
                        site.position.z+55<region.origin.z||site.position.z-55>region.origin.z+plan.Depth)continue;
                    var root=new GameObject("新增聚落临时取景 "+region.id);roots.Add(region.index,root);
                    var build=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(region.index),world.Field,root.transform);while(build.MoveNext()){}
                }
                camera.GetComponent<RegionAtlasView>().FrameSandbox(plan,world.Field,site.position,site.majorFuelDepot?30:22,true);
                RegionSceneCapture.Capture(camera,folder+"/"+site.id+"-环境.png");
                var focus=site.position+(site.majorFuelDepot?new Vector3(0,1,-4):Vector3.up);
                camera.orthographic=true;camera.orthographicSize=site.majorFuelDepot?8:7;
                camera.transform.position=focus+new Vector3(9,10,-16);camera.transform.LookAt(focus);
                RegionSceneCapture.Capture(camera,folder+"/"+site.id+"-近处.png");
                if(tradeOnly){
                    var dock=site.position+site.tradeOffset;
                    var sight=Quaternion.Euler(0,site.tradeYaw,0)*new Vector3(4.4f,4.2f,-7);
                    camera.orthographicSize=3.4f;camera.transform.position=dock+sight;camera.transform.LookAt(dock+Vector3.up*.65f);
                    RegionSceneCapture.Capture(camera,folder+"/"+site.id+"-trade.png");
                }
                notes.Add(site.id+" "+site.scale+" "+site.livelihood+" region="+site.regionIndex+" coalSources="+site.coalSourceCount+" major="+site.majorFuelDepot);
            }}finally{foreach(var root in roots.Values){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
            }Object.DestroyImmediate(root);}}
            notes.Add("New sites appended after fixed locations; static pictures and shared place identity. Coal source count describes geology, not fuel inventory; no mine interior or trading gameplay.");
            File.WriteAllLines(folder+"/result.txt",notes);Debug.Log("SETTLEMENT_EXPANSION_PASS "+folder+" added="+sites.Length);
        }
    }
}
