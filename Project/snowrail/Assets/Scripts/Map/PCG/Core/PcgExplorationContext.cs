using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Map.PCG
{
    /// <summary>Serializable handoff of map facts and a uniform paper projection. Does not generate exploration gameplay.</summary>
    [Serializable]
    public sealed class PcgExplorationContext
    {
        [SerializeField] string format;
        [SerializeField] int schemaVersion;
        [SerializeField] PcgLocalAreaSnapshot area;
        [SerializeField] Vector2 paperOrigin, mapLocalForward;
        [SerializeField] float paperUnitsPerMapUnit;
        [SerializeField] string contentRevision;
        [SerializeField] int visitSeed;
        [NonSerialized] Dictionary<HexCoord,PcgAreaCell> index;
        [NonSerialized] PcgAreaCell center;

        public int SchemaVersion => schemaVersion;
        public PcgLocalAreaSnapshot Area => area;
        public Vector2 PaperOrigin => paperOrigin;
        public Vector2 MapLocalForward => mapLocalForward;
        public float PaperUnitsPerMapUnit => paperUnitsPerMapUnit;
        public string ContentRevision => contentRevision;
        public int VisitSeed => visitSeed;
        public int GeographySeed => area.GeographySeed;
        // Suitability of the requested map point only: train stopped/access/permission remain the caller's responsibility.
        public bool MapEntrySuitable => area.Rejection == PcgLocationRejection.None.ToString();

        public static PcgExplorationContext Create(PcgLocalAreaSnapshot area, Vector2 paperOrigin,
            Vector2 mapLocalForward, float paperUnitsPerMapUnit, string contentRevision, int visitSeed)
        {
            if(!Finite(mapLocalForward)||mapLocalForward.sqrMagnitude<1e-8f)
                throw new ArgumentException("探险图朝向必须是非零有限向量。");
            var result=new PcgExplorationContext {
                format="snowrail.exploration-context",schemaVersion=1,area=area,paperOrigin=paperOrigin,
                mapLocalForward=mapLocalForward.normalized,paperUnitsPerMapUnit=paperUnitsPerMapUnit,
                contentRevision=contentRevision,visitSeed=visitSeed };
            result.Validate();return result;
        }
        public string ToJson(bool pretty=false) { Validate();return JsonUtility.ToJson(this,pretty); }
        public static PcgExplorationContext FromJson(string json)
        {
            if(string.IsNullOrWhiteSpace(json))throw new ArgumentException("探险上下文JSON为空。");
            var result=JsonUtility.FromJson<PcgExplorationContext>(json);
            if(result==null)throw new ArgumentException("探险上下文JSON无对象。");
            result.Validate();return result;
        }
        public void Validate()
        {
            if(format!="snowrail.exploration-context"||schemaVersion!=1)
                throw new ArgumentException("不支持的探险上下文格式/版本；请由对应版本的地图重新导出。");
            if(area==null||area.SchemaVersion!=2||string.IsNullOrEmpty(area.AreaId)||
                string.IsNullOrEmpty(area.TerrainRevision)||string.IsNullOrEmpty(area.SurfaceRevision)||
                !Finite(area.CellWidth)||area.CellWidth<=0||area.RadiusCells<0||area.RadiusCells>PcgLocalAreaQuery.MaximumRadiusCells)
                throw new ArgumentException("局部地图缺少有效的版本、范围或格宽；仅支持快照v2。");
            if(!Finite(paperOrigin)||!Finite(mapLocalForward)||Mathf.Abs(mapLocalForward.sqrMagnitude-1)>.0001f||
                !Finite(paperUnitsPerMapUnit)||paperUnitsPerMapUnit<=0||string.IsNullOrWhiteSpace(contentRevision))
                throw new ArgumentException("无效纸面坐标、统一比例或探险内容版本。");
            if(!Enum.TryParse(area.Rejection,out PcgLocationRejection rejection)||
                (rejection & ~(PcgLocationRejection)511)!=0)
                throw new ArgumentException("未知的下车点拒绝原因。");
            // Force access to required arrays here, so malformed JSON fails at the boundary, not during generation.
            try {
                var cells=area.Cells;var places=area.Places;var unsupported=area.Unsupported;
                if(area.MissingCellCount<0||cells.Count+area.MissingCellCount!=1+3*area.RadiusCells*(area.RadiusCells+1))
                    throw new ArgumentException("局部范围格数不匹配。");
                var ids=new HashSet<int>();var next=new Dictionary<HexCoord,PcgAreaCell>();PcgAreaCell origin=null;
                foreach(var cell in cells) {
                    if(cell==null||cell.CellId<0||!ids.Add(cell.CellId)||!Finite(cell.MapLocalCenter)||
                        !Finite(cell.BaseForestWeight)||string.IsNullOrEmpty(cell.Terrain)||string.IsNullOrEmpty(cell.Region))
                        throw new ArgumentException("格子身份、坐标或地形无效。");
                    next.Add(new HexCoord(cell.Q,cell.R),cell);
                    if(cell.CellId==area.CenterCell)origin=cell;
                    if(cell.Neighbours.Any(id=>id<0)||cell.Resources.Any(r=>r==null||string.IsNullOrEmpty(r.Id)))
                        throw new ArgumentException("无效格子邻接或资源记录。");
                }
                if(origin==null)throw new ArgumentException("局部快照缺少中心格。");
                foreach(var cell in cells) {
                    long dq=(long)cell.Q-origin.Q,dr=(long)cell.R-origin.R;
                    if(Math.Max(Math.Abs(dq),Math.Max(Math.Abs(dr),Math.Abs(dq+dr)))>area.RadiusCells)
                        throw new ArgumentException("格子超出请求的六边邻域。");
                    float x=origin.MapLocalCenter.x+(float)(dq+dr*.5)*area.CellWidth;
                    float z=origin.MapLocalCenter.z+(float)dr*area.CellWidth*Mathf.Sqrt(3)*.5f;
                    if(Mathf.Abs(x-cell.MapLocalCenter.x)>.01f||Mathf.Abs(z-cell.MapLocalCenter.z)>.01f)
                        throw new ArgumentException("轴向坐标与沙盘格子中心不一致。");
                }
                var placeIds=new HashSet<string>(StringComparer.Ordinal);
                foreach(var place in places) {
                    if(place==null||string.IsNullOrEmpty(place.PlaceId)||!placeIds.Add(place.PlaceId)||!Finite(place.MapLocalCenter)||
                        place.FootprintCellsInArea.Any(id=>!ids.Contains(id))||place.AssociatedCellsInArea.Any(id=>!ids.Contains(id)))
                        throw new ArgumentException("地点身份或范围内占地无效。");
                }
                if(cells.Any(c=>!string.IsNullOrEmpty(c.PlaceId)&&!placeIds.Contains(c.PlaceId)))
                    throw new ArgumentException("格子的关联地点缺少记录。");
                if(unsupported.Any(string.IsNullOrEmpty))throw new ArgumentException("未知能力标记无效。");
                index=next;center=origin;
            } catch(ArgumentNullException error) {throw new ArgumentException("局部快照缺少必填数组。",error);}
        }
        void EnsureIndex(){if(index==null)Validate();}
        /// <summary>Uniform scale and rotation only. Paper x/y correspond to exploration x/z; height is separate.</summary>
        public Vector2 MapLocalToPaper(Vector3 local)
        {
            EnsureIndex();if(!Finite(local))throw new ArgumentException("地图位置非有限值。");
            var delta=new Vector2(local.x-center.MapLocalCenter.x,local.z-center.MapLocalCenter.z);
            var right=new Vector2(mapLocalForward.y,-mapLocalForward.x);
            return paperOrigin+new Vector2(Vector2.Dot(delta,right),Vector2.Dot(delta,mapLocalForward))*paperUnitsPerMapUnit;
        }
        public Vector2 PaperToMapLocalXZ(Vector2 paper)
        {
            EnsureIndex();if(!Finite(paper))throw new ArgumentException("纸面位置非有限值。");
            var delta=(paper-paperOrigin)/paperUnitsPerMapUnit;
            var right=new Vector2(mapLocalForward.y,-mapLocalForward.x);
            return new Vector2(center.MapLocalCenter.x,center.MapLocalCenter.z)+right*delta.x+mapLocalForward*delta.y;
        }
        /// <summary>Exact pointy-hex lookup. False means outside captured facts, NEVER implicit snowfield.</summary>
        public bool TrySample(Vector2 paper,out PcgAreaCell cell)
        {
            cell=null;if(!Finite(paper))return false;EnsureIndex();
            var local=PaperToMapLocalXZ(paper);float dz=(local.y-center.MapLocalCenter.z)/(area.CellWidth*Mathf.Sqrt(3)*.5f);
            float dx=(local.x-center.MapLocalCenter.x)/area.CellWidth-dz*.5f,dy=-dx-dz;
            if(!Finite(dx)||!Finite(dz)||Mathf.Max(Mathf.Abs(dx),Mathf.Abs(dz))>area.RadiusCells+2)return false;
            int q=Mathf.RoundToInt(dx),r=Mathf.RoundToInt(dz),s=Mathf.RoundToInt(dy);
            float eq=Mathf.Abs(q-dx),er=Mathf.Abs(r-dz),es=Mathf.Abs(s-dy);
            if(eq>er&&eq>es)q=-r-s;else if(er>es)r=-q-s;
            return index.TryGetValue(new HexCoord(center.Q+q,center.R+r),out cell);
        }
        /// <summary>Persistent micro-layout seeds exclude visitSeed. Encounters/decorations may explicitly opt into it.</summary>
        public int DeriveContentSeed(string channel,bool varyByVisit)
        {
            if(string.IsNullOrWhiteSpace(channel))throw new ArgumentException("随机通道名不能为空。");
            // Length-prefix strings prevent delimiter collisions; invariant integer format is platform independent.
            string Key(string s)=>s.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)+":"+s;
            string key=Key(area.AreaId)+Key(contentRevision)+Key(channel)+(varyByVisit?":"+visitSeed.ToString(System.Globalization.CultureInfo.InvariantCulture):":stable");
            string hash=PcgPlaceSource.Hash(Encoding.UTF8.GetBytes(key));
            return (int)(Convert.ToUInt32(hash.Substring(0,8),16)&0x7fffffffu);
        }
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        static bool Finite(Vector2 v)=>Finite(v.x)&&Finite(v.y);
        static bool Finite(Vector3 v)=>Finite(v.x)&&Finite(v.y)&&Finite(v.z);
    }
}
