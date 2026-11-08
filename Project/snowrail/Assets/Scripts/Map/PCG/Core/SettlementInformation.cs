using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    public interface ISettlementInformation
    {
        string MapSignature { get; }
        string Revision { get; }
        IReadOnlyList<int> SiteIds { get; }
        bool TryGet(int siteId, out SettlementInfo info);
    }

    /// <summary>Immutable value snapshot for exploration/UI. No scene objects, prefabs or writable assets.</summary>
    public sealed class SettlementInfo
    {
        public int SiteId { get; }
        public string MapSignature { get; }
        public string Revision { get; }
        public string Name { get; }
        public bool IsLost { get; }
        public SettlementScale Scale { get; }
        public bool HasDefinition { get; }
        public int Seed { get; }
        public SettlementDesignStatus Status { get; }
        public SettlementLivelihood Livelihood { get; }
        public SettlementHeat Heating { get; }
        public SettlementPower Power { get; }
        public SettlementWater Water { get; }
        public SettlementFood Food { get; }
        public bool WaterTransportRequired { get; }
        public string Notes { get; }
        public IReadOnlyList<int> Footprint { get; }
        readonly Dictionary<SettlementFacility,int> facilities = new Dictionary<SettlementFacility,int>();
        public int FacilityCount(SettlementFacility kind) => facilities.TryGetValue(kind,out int n) ? n : 0;

        internal SettlementInfo(int id,string name,bool lost,SettlementScale scale,IEnumerable<int> footprint,SettlementBinding binding,string mapSignature,string revision)
        {
            MapSignature=mapSignature;Revision=revision;
            SiteId=id; Name=string.IsNullOrEmpty(binding?.displayName) ? name : binding.displayName; IsLost=lost; Scale=scale;
            Footprint=Array.AsReadOnly(footprint.OrderBy(i=>i).ToArray());
            if(binding==null) { Notes="尚未配置生计与设施；零数量表示未配置。"; return; }
            var d=binding.definition; HasDefinition=true; Seed=binding.seed; Scale=d.scale; Status=d.status;
            Livelihood=d.livelihood; Heating=d.heating; Power=d.power; Water=d.water; Food=d.food;
            WaterTransportRequired=d.waterTransportRequired; Notes=d.notes;
            foreach(var f in d.facilities) facilities.Add(f.facility,f.count);
        }
    }

    public sealed class SettlementInformation : ISettlementInformation
    {
        readonly Dictionary<int,SettlementInfo> sites = new Dictionary<int,SettlementInfo>();
        public string MapSignature { get; }
        public string Revision { get; }
        public IReadOnlyList<int> SiteIds { get; }
        public bool TryGet(int siteId,out SettlementInfo info) => sites.TryGetValue(siteId,out info);

        public SettlementInformation(MapData map,PcgWorldLayout layout, SettlementCatalog catalog)
        {
            var bindings=new Dictionary<int,SettlementBinding>();
            if(catalog && catalog.sites==null)throw new InvalidOperationException("聚落设定目录清单为空。");
            foreach(var b in catalog ? catalog.sites : new SettlementBinding[0])
            {
                if(b==null || !b.definition || bindings.ContainsKey(b.siteId)) throw new InvalidOperationException("聚落设定目录缺少配置或 ID 重复。");
                b.definition.Validate(); bindings.Add(b.siteId,b);
            }
            MapSignature=Hash(writer=>
            {
                writer.Write("settlement-map-v1");writer.Write(map.Cols);writer.Write(map.Rows);writer.Write(map.CellW);
                writer.Write(layout.Cells.Count);
                foreach(var c in layout.Cells.Values.OrderBy(c=>c.Index))
                {writer.Write(c.Index);writer.Write(c.X);writer.Write(c.Z);writer.Write(c.Height);writer.Write(layout.LevelAt(c.Index));}
                writer.Write(layout.Settlements.centers.Length);
                foreach(var c in layout.Settlements.centers.OrderBy(c=>c.i))
                {
                    writer.Write(c.i);writer.Write(c.lv);writer.Write(c.name??"");writer.Write(c.lost);
                    var footprint=layout.Footprint(c.i).OrderBy(i=>i).ToArray();writer.Write(footprint.Length);foreach(int id in footprint)writer.Write(id);
                }
                writer.Write(layout.Settlements.scatter?.Length??0);
                foreach(var s in (layout.Settlements.scatter??new SettlementLayer.ScatterDto[0]).OrderBy(s=>s.i))
                {writer.Write(s.i);writer.Write(s.kind??"");writer.Write(layout.LostCells.Contains(s.i));}
            });
            Revision=Hash(writer=>
            {
                writer.Write("settlement-info-v1");writer.Write(MapSignature);
                writer.Write(bindings.Count);
                foreach(var b in bindings.Values.OrderBy(b=>b.siteId))
                {writer.Write(b.siteId);writer.Write(b.displayName??"");writer.Write(b.seed);writer.Write(JsonUtility.ToJson(b.definition));}
            });
            foreach(var c in layout.Settlements.centers)
            {
                var scale=SettlementLevels.ScaleOf(c.lv);
                bindings.TryGetValue(c.i,out var binding);
                if(binding!=null && scale!=SettlementScale.Unknown && binding.definition.scale!=scale)
                    throw new InvalidOperationException("聚落设定规模与既有布局不一致："+c.i);
                sites.Add(c.i,new SettlementInfo(c.i,c.name,c.lost,scale,layout.Footprint(c.i),binding,MapSignature,Revision));
            }
            foreach(var s in layout.Settlements.scatter ?? new SettlementLayer.ScatterDto[0])
            {
                if(sites.ContainsKey(s.i)) throw new InvalidOperationException("零散住所与聚落 ID 重复："+s.i);
                bindings.TryGetValue(s.i,out var binding);
                if(binding!=null && binding.definition.scale!=SettlementScale.Dwelling) throw new InvalidOperationException("零散住所规模不一致："+s.i);
                sites.Add(s.i,new SettlementInfo(s.i,s.kind,layout.LostCells.Contains(s.i),SettlementScale.Dwelling,new[]{s.i},binding,MapSignature,Revision));
            }
            foreach(int id in bindings.Keys) if(!sites.ContainsKey(id)) throw new InvalidOperationException("设定引用了不存在的据点："+id);
            SiteIds=Array.AsReadOnly(sites.Keys.OrderBy(i=>i).ToArray());
        }
        static string Hash(Action<BinaryWriter> write)
        {
            using(var stream=new MemoryStream())
            {
                using(var writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true))write(writer);
                using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(stream.ToArray())).Replace("-","");
            }
        }
    }
}
