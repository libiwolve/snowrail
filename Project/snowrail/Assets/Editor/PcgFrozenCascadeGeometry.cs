using System;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgFrozenCascadeGeometry
    {
        public static Vector3 ValidateSite(MapData map,PcgFrozenCascadeProfile profile,PcgFrozenCascadeSite site)
        {
            profile.Validate();
            if(site.upstreamCell>=map.Cells.Length||site.downstreamCell>=map.Cells.Length)throw new InvalidOperationException("冻瀑格号超出地图。");
            var top=map.Cells[site.upstreamCell];var bottom=map.Cells[site.downstreamCell];
            float high=PcgWorldTerrainGeometry.Surface(top),low=PcgWorldTerrainGeometry.Surface(bottom);
            if(!top.HasWater||top.IsLake||!bottom.HasWater||!bottom.IsLake||top.Downstream!=bottom.Index||!top.Neighbours.Contains(bottom.Index))
                throw new InvalidOperationException("冻瀑需要相邻的高河→低湖真实下游关系："+site.id);
            if(Mathf.Abs(high-site.expectedTop)>profile.surfaceTolerance||Mathf.Abs(low-site.expectedBottom)>profile.surfaceTolerance||high-low<profile.minimumDrop)
                throw new InvalidOperationException("冻瀑水面已变化，需重新审核地点："+site.id);
            if(map.Layout==null||map.Layout.IsSettlementCell(top.Index)||map.Layout.IsSettlementCell(bottom.Index))throw new InvalidOperationException("冻瀑缺统一布局或侵入聚落。");
            return new Vector3((top.X+bottom.X)*.5f,low,(top.Z+bottom.Z)*.5f);
        }
        public static Mesh Build(MapData map,PcgFrozenCascadeProfile profile,PcgFrozenCascadeSite site,out Vector3 origin)
        {
            origin=ValidateSite(map,profile,site);
            var top=map.Cells[site.upstreamCell];var bottom=map.Cells[site.downstreamCell];
            var flow=new Vector3(bottom.X-top.X,0,bottom.Z-top.Z).normalized;
            var side=Vector3.Cross(Vector3.up,flow);
            float radius=map.CellW/Mathf.Sqrt(3),half=radius*profile.edgeCoverage*.5f;
            float drop=PcgWorldTerrainGeometry.Surface(top)-origin.y;
            var builder=new JourneyArtGeometry.Builder();
            // A thin ice curtain on the real common hex edge, with fluted strips and a small frozen apron.
            for(int i=0;i<profile.ribbons;i++)
            {
                float left=Mathf.Lerp(-half,half,i/(float)profile.ribbons),right=Mathf.Lerp(-half,half,(i+1f)/profile.ribbons);
                float bulge=profile.iceThickness*(1+.35f*Mathf.Sin(i*2.4f));
                var a=side*left+Vector3.up*(drop+.025f)+flow*.025f;
                var b=side*left+Vector3.up*.025f+flow*bulge;
                var c=side*right+Vector3.up*.025f+flow*bulge;
                var d=side*right+Vector3.up*(drop+.025f)+flow*.025f;
                Color color=Color.Lerp(profile.ice,profile.snow,(i%3)*.18f);
                var middle=side*((left+right)*.5f)+flow*(bulge*2.2f)+Vector3.up*(drop*(.34f+(i%3)*.13f));
                builder.Triangle(a,b,middle,color);builder.Triangle(b,c,middle,Color.Lerp(color,profile.snow,.18f));
                builder.Triangle(c,d,middle,Color.Lerp(color,profile.ice,.5f));builder.Triangle(d,a,middle,Color.Lerp(color,profile.snow,.3f));
                // Top ice lip and a faceted foot remain within the two verified wet cells.
                var ta=a-flow*profile.iceThickness;var td=d-flow*profile.iceThickness;
                builder.Triangle(ta,a,d,profile.snow);builder.Triangle(ta,d,td,profile.snow);
                var tip=side*((left+right)*.5f)+flow*(radius*profile.apronReach*(.65f+(i%3)*.16f))+Vector3.up*.025f;
                var crest=side*((left+right)*.5f)+flow*(radius*profile.apronReach*.5f)+Vector3.up*(.12f+(i%3)*.06f);
                builder.Triangle(b,tip,crest,Color.Lerp(color,profile.snow,.6f));builder.Triangle(tip,c,crest,color);builder.Triangle(c,b,crest,profile.snow);
            }
            for(int i=0;i<=profile.ribbons;i++)
            {
                float x=Mathf.Lerp(-half,half,i/(float)profile.ribbons);
                float end=drop*(.48f+(i%3)*.12f);
                float width=profile.iceThickness*(.3f+(i%2)*.22f);
                var a=side*x+flow*.06f+Vector3.up*(drop-.04f);
                var tip=side*x+flow*(profile.iceThickness*1.5f)+Vector3.up*end;
                builder.Triangle(a-side*width,tip,a+flow*width,profile.snow);
                builder.Triangle(a+flow*width,tip,a+side*width,Color.Lerp(profile.ice,profile.snow,.45f));
            }
            return builder.Mesh(site.id);
        }
    }
}
