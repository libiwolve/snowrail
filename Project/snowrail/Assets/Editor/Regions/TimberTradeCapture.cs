using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class TimberTradeCapture
    {
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            world.persist=false;world.Initialize();camera.cullingMask&=~(1<<31);
            var hits=plan.sites.Where(s=>s.commodityTrade!=null&&!string.IsNullOrEmpty(s.commodityTrade.commodity)).ToArray();
            string folder="../../美术/地区远征-木材收购/"+plan.worldId;Directory.CreateDirectory(folder);
            if(hits.Length==0)throw new InvalidDataException("木材收购点没有满足资源、短驳和占地条件的落点。");
            var notes=new List<string>{plan.worldId};var roots=new Dictionary<int,GameObject>();
            try{foreach(var site in hits){
                var t=site.commodityTrade;int wood=Array.IndexOf(plan.nature.resourceIds,t.commodity);
                if(t.sourceCells.Length==0||t.sourceCells.Any(i=>(plan.nature.cells[i].resources&(1<<wood))==0)||t.haulCells.Length<2)
                    throw new InvalidDataException("木材收购缺少真实资源或短驳记录。");
                var module=world.profile.commodityTrade.Module(t);var bounds=AtlasSettlementEdges.ModuleBounds(module);
                float dx=Mathf.Abs(bounds.center.x)+bounds.extents.x,dz=Mathf.Abs(bounds.center.z)+bounds.extents.z;
                if(dx*dx+dz*dz>site.radius*site.radius)throw new InvalidDataException("收购点超出聚落占地。");
                if(!AtlasExplorationBundle.TryCapture(world,site.position,7,Vector2.zero,Vector2.up,1,"timber-trade",0,out var bundle,out string error))throw new InvalidDataException(error);
                var trade=AtlasTradeContext.Capture(world,bundle.context);var exported=trade.places.Single(s=>s.siteId==site.id);
                if(exported.commodity!=t.commodity||!exported.sourceCells.SequenceEqual(t.sourceCells)||!exported.haulCells.SequenceEqual(t.haulCells))throw new InvalidDataException("贸易附加数据缺失。");
                var round=JsonUtility.FromJson<AtlasTradeContext>(JsonUtility.ToJson(trade));
                if(!round.places.Single(s=>s.siteId==site.id).haulCells.SequenceEqual(t.haulCells))throw new InvalidDataException("贸易数据往返失败。");
                exported.sourceCells[0]=-1;if(t.sourceCells[0]<0)throw new InvalidDataException("贸易快照修改影响世界。");
                File.WriteAllText(folder+"/"+site.id+"-trade.json",JsonUtility.ToJson(round,true));
                File.WriteAllText(folder+"/"+site.id+"-bundle.json",bundle.ToJson(true));
                foreach(var r in plan.regions){
                    if(roots.ContainsKey(r.index)||world.initialRegions.Any(v=>v.index==r.index)||site.position.x+45<r.origin.x||site.position.x-45>r.origin.x+plan.Width||
                        site.position.z+45<r.origin.z||site.position.z-45>r.origin.z+plan.Depth)continue;
                    var root=new GameObject("木材收购取景 "+r.id);roots.Add(r.index,root);
                    var build=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(r.index),world.Field,root.transform);while(build.MoveNext()){}
                }
                var focus=site.position+bounds.center;camera.orthographic=true;camera.orthographicSize=2.7f;
                camera.transform.position=focus+Quaternion.Euler(0,t.yaw,0)*new Vector3(-4,5,-7);camera.transform.LookAt(focus);
                RegionSceneCapture.Capture(camera,folder+"/"+site.id+"-收购台.png");
                camera.GetComponent<RegionAtlasView>().FrameSandbox(plan,world.Field,site.position,10,true);
                RegionSceneCapture.Capture(camera,folder+"/"+site.id+"-聚落.png");
                notes.Add(site.id+" "+site.scale+" region="+site.regionIndex+" woodSources="+t.sourceCells.Length+" haulCells="+t.haulCells.Length+" potentialPartner="+t.partnerSiteId);
            }}finally{foreach(var root in roots.Values){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}}
            File.WriteAllLines(folder+"/result.txt",notes);Debug.Log("TIMBER_TRADE_PASS "+string.Join("; ",notes));
            AtlasOverviewCapture.Capture(world,plan,camera);
        }
    }
}
