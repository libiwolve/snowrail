using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Train;

namespace Snowrail.Map.Regions
{
    public static class RegionAtlasVisuals
    {
        public static IEnumerator BuildTerrain(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRegionData data,RegionAtlasField field,Transform root)
        {
            var region=plan.regions[data.index];var art=profile.landscape;var timer=System.Diagnostics.Stopwatch.StartNew();
            for(int first=0;first<plan.cellRows;first+=16){var top=new AtlasMesh();var path=new AtlasMesh();var ash=new AtlasMesh();var side=new AtlasMesh();var water=new AtlasMesh();var openWater=new AtlasMesh();var warm=new AtlasMesh();var lakeSnow=new AtlasMesh();var lakeSurface=new AtlasMesh();var riverBed=new AtlasMesh();
                var iceFace=new AtlasMesh();var iceLip=new AtlasMesh();var riverFrost=new AtlasMesh();var fishWater=new AtlasMesh();var fishIceWall=new AtlasMesh();
                for(int row=first;row<Mathf.Min(first+16,plan.cellRows);row++)for(int col=0;col<plan.cellColumns;col++){
                    var cell=data.cells[row*plan.cellColumns+col];float meshGround=AtlasTunnels.GroundForMesh(plan,data.index,col,row,cell.groundHeight);
                    var center=plan.CellPosition(data.index,col,row,cell.water?cell.height:meshGround);var corners=new Vector3[6];
                    bool frost=profile.scenery.riverSurfaceFrost&&AtlasRiverFrost.Applies(cell);
                    for(int k=0;k<6;k++){float angle=(30+k*60)*Mathf.Deg2Rad;corners[k]=center+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*plan.hexRadius;}
                    var fishHole=AtlasIceFishView.At(plan,data.index,col,row);
                    if(fishHole!=null)AtlasIceFishView.Cut(water,fishIceWall,fishWater,fishHole,corners);
                    for(int k=0;k<6;k++){int n=(k+1)%6;if(fishHole==null)(cell.water?(cell.frozen?(!cell.river&&profile.scenery.lakeSurface?lakeSurface:water):!string.IsNullOrEmpty(cell.springId)?warm:openWater):cell.impactFloor?ash:cell.sanctuaryRoad?path:top).Triangle(center,corners[n],corners[k]);
                        var sample=center+((corners[k]+corners[n])*.5f-center).normalized*(Mathf.Sqrt(3)*plan.hexRadius);
                        float height=-1;if(plan.Coordinates(sample,out var ni,out var nc,out var nr)){
                            var neighbor=ni==data.index?data.cells[nr*plan.cellColumns+nc]:field.Sample(ni,nc,nr);
                            height=AtlasTunnels.GroundForMesh(plan,ni,nc,nr,neighbor.groundHeight);
                            if(fishHole==null&&cell.water&&cell.frozen&&!cell.river&&!neighbor.water&&profile.scenery.lakeShoreSnowWidth>0)
                                AtlasRiverFrost.Bank(lakeSnow,center,corners[k],corners[n],profile.scenery.lakeShoreSnowWidth*plan.hexRadius,plan.seed);
                            if(frost&&!neighbor.water)AtlasRiverFrost.Bank(riverFrost,center,corners[k],corners[n],profile.scenery.riverBankFrostWidth*plan.hexRadius,plan.seed);
                            if(profile.scenery.riverIceFaces&&cell.water&&cell.river&&cell.frozen&&neighbor.water&&neighbor.river&&neighbor.frozen)
                                RiverIceEdge(iceFace,iceLip,corners[k],corners[n],Mathf.Max(neighbor.height,cell.groundHeight));
                        }
                        if(cell.water){var offset=Vector3.up*(cell.groundHeight-cell.height);riverBed.Triangle(center+offset,corners[n]+offset,corners[k]+offset);}
                        if(height<meshGround-.001f){var a=corners[k];var b=corners[n];a.y=b.y=meshGround;var c=b;var d=a;c.y=d.y=height;side.Quad(a,b,c,d);}
                    }
                    if(fishHole==null&&cell.water&&cell.frozen&&!cell.river&&profile.scenery.lakeSnowBands)
                        AtlasLakeSnow.Add(lakeSnow,center,corners,profile.scenery,plan.seed);
                    if(frost)AtlasRiverFrost.Cracks(riverFrost,plan,region,cell,center,profile.scenery.riverCrackChance);
                    if((col&31)==31&&timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
                }
                var pool=warm.Build("大温泉 · 活水",root,profile.spring.current);
                if(pool){var m=pool.GetComponent<MeshFilter>().sharedMesh;var colors=new Color32[m.vertexCount];for(int i=0;i<colors.Length;i++)colors[i]=new Color32(255,255,255,255);m.colors32=colors;}
                fishWater.Build("凿冰孔内暗水",root,profile.iceFish.darkWater);fishIceWall.Build("六边凿冰断面",root,profile.iceFish.iceWall);
                ash.Build("核爆坑底",root,profile.impact.ash);
                path.Build("旧运粮山道",root,profile.sanctuary.path);
                iceFace.Build("冻河冰层断面 "+first,root,profile.scenery.riverIceFace);iceLip.Build("冻河霜白上沿 "+first,root,profile.scenery.riverIceLip);
                riverFrost.Build("冻河岸霜与冰纹 "+first,root,profile.scenery.riverIceLip);
                riverBed.Build("水下河床 "+first,root,art.rock);top.Build("雪地 "+first,root,art.snow);side.Build("山体 "+first,root,art.rock);water.Build("冻结水面 "+first,root,profile.lakeIce);openWater.Build("未冻水面 "+first,root,art.water);lakeSurface.Build("连片湖冰 "+first,root,profile.scenery.lakeSurface);lakeSnow.Build("冰上风积雪 "+first,root,art.snow);yield return null;
            }
        }
        public static IEnumerator Build(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRegionData data,RegionAtlasField field,Transform root)
        {
            var terrain=BuildTerrain(plan,profile,data,field,root);while(terrain.MoveNext())yield return terrain.Current;
            foreach(var home in plan.sites)if(home.regionIndex==data.index&&home.inhabitedHousehold){AtlasWornYard.Build(plan,profile,data,home,root);yield return null;}
            AtlasTunnelView.Build(plan,profile,data.index,root);yield return null;
            if(plan.springs!=null)AtlasSpringView.Build(plan,profile.spring,data.index,root);yield return null;
            AtlasFrozenCascade.Build(plan,profile.scenery,data,field,root);yield return null;
            AtlasGlacierView.Build(plan,profile,data,field,root);yield return null;
            AtlasSanctuaryView.Build(plan,profile,data.index,root);yield return null;
            AtlasImpactView.Build(plan,profile,data.index,field,root);yield return null;
            AtlasFalloutView.Build(plan,profile,data.index,root);yield return null;
            AtlasRouteIntel.Build(plan,profile,data.index,root);yield return null;
            AtlasRouteDamageView.Build(plan,profile,data.index,field,root);yield return null;
            AtlasSettlementEdges.Build(plan,profile,data.index,root);yield return null;
            AtlasSceneryView.Build(plan,profile,data,field,root);yield return null;
            AtlasTundraScrub.Build(plan,profile,data,field,root);yield return null;
            AtlasBankGrass.Build(plan,profile,data,field,root);yield return null;
            AtlasCliffCribView.Build(plan,profile,data.index,field,root);yield return null;
            AtlasScreeView.Build(plan,profile,data,field,root);yield return null;
            var bridge=AtlasBridgeView.BuildIncremental(plan,profile,data.index,field,root);while(bridge.MoveNext())yield return bridge.Current;
            AtlasOverpassView.Build(plan,profile.overpasses,data.index,field,root);yield return null;
            AtlasTurnouts.Build(plan,profile,data.index,root);yield return null;
            AtlasMineLoadingView.Build(plan,profile,data.index,root);yield return null;
            AtlasIceFishView.Build(plan,profile,data.index,root);yield return null;
            var rocks=AtlasRockLayersView.BuildIncremental(plan,profile,data,field,root);while(rocks.MoveNext())yield return rocks.Current;
            AtlasShoreAccessView.Build(plan,profile,data,field,root);yield return null;
            var haul=AtlasLogHaulView.BuildRegionIncremental(plan,profile,data,root);while(haul.MoveNext())yield return haul.Current;
            Rails(plan,profile,data.index,root,field);yield return null;
            RouteRemains(plan,profile,data.index,root,field);yield return null;
            Sites(plan,profile,data.index,root);yield return null;
            AtlasTraceView.Build(plan,profile,data.index,root);yield return null;
            // Bound each native CombineMeshes call as well as managed preparation; no tree is omitted.
            int forestRows=profile.forest.BatchRows;
            for(int first=0;first<plan.cellRows;first+=forestRows){var forest=AtlasForestView.BuildIncremental(plan,profile,data,first,root,forestRows);while(forest.MoveNext())yield return forest.Current;yield return null;}
        }
        // Only the higher frozen cell owns this face; leave the rock exposed below its bed.
        static void RiverIceEdge(AtlasMesh face,AtlasMesh lip,Vector3 a,Vector3 b,float bottom){
            float drop=a.y-bottom;if(drop<=.001f)return;
            float lipHeight=Mathf.Min(.085f,drop*.18f);
            var seamA=a-Vector3.up*lipHeight;var seamB=b-Vector3.up*lipHeight;
            lip.Quad(a,b,seamB,seamA);
            var baseA=a;var baseB=b;baseA.y=baseB.y=bottom;
            face.Quad(seamA,seamB,baseB,baseA);
        }
        static bool Owner(RegionAtlasPlan p,int index,Vector3 position)=>p.Coordinates(position,out int found,out _,out _)&&found==index;
        static void Rails(RegionAtlasPlan plan,RegionAtlasProfile profile,int index,Transform root,RegionAtlasField fieldForPiers)
        {
            var bed=new AtlasMesh();var steel=new AtlasMesh();var ties=new AtlasMesh();var piers=new AtlasMesh();
            var shared=new HashSet<(Vector3Int,Vector3Int)>();var tieCenters=new HashSet<Vector3Int>();
            foreach(var points in plan.RailLines()){
                for(int i=1;i<points.Length;i++){
                    var a=points[i-1];var b=points[i];if(!Owner(plan,index,(a+b)*.5f)||plan.InRailGap((a+b)*.5f))continue;
                    var right=Vector3.Cross(Vector3.up,(b-a).normalized);a.y+=.015f;b.y+=.015f;
                    Vector3 ra=right,rb=right;
                    if(plan.railRibbonRevision>=1){
                        if(!shared.Add(EdgeKey(points[i-1],points[i])))continue;
                        ra=RailSide(points,i-1);rb=RailSide(points,i);
                    }
                    bed.Quad(a-ra*.64f,b-rb*.64f,b+rb*.64f,a+ra*.64f);
                    float depth=AtlasOverpassView.BedDepth(plan,(a+b)*.5f);
                    bed.Quad(a-ra*.64f,a-ra*.64f-Vector3.up*depth,b-rb*.64f-Vector3.up*depth,b-rb*.64f);
                    bed.Quad(b+rb*.64f,b+rb*.64f-Vector3.up*depth,a+ra*.64f-Vector3.up*depth,a+ra*.64f);
                    if(depth<.7f)bed.Quad(a-ra*.64f-Vector3.up*depth,a+ra*.64f-Vector3.up*depth,b+rb*.64f-Vector3.up*depth,b-rb*.64f-Vector3.up*depth);
                    foreach(float offset in new[]{-.38f,.38f}){var x=a+ra*offset+Vector3.up*.045f;var y=b+rb*offset+Vector3.up*.045f;steel.Quad(x-ra*.045f,y-rb*.045f,y+rb*.045f,x+ra*.045f);}
                }
                var spline=new TrainRailSpline(points,1,1,0,0,0);
                for(float arc=0;arc<spline.Length;arc+=5){spline.Sample(arc,out var p,out var tangent);if(!Owner(plan,index,p)||plan.InRailGap(p))continue;
                    var source=plan.nature.At(p);if(!profile.bridges.enabledLayer&&source.Wet){float bottom=source.bed-.4f;if(plan.Coordinates(p,out var ri,out var col,out var row))bottom=fieldForPiers.Sample(ri,col,row).groundHeight-.4f;float height=Mathf.Max(.3f,p.y-bottom);piers.Box(new Vector3(p.x,bottom+height*.5f,p.z),new Vector3(.4f,height,.4f),Quaternion.identity);}}
                for(float arc=0;arc<spline.Length;arc+=1.1f){spline.Sample(arc,out var p,out var tangent);if(Owner(plan,index,p)&&!plan.InRailGap(p)&&(plan.railRibbonRevision<1||tieCenters.Add(Vector3Int.RoundToInt(p*1000))))ties.Box(p+Vector3.up*.025f,new Vector3(1.12f,.04f,.16f),Quaternion.LookRotation(tangent));}
            }
            bed.Build("路基",root,profile.landscape.railBed);steel.Build("钢轨",root,profile.landscape.railSteel);ties.Build("枕木",root,profile.landscape.sleepers);
            if(plan.linePoles!=null)AtlasLinePoles.Build(plan,profile,index,root);
            piers.Build("跨水桥墩",root,profile.landscape.rock);
        }
        // Share the offset at either end of a segment so bends do not leave triangular seams.
        static Vector3 RailSide(Vector3[] line,int i){
            Vector3 Side(Vector3 d)=>Vector3.Cross(Vector3.up,d).normalized;
            if(i==0)return Side(line[1]-line[0]);if(i==line.Length-1)return Side(line[i]-line[i-1]);
            var before=Side(line[i]-line[i-1]);var after=Side(line[i+1]-line[i]);
            var mid=(before+after).normalized;if(mid.sqrMagnitude<.01f)return after;
            return mid/Mathf.Max(.5f,Vector3.Dot(mid,after));
        }
        static (Vector3Int,Vector3Int) EdgeKey(Vector3 a,Vector3 b){
            var p=Vector3Int.RoundToInt(a*1000);var q=Vector3Int.RoundToInt(b*1000);
            bool forward=p.x!=q.x?p.x<q.x:p.z!=q.z?p.z<q.z:p.y<=q.y;
            return forward?(p,q):(q,p);
        }
        static void RouteRemains(RegionAtlasPlan plan,RegionAtlasProfile profile,int index,Transform root,RegionAtlasField field)
        {
            if(plan.UsesRailNetwork){AtlasTerminusView.BuildNetworkStations(plan,profile,index,root);AtlasNetworkRemains.Build(plan,profile,index,field,root);return;}
            var wood=new AtlasMesh();var iron=new AtlasMesh();
            foreach(var leg in plan.legs){var end=leg.spur[leg.spur.Length-1];
                if(leg.End(2)==AtlasRouteEnd.Terminus&&Owner(plan,index,end))AtlasTerminusView.Build(leg,profile,root);
                for(int choice=0;choice<3;choice++){float arc=leg.BreakArc(choice);if(arc<0)continue;var line=leg.Branch(choice);
                    if(Array.Exists(plan.routeDamage??Array.Empty<AtlasRouteDamage>(),d=>plan.legs[d.legIndex]==leg&&d.choice==choice))continue;
                    var center=AtlasRailGeometry.At(line,arc);if(!Owner(plan,index,center))continue;
                    var tangent=(AtlasRailGeometry.At(line,arc+1)-AtlasRailGeometry.At(line,arc-1)).normalized;var rotation=Quaternion.LookRotation(tangent);
                    for(int i=0;i<6;i++){var p=center+rotation*new Vector3((i%2==0?-1:1)*1.3f,-3.6f,(i-2.5f)*1.7f);
                        wood.Box(p,new Vector3(1.7f,.18f,.25f),rotation*Quaternion.Euler(14,i*31,0));}
                    foreach(float sign in new[]{-1f,1f}){var p=center+tangent*sign*(leg.gapLength*.5f-1.3f);
                        iron.Box(p+Vector3.down*.3f,new Vector3(.13f,.13f,2.8f),rotation*Quaternion.Euler(sign*22,sign*18,0));}
                    wood.Box(center+rotation*new Vector3(2.6f,-.3f,0),new Vector3(.16f,4,.16f),rotation*Quaternion.Euler(0,0,65));
                }}
            wood.Build("断轨残骸与货场挡车木",root,profile.landscape.timber);iron.Build("弯折断轨",root,profile.landscape.railSteel);
        }
        static void Sites(RegionAtlasPlan plan,RegionAtlasProfile p,int index,Transform root)
        {
            foreach(var site in plan.sites){if(site.regionIndex!=index)continue;
                var holder=new GameObject(site.name+" · "+site.scale+" ["+site.id+"]").transform;holder.SetParent(root,false);holder.position=site.position;
                foreach(var m in p.Modules(site)){var go=UnityEngine.Object.Instantiate(p.supplyArt.Resolve(plan,site,m.prefab),holder);go.transform.localPosition=m.offset;go.transform.localRotation=Quaternion.Euler(0,m.yaw,0);go.transform.localScale=Vector3.one*m.scale;}
                AtlasHouseholdView.Build(plan,p,site,holder);
            }
        }
    }
}
