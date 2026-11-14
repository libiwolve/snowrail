using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    [Serializable] public sealed class PcgPlaceBinding
    {
        public string placeId, appearanceGuid, prefabGuid;
        public PcgSiteAppearance appearance;
        public PcgLocalGeothermalSource geothermal;
    }

    [Serializable] public sealed class PcgPlaceDocument
    {
        public int schema;
        public Grid grid;
        public Version terrainSource;
        public Place[] places;
        [Serializable] public sealed class Grid { public int cols, rows; public float cellW, cellStepZ; }
        [Serializable] public sealed class Version { public string revision, deltaHash, curveHash, stationHash; }
        [Serializable] public sealed class Appearance { public string path, guid; }
        [Serializable] public sealed class Footprint { public int reservedCells; }
        [Serializable] public sealed class Route { public bool connected; }
        [Serializable] public sealed class Proposal { public string livelihood, heat, water, power; public string[] food; }
        [Serializable] public sealed class Place
        {
            public string id, kind, scale, status;
            public int centerCell;
            public float[] appearancePosition, appearanceRotation;
            public Version version;
            public Appearance appearance;
            public Footprint footprint;
            public Route route;
            public Proposal proposed;
        }
    }

    /// <summary>Place semantics come from the data file; geometry comes from the referenced appearance.</summary>
    [CreateAssetMenu(menuName="Snowrail/PCG/布局/外部地点来源")]
    public sealed class PcgPlaceSource : ScriptableObject
    {
        public TextAsset document;
        [Tooltip("按地点 ID 绑定实际外观；GUID 由编辑器安装时核对。")]
        public PcgPlaceBinding[] bindings = new PcgPlaceBinding[0];

        public string ContentFingerprint
        {
            get
            {
                if(!document || bindings==null)throw new InvalidDataException("地点来源缺失。");
                using(var stream=new MemoryStream())
                using(var writer=new BinaryWriter(stream))
                {
                    writer.Write(Hash(document.bytes));
                    foreach(var b in bindings.OrderBy(b=>b?.placeId,StringComparer.Ordinal))
                    {
                        if(b==null || !b.appearance || !b.appearance.prefab || string.IsNullOrEmpty(b.prefabGuid))throw new InvalidDataException("地点外观绑定缺失。");
                        writer.Write(b.placeId);writer.Write(b.appearanceGuid);writer.Write(b.prefabGuid);
                        var a=b.appearance;writer.Write(a.centerCell);
                        writer.Write(a.position.x);writer.Write(a.position.y);writer.Write(a.position.z);
                        writer.Write(a.rotation.x);writer.Write(a.rotation.y);writer.Write(a.rotation.z);
                        writer.Write(a.treeTransitionWidth);writer.Write(a.treeEdgeDensity);
                        writer.Write(a.reservedCells.Length);foreach(int id in a.reservedCells)writer.Write(id);
                        writer.Write(a.zones.Length);foreach(var zone in a.zones)writer.Write(JsonUtility.ToJson(zone));
                        // Absent resources preserve fingerprints of the existing published places.
                        if(b.geothermal){b.geothermal.Validate(b.placeId,a);writer.Write("local-natural-geothermal");writer.Write(b.geothermal.ContentFingerprint);}
                    }
                    writer.Flush();return Hash(stream.ToArray());
                }
            }
        }

        public PcgPlaceInfo[] Read(MapData map,string revision,string curveHash,string stationHash,string deltaHash)
        {
            if(!document || bindings==null)throw new InvalidDataException("缺少地点文件或外观绑定。");
            var doc=JsonUtility.FromJson<PcgPlaceDocument>(document.text);
            bool namedV2=doc!=null&&doc.schema==0&&JsonUtility.FromJson<NamedSchema>(document.text)?.schema=="p1-places-v2";
            if(doc==null || (doc.schema!=1&&!namedV2))throw new InvalidDataException("地点来源使用了不支持的 schema。");
            if(doc.grid==null || doc.terrainSource==null || doc.places==null ||
                doc.grid.cols!=map.Cols || doc.grid.rows!=map.Rows || Mathf.Abs(doc.grid.cellW-map.CellW)>.0001f || Mathf.Abs(doc.grid.cellStepZ-1.5f)>.0001f ||
                doc.terrainSource.revision!=revision || doc.terrainSource.curveHash!=curveHash || doc.terrainSource.stationHash!=stationHash || doc.terrainSource.deltaHash!=deltaHash)
                throw new InvalidDataException("地点来源与地图/地表/线路/站区不同源。");
            if(bindings.Length!=doc.places.Length || bindings.Any(b=>b==null || string.IsNullOrWhiteSpace(b.placeId)) ||
                bindings.Select(b=>b.placeId).Distinct().Count()!=bindings.Length || doc.places.Any(p=>p==null || string.IsNullOrWhiteSpace(p.id)) ||
                doc.places.Select(p=>p.id).Distinct().Count()!=doc.places.Length)
                throw new InvalidDataException("地点 ID 缺失、重复或绑定数不符。");
            return doc.places.Select(p=>
            {
                var b=bindings.SingleOrDefault(v=>v.placeId==p.id);
                var a=b?.appearance;
                if(!a || !a.prefab || a.centerCell!=p.centerCell || p.appearance==null || b.appearanceGuid!=p.appearance.guid ||
                    p.footprint==null || a.reservedCells==null || a.reservedCells.Length!=p.footprint.reservedCells ||
                    a.reservedCells.Distinct().Count()!=a.reservedCells.Length || !a.reservedCells.Contains(p.centerCell) ||
                    p.version==null || p.version.revision!=revision || p.version.deltaHash!=deltaHash || p.route==null || p.proposed==null)
                    throw new InvalidDataException("地点与实际外观不一致："+p.id);
                if(Vector3.Distance(a.position,Vector(p.appearancePosition))>.002f || Quaternion.Angle(Quaternion.Euler(a.rotation),Quaternion.Euler(Vector(p.appearanceRotation)))>.01f)
                    throw new InvalidDataException("地点外观位置/朝向不一致："+p.id);
                if(!Enum.TryParse(p.scale,out SettlementScale scale) || !Enum.IsDefined(typeof(SettlementScale),scale) ||
                    !Enum.TryParse(p.status,out SettlementDesignStatus status) || !Enum.IsDefined(typeof(SettlementDesignStatus),status) ||
                    string.IsNullOrWhiteSpace(p.kind) || (p.kind=="mine" && scale!=SettlementScale.Unknown))
                    throw new InvalidDataException("地点种类、规模或状态无效："+p.id);
                // This exterior intake cannot silently invent a rail connection. Connected places need a station/route contract.
                if(p.route.connected)throw new InvalidDataException("外部地点尚未实现运营线路接入："+p.id);
                if(b.geothermal)
                {
                    b.geothermal.Validate(p.id,a);
                    var well=a.prefab.GetComponentInChildren<Snowrail.Map.Presentation.PcgGeothermalWellExterior>(true);
                    if(!well||well.source!=b.geothermal||well.sourceFingerprint!=b.geothermal.ContentFingerprint||
                       Vector3.Distance(a.prefab.transform.InverseTransformPoint(well.transform.position),b.geothermal.localWell)>.002f)
                        throw new InvalidDataException("地点天然地热与实际井口外观不一致："+p.id);
                }
                return new PcgPlaceInfo(p,a,scale,status,revision,Hash(document.bytes),b.geothermal);
            }).ToArray();
        }
        [Serializable] sealed class NamedSchema { public string schema; }
        static Vector3 Vector(float[] a)
        {
            if(a==null || a.Length!=3 || a.Any(v=>float.IsNaN(v)||float.IsInfinity(v)))throw new InvalidDataException("地点坐标缺失或非有限数。");
            return new Vector3(a[0],a[1],a[2]);
        }
        public static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");}
    }
}
