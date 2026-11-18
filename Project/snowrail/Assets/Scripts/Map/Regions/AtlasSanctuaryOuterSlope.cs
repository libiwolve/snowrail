using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // A broken, broad mountain foot outside the original enclosure. Never lowers its defensive rim.
    internal static class AtlasSanctuaryOuterSlope
    {
        internal static void Apply(RegionAtlasPlan plan,RegionAtlasProfile profile,RegionAtlasField field,AtlasSanctuary site){
            var cfg=profile.sanctuary;if(cfg.outerSlopeRise<=0)return;
            plan.Coordinates(site.position,out int ri,out int col,out int row);
            int cq=col-(row-(row&1))/2,width=plan.cellColumns*plan.regionColumns;
            int span=cfg.outerRings+cfg.outerSlopeRings,crest=cfg.terraceRings+3;
            var heights=new SortedDictionary<int,float>();
            for(int i=0;i<site.modifiedCells.Length;i++)heights.Add(site.modifiedCells[i],site.heights[i]);
            var entrance=(site.approach-site.position);entrance.y=0;entrance.Normalize();
            for(int dr=-span;dr<=span;dr++)for(int dq=Mathf.Max(-span,-dr-span);dq<=Mathf.Min(span,-dr+span);dq++){
                int radius=Mathf.Max(Mathf.Abs(dq),Mathf.Abs(dr),Mathf.Abs(dq+dr));
                if(radius<=crest)continue; // Existing courtyard, enclosing ridge and sun aperture are unchanged.
                int r=row+dr,c=cq+dq+(r-(r&1))/2;
                if(c<1||r<1||c>=plan.cellColumns-1||r>=plan.cellRows-1)continue;
                int id=(plan.regions[ri].z*plan.cellRows+r)*width+plan.regions[ri].x*plan.cellColumns+c;
                var fact=field.Sample(ri,c,r);var p=plan.CellPosition(ri,c,r,fact.height);
                if(fact.water||!string.IsNullOrEmpty(fact.siteId)||!string.IsNullOrEmpty(fact.traceId)||
                    !string.IsNullOrEmpty(fact.reportId)||!string.IsNullOrEmpty(fact.impactId)||field.RailDistance(p)<8||plan.InRailGap(p))continue;
                var offset=p-site.position;offset.y=0;
                float forward=Vector3.Dot(offset,entrance),side=Vector3.Cross(offset,entrance).magnitude;
                // Leave the outward road corridor at its saved elevation, including beyond the old patch edge.
                float passage=forward>0?Mathf.SmoothStep(0,1,(side-3*plan.hexRadius)/(3*plan.hexRadius)):1;
                if(Array.BinarySearch(site.roadCells,id)>=0||passage<=0)continue;
                float angle=Mathf.Atan2(offset.z,offset.x);
                float phase=(plan.seed%97+site.natureCell%31)*.31f;
                float lobe=.5f+.5f*Mathf.Sin(angle*3+phase);
                float reach=cfg.outerRings+cfg.outerSlopeRings*(.35f+.65f*lobe);
                float rise=Mathf.SmoothStep(0,1,(radius-crest)/2f);
                float fade=1-Mathf.SmoothStep(0,1,(radius-crest-2)/Mathf.Max(1,reach-crest-2));
                float local=.7f+.3f*Mathf.PerlinNoise(p.x*.09f+13,p.z*.09f+plan.seed%71);
                float delta=cfg.outerSlopeRise*(.35f+.65f*lobe)*rise*fade*passage*local;
                if(delta<.08f)continue;
                float old=heights.TryGetValue(id,out float saved)?saved:fact.height;
                float y=Mathf.Max(old,fact.height+Mathf.Min(delta,cfg.maximumEarthwork));
                if(y<=old+.001f)continue;
                // Retain the existing authored sunlight corridor; exterior decoration must not block it.
                var ray=site.position+Vector3.up*.6f;var sun=site.sunlightDirection;
                float horizontal=sun.x*sun.x+sun.z*sun.z;
                if(horizontal>.0001f){
                    float t=((p.x-ray.x)*sun.x+(p.z-ray.z)*sun.z)/horizontal;
                    if(t>0){var at=ray+sun*t;
                        if(AtlasTracePlanner.Horizontal(at,p)<plan.hexRadius*1.2f&&y>at.y-.1f)continue;
                    }
                }
                heights[id]=y;site.maximumEarthwork=Mathf.Max(site.maximumEarthwork,Mathf.Abs(y-fact.height));
            }
            site.modifiedCells=heights.Keys.ToArray();site.heights=heights.Values.ToArray();
        }
    }
}
