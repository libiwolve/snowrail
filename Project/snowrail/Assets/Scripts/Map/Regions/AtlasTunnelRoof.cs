using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Restore whole outer hexes within the existing cell footprint. Only cells over
    // the bore need straight portal cuts, so the approach remains open to trains.
    public static class AtlasTunnelRoof
    {
        public static void RestoreHexEdges(AtlasRailTunnel tunnel,float radius){
            var axis=tunnel.end-tunnel.start;axis.y=0;axis.Normalize();
            var right=Vector3.Cross(Vector3.up,axis);
            foreach(var cap in tunnel.caps){
                var polygon=new List<Vector3>();
                for(int k=0;k<6;k++){
                    float angle=(30+k*60)*Mathf.Deg2Rad;
                    polygon.Add(cap.center+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius);
                }
                float across=Mathf.Abs(Vector3.Dot(cap.center-tunnel.start,right));
                if(across-radius<tunnel.halfWidth+.55f){
                    polygon=Clip(polygon,tunnel.start,-axis);
                    polygon=Clip(polygon,tunnel.end,axis);
                }
                cap.outline=polygon.ToArray();
            }
        }
        static List<Vector3> Clip(List<Vector3> polygon,Vector3 point,Vector3 normal){
            var result=new List<Vector3>();
            for(int i=0;i<polygon.Count;i++){
                var a=polygon[i];var b=polygon[(i+1)%polygon.Count];
                float da=Vector3.Dot(a-point,normal),db=Vector3.Dot(b-point,normal);
                if(da<=0)result.Add(a);
                if((da<=0)!=(db<=0))result.Add(Vector3.Lerp(a,b,da/(da-db)));
            }
            return result;
        }
    }
}
