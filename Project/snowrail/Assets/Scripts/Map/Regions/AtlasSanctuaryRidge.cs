using System;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    public static class AtlasSanctuaryRidge
    {
        public static float Height(RegionAtlasPlan plan,AtlasSanctuaryProfile cfg,Vector3 center,Vector3 p,int radius,float floor,float original)
        {
            if(radius<=cfg.terraceRings)return floor;
            float crest=cfg.terraceRings+3;
            float variation=(Mathf.PerlinNoise(p.x*.13f+plan.seed%97,p.z*.13f)-.5f)*2*cfg.ridgeVariation;
            float peak=Mathf.Min(floor+cfg.ridgeRise+variation+Mathf.Max(0,original-floor)*.2f,original+cfg.maximumEarthwork);
            peak=Mathf.Max(floor+cfg.ridgeRise-2,peak);
            // Preserve the steep inner rim: a softer inner gradient could create a second walking entrance.
            if(radius<=crest)return Mathf.Max(original,Mathf.Lerp(floor,peak,(radius-cfg.terraceRings)/(crest-cfg.terraceRings)));
            float angle=Mathf.Atan2(p.z-center.z,p.x-center.x),phase=(plan.seed%97)*.17f;
            float lobe=Mathf.Clamp01(.5f+.30f*Mathf.Sin(angle*2+phase)+.20f*Mathf.Cos(angle*3-phase));
            float shift=cfg.ridgeStagger*(.25f+1.7f*lobe);
            // Broaden selected mountain shoulders outward, fading back to the original patch boundary.
            float taper=Mathf.Clamp01((radius-crest-shift)/Mathf.Max(.5f,cfg.outerRings-crest-shift));
            return Mathf.Lerp(Mathf.Max(original,peak),original,taper);
        }

        // Refit only an existing authored basin; preserve identity, floor, source water and the complete approach road.
        public static void Refit(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasSanctuary site)
        {
            var existing=plan.sanctuaries;
            try{
                plan.sanctuaries=existing.Where(s=>s!=site).ToArray();
                var field=new RegionAtlasField(plan,profile);var cfg=profile.sanctuary;
                plan.Coordinates(site.position,out int region,out int col,out int row);int cq=col-(row-(row&1))/2;
                int width=plan.regionColumns*plan.cellColumns;float maximum=0;
                for(int i=0;i<site.modifiedCells.Length;i++){
                    int id=site.modifiedCells[i],r=id/width-plan.regions[region].z*plan.cellRows,c=id%width-plan.regions[region].x*plan.cellColumns;
                    int dr=r-row,dq=c-(r-(r&1))/2-cq,radius=Mathf.Max(Mathf.Abs(dq),Mathf.Abs(dr),Mathf.Abs(dq+dr));
                    var fact=field.Sample(region,c,r);var p=plan.CellPosition(region,c,r,fact.height);
                    if(radius<=cfg.outerRings&&Array.BinarySearch(site.interiorCells,id)<0&&Array.BinarySearch(site.roadCells,id)<0)
                        site.heights[i]=Height(plan,cfg,site.position,p,radius,site.position.y,fact.height);
                    maximum=Mathf.Max(maximum,Mathf.Abs(site.heights[i]-fact.height));
                }
                site.maximumEarthwork=maximum;AtlasSanctuaryOuterSlope.Apply(plan,profile,field,site);
                if(site.maximumEarthwork>cfg.maximumEarthwork+.001f)throw new InvalidOperationException("山脊错位超出原土方限制。");
            }finally{plan.sanctuaries=existing;}
        }
    }
}
