using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Replace only the local near-reversal lead. Two tangent circles and their common
    // straight keep finite radius at both ends, even when coarse pathfinding doubles back.
    public static class AtlasStationArc
    {
        static Vector2 XZ(Vector3 p)=>new Vector2(p.x,p.z);
        static Vector2 Left(Vector2 v)=>new Vector2(-v.y,v.x);
        static Vector2 Rotate(Vector2 v,float a)=>new Vector2(v.x*Mathf.Cos(a)-v.y*Mathf.Sin(a),v.x*Mathf.Sin(a)+v.y*Mathf.Cos(a));
        static float Sweep(Vector2 a,Vector2 b,int side){
            float v=side*Mathf.Atan2(a.x*b.y-a.y*b.x,Vector2.Dot(a,b));
            return Mathf.Abs(v)<.00001f?0:Mathf.Repeat(v,2*Mathf.PI);
        }
        public static Vector3[] Fit(RegionAtlasPlan plan,RegionRouteRules rules,Vector3[] guide,Vector3 outgoing,Vector3 arriving){
            var a=XZ(guide[0]);var b=XZ(guide[guide.Length-1]);var u=XZ(outgoing).normalized;var v=XZ(arriving).normalized;
            var lead=rules.stationLeadLength;float guideLength=RegionAtlasPlan.Length(guide),best=float.PositiveInfinity;Vector3[] winner=null;
            foreach(float radius in new[]{rules.minimumStationRadius,rules.minimumStationRadius*1.5f,rules.minimumStationRadius*2})
            foreach(int s in new[]{-1,1})foreach(int t in new[]{-1,1}){
                Vector2 p=a+u*lead,q=b-v*lead,c=p+s*radius*Left(u),e=q+t*radius*Left(v),delta=e-c;
                if(delta.magnitude<.001f||Mathf.Abs((t-s)*radius)>=delta.magnitude)continue;
                var dir=Rotate(delta.normalized,-Mathf.Asin((t-s)*radius/delta.magnitude));
                var first=c-s*radius*Left(dir);var last=e-t*radius*Left(dir);
                float arc1=Sweep(p-c,first-c,s),arc2=Sweep(last-e,q-e,t),straight=Vector2.Distance(first,last);
                if(arc1>1.6f*Mathf.PI||arc2>1.6f*Mathf.PI)continue;
                float length=2*lead+radius*(arc1+arc2)+straight;
                var points=new List<Vector3>{guide[0]};float cost=length,distance=0;bool valid=true;
                Add(lead,f=>Vector2.Lerp(a,p,f));
                Add(arc1*radius,f=>c+Rotate(p-c,s*f*arc1));
                Add(straight,f=>Vector2.Lerp(first,last,f));
                Add(arc2*radius,f=>e+Rotate(last-e,t*f*arc2));
                Add(lead,f=>Vector2.Lerp(q,b,f));
                if(valid&&cost<best){points[points.Count-1]=guide[guide.Length-1];winner=points.ToArray();best=cost;}
                void Add(float len,Func<float,Vector2> position){
                    if(!valid||len<.0001f)return;
                    int n=Mathf.CeilToInt(len/.45f);float step=len/n;
                    for(int i=1;i<=n;i++){
                        var flat=position(i/(float)n);float f=(distance+i*step)/length;
                        var old=AtlasRailGeometry.At(guide,guideLength*Mathf.Clamp01(f));
                        // Grade the new lead between its actual tie-in elevations. Copying the
                        // abandoned switchback's dips onto a shorter arc pitches adjacent cars together.
                        float height=Mathf.SmoothStep(guide[0].y,guide[guide.Length-1].y,f);
                        var point=new Vector3(flat.x,height,flat.y);
                        if(!plan.Coordinates(point,out _,out _,out _)||!AtlasTransportPlanner.ClearsSettlements(plan,points[points.Count-1],point)){valid=false;return;}
                        var cell=plan.nature.At(point);
                        cost+=step*(.12f*Vector2.Distance(flat,XZ(old))+.25f*Mathf.Abs(cell.bed-point.y)+(cell.Wet?3:0));
                        points.Add(point);
                    }
                    distance+=len;
                }
            }
            if(winner==null)throw new InvalidOperationException("局部站口没有满足弯曲半径和聚落净空的引线："+guide[0]+" → "+guide[guide.Length-1]);
            return winner;
        }
    }
}
