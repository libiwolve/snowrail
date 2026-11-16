using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasTunnelPlanner
    {
        // Graph RailLines() returns trimmed display copies; edit the authoritative edge instead.
        static Vector3[][] SourceLines(RegionAtlasPlan plan)=>plan.UsesRailNetwork?plan.railNetwork.edges.Select(e=>e.points).ToArray():plan.RailLines().ToArray();
        public static void Populate(RegionAtlasPlan plan,RegionAtlasProfile profile){
            if(!profile.enableTunnels)return;var cfg=profile.tunnels;cfg.Validate();if(!cfg.enabledLayer)return;
            if(plan.tunnels!=null&&plan.tunnels.Length>0)throw new InvalidOperationException("不能重复降低已接入隧道的线路。");
            var original=JsonUtility.FromJson<RegionAtlasPlan>(JsonUtility.ToJson(plan));var oldField=new RegionAtlasField(original,profile);
            var lines=SourceLines(plan);var candidates=new List<(float score,int line,float arc,int region)>();
            float reach=cfg.halfLength+cfg.rampLength;
            // Branches only: do not alter departure stations, connectors, blocked routes or mine sidings.
            for(int l=0;l<lines.Length;l++){
                float startMargin=0,endMargin=0;
                if(plan.UsesRailNetwork){
                    var edge=plan.railNetwork.edges[l];
                    if(edge.role==AtlasRailRole.Industrial||plan.railNetwork.hazards.Any(h=>h.edgeId==edge.id))continue;
                    startMargin=AtlasNetworkJunctions.Cut(plan.railNetwork,edge.fromNodeId);
                    endMargin=AtlasNetworkJunctions.Cut(plan.railNetwork,edge.toNodeId);
                }else if(!plan.legs.Any(leg=>(ReferenceEquals(leg.north,lines[l])&&leg.northBreak<0)||(ReferenceEquals(leg.south,lines[l])&&leg.southBreak<0)))continue;
                var line=lines[l];float length=RegionAtlasPlan.Length(line);
                for(float arc=reach+5+startMargin;arc<length-reach-5-endMargin;arc+=6){
                    var p=AtlasRailGeometry.At(line,arc);if(p.y<cfg.minimumElevation||!plan.Coordinates(p,out int ri,out _,out _))continue;
                    var a=AtlasRailGeometry.At(line,arc-reach);var b=AtlasRailGeometry.At(line,arc+reach);
                    var beforeDirection=p-a;var afterDirection=b-p;beforeDirection.y=afterDirection.y=0;
                    if(Vector3.Angle(beforeDirection,afterDirection)>cfg.maximumHorizontalBend)continue;bool good=true;
                    for(float s=-reach-3;s<=reach+3&&good;s+=2){
                        var q=AtlasRailGeometry.At(line,arc+s);var n=plan.nature.At(q);
                        if(!plan.Coordinates(q,out int qr,out _,out _)||qr!=ri||n.Wet||plan.InRailGap(q)||plan.sites.Any(t=>AtlasTracePlanner.Horizontal(t.position,q)<t.radius+cfg.shoulderWidth+5)||plan.traces.Any(t=>AtlasTracePlanner.Horizontal(t.position,q)<t.radius+cfg.shoulderWidth+3)||plan.reports.Any(t=>AtlasTracePlanner.Horizontal(t.position,q)<cfg.shoulderWidth+5)||plan.impacts.Any(t=>AtlasTracePlanner.Horizontal(t.position,q)<t.radius+cfg.shoulderWidth+5)||plan.sanctuaries.Any(t=>t.regionIndex==ri)){good=false;break;}
                        var right=Vector3.Cross(Vector3.up,b-a).normalized;
                        foreach(float side in new[]{-cfg.shoulderWidth,cfg.shoulderWidth})if(plan.nature.At(q+right*side).Wet)good=false;
                        for(int other=0;other<lines.Length&&good;other++)if(other!=l){
                            var nearest=AtlasRailGeometry.At(lines[other],RegionAtlasPlan.ClosestArc(lines[other],q));
                            if(AtlasTracePlanner.Horizontal(nearest,q)<cfg.shoulderWidth+4)good=false;
                        }
                    }
                    if(good)candidates.Add((p.y,l,arc,ri));
                }
            }
            Debug.Log("TUNNEL_CANDIDATES "+candidates.Count);int gradeRejected=0,coverRejected=0;
            foreach(var c in candidates.OrderByDescending(c=>c.score).ThenBy(c=>c.line).ThenBy(c=>c.arc)){
                var src=SourceLines(original)[c.line];var dst=lines[c.line];float prefix=0;var adjusted=new Vector3[src.Length];
                for(int i=0;i<src.Length;i++){if(i>0)prefix+=Vector3.Distance(src[i-1],src[i]);float weight=1-Mathf.SmoothStep(0,1,(Mathf.Abs(prefix-c.arc)-cfg.halfLength)/cfg.rampLength);adjusted[i]=src[i]-Vector3.up*cfg.lowering*weight;}
                float gradeLimit=cfg.maximumGrade;if(cfg.preserveExistingGradeLimit)for(int i=1;i<src.Length;i++){if(adjusted[i]==src[i]&&adjusted[i-1]==src[i-1])continue;var d=src[i]-src[i-1];gradeLimit=Mathf.Max(gradeLimit,Mathf.Abs(d.y)/Mathf.Max(.0001f,new Vector2(d.x,d.z).magnitude));}
                bool grade=true;for(int i=1;i<adjusted.Length;i++){if(adjusted[i]==src[i]&&adjusted[i-1]==src[i-1])continue;var d=adjusted[i]-adjusted[i-1];if(Mathf.Abs(d.y)>new Vector2(d.x,d.z).magnitude*gradeLimit+.0001f){grade=false;break;}}if(!grade){gradeRejected++;Debug.Log("TUNNEL_GRADE "+c);continue;}
                Array.Copy(adjusted,dst,dst.Length);var floorField=new RegionAtlasField(plan,profile);var center=AtlasRailGeometry.At(src,c.arc);var axis=AtlasRailGeometry.At(src,c.arc+1)-AtlasRailGeometry.At(src,c.arc-1);axis.y=0;axis.Normalize();var right=Vector3.Cross(Vector3.up,axis);
                var path=new List<Vector3>();for(float s=-cfg.halfLength;s<=cfg.halfLength;s+=.5f)path.Add(AtlasRailGeometry.At(src,c.arc+s)-Vector3.up*cfg.lowering);
                var t=new AtlasRailTunnel{id="rail-tunnel-"+c.line+"-"+Mathf.RoundToInt(c.arc),edgeId=plan.UsesRailNetwork?plan.railNetwork.edges[c.line].id:null,lineIndex=plan.UsesRailNetwork?-1:c.line,regionIndex=c.region,path=path.ToArray(),start=path[0],end=path[path.Count-1],halfWidth=cfg.halfWidth,clearance=cfg.clearance,wallSpring=cfg.clearance*.6f};
                var caps=new List<AtlasTunnelCap>();bool valid=true;
                for(int row=0;row<plan.cellRows;row++)for(int col=0;col<plan.cellColumns;col++){
                    var pos=plan.CellPosition(c.region,col,row,0);float along=Vector3.Dot(pos-center,axis),across=Vector3.Dot(pos-center,right);
                    if(Mathf.Abs(along)>cfg.halfLength+plan.hexRadius||Mathf.Abs(across)>cfg.shoulderWidth+plan.hexRadius)continue;
                    var polygon=new List<Vector3>();for(int k=0;k<6;k++){float a=(30+k*60)*Mathf.Deg2Rad;polygon.Add(pos+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*plan.hexRadius);}
                    Clip(axis,cfg.halfLength);Clip(-axis,cfg.halfLength);Clip(right,cfg.shoulderWidth);Clip(-right,cfg.shoulderWidth);if(polygon.Count<3)continue;
                    var before=oldField.Sample(c.region,col,row);var floor=floorField.Sample(c.region,col,row);
                    if(before.water||!string.IsNullOrEmpty(before.siteId)||!string.IsNullOrEmpty(before.traceId)){valid=false;continue;}
                    var rail=AtlasRailGeometry.At(src,c.arc+Mathf.Clamp(along,-cfg.halfLength,cfg.halfLength))-Vector3.up*cfg.lowering;
                    float underside=rail.y+cfg.clearance+.05f,surface=Mathf.Max(before.height,underside+cfg.minimumCover);
                    // Reject very artificial caps instead of building a new hill to hide the bore.
                    if(surface-before.height>1.2f){valid=false;Debug.Log("TUNNEL_COVER "+c+" required="+(surface-before.height));}
                    int id=(plan.regions[c.region].z*plan.cellRows+row)*plan.regionColumns*plan.cellColumns+plan.regions[c.region].x*plan.cellColumns+col;
                    caps.Add(new AtlasTunnelCap{cellId=id,center=pos,surface=surface,floor=floor.height,underside=underside,outline=polygon.ToArray()});
                    void Clip(Vector3 normal,float limit){var result=new List<Vector3>();for(int j=0;j<polygon.Count;j++){var a=polygon[j];var b=polygon[(j+1)%polygon.Count];float da=Vector3.Dot(a-center,normal)-limit,db=Vector3.Dot(b-center,normal)-limit;if(da<=0)result.Add(a);if((da<=0)!=(db<=0))result.Add(Vector3.Lerp(a,b,da/(da-db)));}polygon=result;}
                }
                if(!valid||caps.Count==0){coverRejected++;Array.Copy(src,dst,dst.Length);continue;}
                t.caps=caps.OrderBy(v=>v.cellId).ToArray();t.footprint=t.caps.Select(v=>v.cellId).ToArray();plan.tunnels=new[]{t};
                AtlasTunnelRoof.RestoreHexEdges(t,plan.hexRadius);
                // Keep poles outside the changed earthwork corridor; other poles retain their saved identity and position.
                plan.linePoles=plan.linePoles.Where(v=>AtlasTracePlanner.Horizontal(v.foot,center)>reach+cfg.shoulderWidth).ToArray();return;
            }
            Debug.Log("TUNNEL_REJECTED grade="+gradeRejected+" cover="+coverRejected);
        }
    }
}
