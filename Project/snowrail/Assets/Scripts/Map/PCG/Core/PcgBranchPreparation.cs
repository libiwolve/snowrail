using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.Map.PCG
{
    /// <summary>One prepared branch shared by rail presentation, vegetation clearance and location queries.</summary>
    public sealed class PcgBranchLayout
    {
        public PcgBranchPresentation Configuration {get;}
        public PcgBranchDocument Document {get;}
        public IReadOnlyList<Vector3> LocalPoints {get;}
        public IReadOnlyList<Vector2> BridgeSpans {get;}
        public IReadOnlyList<PcgSiteZone> Clearance {get;}
        public IReadOnlyList<int> ReservedCells {get;}
        public PcgBranchLayout(PcgBranchPresentation config,PcgWorldRecipe world,RailCurveSource trunk,string finalDeltaHash)
        {
            if(!config||!config.world||config.world.world!=world||!config.finalDelta||!config.railClearance||
                config.expectedFinalDeltaSha256!=PcgBranchPresentation.Hash(config.finalDelta.bytes)||
                config.expectedFinalDeltaSha256!=finalDeltaHash)
                throw new InvalidOperationException("支线与世界最终施工地表不同源，停止生成。");
            Document=config.Read(trunk);Configuration=config;
            if(config.railClearance.zones==null||config.railClearance.zones.Length==0||config.railClearance.reservedCells==null||config.railClearance.reservedCells.Length==0||config.bridgeSpans==null)
                throw new InvalidOperationException("支线缺少实际净空或桥跨源。");
            foreach(var span in config.bridgeSpans)
                if(!Finite(span.x)||!Finite(span.y)||span.x<0||span.y<=span.x||span.y>Document.curve.length)
                    throw new InvalidOperationException("支线实际桥跨无效。");
            foreach(var crossing in Document.waterCrossings)
                if(!config.bridgeSpans.Any(s=>s.x<=crossing.fromArcM&&s.y>=crossing.toArcM))
                    throw new InvalidOperationException("实际桥跨未包含权威跨水区间。");
            foreach(var zone in config.railClearance.zones)
                if(!Finite(zone.bounds.center.x)||!Finite(zone.bounds.center.z)||!Finite(zone.bounds.size.x)||!Finite(zone.bounds.size.z)||zone.bounds.size.x<=0||zone.bounds.size.z<=0)
                    throw new InvalidOperationException("支线净空包含无效范围。");
            LocalPoints=Array.AsReadOnly(PcgBranchPresentation.Points(Document.curve).Select(p=>p-trunk.RootOffset).ToArray());
            BridgeSpans=Array.AsReadOnly(config.bridgeSpans.ToArray());Clearance=Array.AsReadOnly(config.railClearance.zones.ToArray());
            ReservedCells=Array.AsReadOnly(config.railClearance.reservedCells.ToArray());
        }
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
    }

    public static class PcgBranchPreparation
    {
        public static string ContentFingerprint(PcgBranchPresentation[] configurations)
        {
            if(configurations==null||configurations.Length==0)return "";
            var pieces=new List<string>();
            foreach(var config in configurations)
            {
                if(!config||!config.world||!config.curveDocument||!config.sourceDelta||!config.finalDelta||!config.railClearance||!config.destination)
                    throw new InvalidOperationException("支线版本指纹所需资产不完整。");
                pieces.Add(Settings(config));pieces.Add(Settings(config.railClearance));pieces.Add(Settings(config.destination));
                pieces.Add(Settings(config.world.railSurface));pieces.Add(Settings(config.world.railEngineering));
                pieces.Add(config.furniture?Settings(config.furniture):"");
                foreach(var input in new[]{config.curveDocument,config.sourceDelta,config.finalDelta})pieces.Add(PcgPlaceSource.Hash(input.bytes));
            }
            return PcgPlaceSource.Hash(System.Text.Encoding.UTF8.GetBytes(string.Join("\n",pieces)));
        }
        // Unity's object-reference instance IDs change between editor sessions. Hash the numeric settings
        // and referenced data contents above; asset/prefab bytes remain covered by the generation manifest.
        static string Settings(UnityEngine.Object value)=>System.Text.RegularExpressions.Regex.Replace(
            JsonUtility.ToJson(value),"\"instanceID\"\\s*:\\s*-?[0-9]+","\"instanceID\":0");
        public static void Apply(PcgBranchPresentation[] configurations,PcgWorldRecipe world,MapData map,RailCurveSource trunk,PcgLandscapeProfile landscape)
        {
            if(configurations==null||configurations.Length==0)return;
            if(map.Branches.Count>0)throw new InvalidOperationException("本地图支线已经登记，不能重复接入。");
            if(!landscape||!landscape.deltaCsv)throw new InvalidOperationException("支线世界缺少完整施工地表。");
            var prepared=configurations.Select(c=>new PcgBranchLayout(c,world,trunk,PcgPlaceSource.Hash(landscape.deltaCsv.bytes))).ToArray();
            if(prepared.Select(b=>b.Document.pathId).Distinct().Count()!=prepared.Length)throw new InvalidOperationException("支线身份重复。");
            foreach(var branch in prepared)
            {
                if(!map.Layout.Appearances.Any(a=>a==branch.Configuration.destination))throw new InvalidOperationException("支线目的地尚未由同源地点表登记。");
                if(branch.ReservedCells.Any(id=>id<0||id>=map.Cells.Length))throw new InvalidOperationException("支线净空格超出地图。");
            }
            map.Branches=Array.AsReadOnly(prepared);
            // Reuses the same authority; LoadFinalRail also carries prepared extensions on later calls.
            world.LoadFinalRail(map);
        }
    }
}
