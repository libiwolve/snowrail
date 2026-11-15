using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class TradeBundleCheck
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();
            var plan=world.Plan;string original=JsonUtility.ToJson(plan),memory=JsonUtility.ToJson(world.Memory);
            var sites=plan.sites.Where(s=>!string.IsNullOrEmpty(s.fishTradeRole)||s.commodityTrade!=null&&!string.IsNullOrEmpty(s.commodityTrade.commodity)).ToArray();
            Require(sites.Length>=3,"当前世界未涵盖木材、收鱼、集散样例。");
            string folder="../../美术/探险贸易统一交接/"+plan.worldId;Directory.CreateDirectory(folder);
            var notes=new List<string>{plan.worldId};AtlasExplorationBundle wood=null;
            foreach(var site in sites){
                var bundle=Capture(site.position,6);var entry=bundle.trade.places.Single(p=>p.siteId==site.id);
                Require(bundle.schemaVersion==3,"新入口没有返回v3。");
                Require(bundle.ToJson()==AtlasExplorationBundle.FromJson(bundle.ToJson()).ToJson(),"v3 JSON往返改变事实。");
                Require(JsonUtility.ToJson(bundle.trade)==JsonUtility.ToJson(AtlasTradeContext.Capture(world,bundle.context)),"统一包与独立查询不一致。");
                Require(entry.supplySuspended==(AtlasFalloutRules.Closure(plan,site.id)!=null),"供给状态不是同一来源。");
                Require(bundle.trade.places.All(p=>bundle.context.Area.Places.Any(a=>a.PlaceId==p.placeId)),"泄漏快照外地点。");
                File.WriteAllText(folder+"/"+site.id+".json",bundle.ToJson(true));
                notes.Add(site.id+" "+entry.commodity+" "+entry.role+" sources="+entry.sourceCells.Length+" haul="+entry.haulCells.Length);
                if(entry.commodity=="wood")wood=bundle;
            }
            Require(wood!=null,"缺少真实木材样例。");
            Reject(wood,b=>b.trade=null);Reject(wood,b=>b.trade.worldId="other");Reject(wood,b=>b.trade.areaId="other");
            Reject(wood,b=>b.trade.schemaVersion=9);Reject(wood,b=>b.trade.places=null);
            Reject(wood,b=>b.trade.places=new[]{b.trade.places[0],b.trade.places[0]});
            Reject(wood,b=>b.trade.places[0].placeId="unrelated");Reject(wood,b=>b.trade.places[0].sourceCells=null);
            Reject(wood,b=>b.trade.places[0].haulCells=new[]{-1});Reject(wood,b=>b.trade.places[0].inventoryStatus="Available");
            Reject(wood,b=>b.trade.places[0].partnerRouteStatus="Verified");
            var emptySite=plan.sites.First(s=>!sites.Contains(s));var empty=Capture(emptySite.position,0);
            Require(empty.trade!=null&&empty.trade.places.Length==0,"非贸易地点不应被当成未查询或存在贸易。");
            File.WriteAllText(folder+"/unrelated-site.json",empty.ToJson(true));
            foreach(int version in new[]{1,2}){
                string legacy="../../Docs/Examples/AtlasExplorationBundleV"+version;int count=0;
                foreach(var file in Directory.GetFiles(legacy,"*.json")){
                    var b=AtlasExplorationBundle.FromJson(File.ReadAllText(file));
                    Require(b.schemaVersion==version&&b.trade==null,"旧版本被伪装成已查询贸易。");
                    Require(AtlasExplorationBundle.FromJson(b.ToJson()).trade==null,"旧版本空值往返改变语义。");count++;
                }
                Require(count==4,"旧版本样例不完整。");notes.Add("legacy v"+version+" samples="+count);
            }
            var sample=wood.trade.places[0];if(sample.sourceCells.Length>0)sample.sourceCells[0]=-1;
            if(sample.haulCells.Length>0)sample.haulCells[0]=-1;sample.potentialPartnerId="edited";
            Require(JsonUtility.ToJson(plan)==original&&JsonUtility.ToJson(world.Memory)==memory,"局部查询或副本修改影响权威世界/探索知识。");
            notes.Add("PASS: all current wood/fish trade sites; v3 roundtrip; standalone parity; local place scope; invalid headers, missing/duplicate/foreign records and invented availability rejected; real v1/v2 read with trade=null; clone isolation; unchanged world and memory. Consumer not connected; no economy implementation.");
            File.WriteAllLines(folder+"/passed.txt",notes);Debug.Log("TRADE_BUNDLE_PASS "+string.Join("; ",notes));
            AtlasExplorationBundle Capture(Vector3 point,int radius){
                if(!AtlasExplorationBundle.TryCapture(world,point,radius,Vector2.zero,Vector2.up,1,"trade-bundle-v3",0,out var b,out string error))throw new InvalidDataException(error);
                return b;
            }
        }
        static void Reject(AtlasExplorationBundle source,Action<AtlasExplorationBundle> edit){
            var copy=AtlasExplorationBundle.FromJson(source.ToJson());edit(copy);
            try{copy.Validate();}catch(ArgumentException){return;}
            throw new InvalidDataException("无效贸易组合包未被拒绝。");
        }
        static void Require(bool value,string message){if(!value)throw new InvalidDataException(message);}
    }
}
