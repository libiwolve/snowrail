using System;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    // Surface-only layers on existing tall dry hex faces. They do not change cliff shape or height.
    public static class AtlasRockLayersView
    {
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,RegionAtlasField field,Transform root){
            var task=BuildIncremental(plan,p,data,field,root);while(task.MoveNext()){}
        }
        public static IEnumerator BuildIncremental(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,RegionAtlasField field,Transform root){
            var cfg=p.rockLayers;if(!cfg||!cfg.enabledLayer)yield break;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var dark=new AtlasMesh();var light=new AtlasMesh();float r=plan.hexRadius;
            foreach(var c in data.cells){
                if(timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
                if(c.water||c.sanctuaryRidge||c.sanctuaryRoad||!string.IsNullOrEmpty(c.siteId)||!string.IsNullOrEmpty(c.traceId)||
                    !string.IsNullOrEmpty(c.impactId)||!string.IsNullOrEmpty(c.reportId)||!string.IsNullOrEmpty(c.routeDamageId)||
                    !string.IsNullOrEmpty(c.sanctuaryId))continue;
                var pos=plan.CellPosition(data.index,c.column,c.row,c.groundHeight);
                if(AtlasTunnels.GroundForMesh(plan,data.index,c.column,c.row,c.groundHeight)!=c.groundHeight)continue;
                bool? glacier=null;
                for(int k=0;k<6;k++){
                    Vector3 Corner(int j){float a=(30+j*60)*Mathf.Deg2Rad;return pos+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*r;}
                    var a=Corner(k);var b=Corner(k+1);var outside=(a+b)*.5f-pos;outside.y=0;outside.Normalize();
                    var sample=pos+outside*Mathf.Sqrt(3)*r;
                    if(!plan.Coordinates(sample,out int ri,out int x,out int z))continue;
                    var n=ri==data.index?data.cells[z*plan.cellColumns+x]:field.Sample(ri,x,z);
                    float bottom=AtlasTunnels.GroundForMesh(plan,ri,x,z,n.groundHeight),top=c.groundHeight;
                    if(n.water||top-bottom<cfg.minimumFace||bottom!=n.groundHeight)continue;
                    if(!glacier.HasValue)glacier=AtlasGlacierView.At(plan,p,data,field,c);
                    if(glacier.Value)continue;
                    a+=outside*.007f;b+=outside*.007f;var middle=(a+b)*.5f;
                    float Wave(Vector3 q)=>cfg.waviness*(Mathf.Sin(q.x*.055f+plan.seed%31)+.5f*Mathf.Sin(q.z*.083f));
                    float wa=Wave(a),wb=Wave(b);
                    int first=Mathf.FloorToInt((bottom-Mathf.Max(wa,wb)-.4f)/cfg.spacing),last=Mathf.CeilToInt((top-Mathf.Min(wa,wb))/cfg.spacing);
                    for(int layer=first;layer<=last;layer++){
                        if(Mathf.PerlinNoise(middle.x/8+plan.seed%97+layer*.17f,middle.z/8+layer*.31f)>cfg.continuity)continue;
                        float y=layer*cfg.spacing,thick=cfg.thickness*(.75f+.25f*Mathf.Sin(layer*3.1f+middle.x*.19f));
                        Band(dark,y+wa,y+wb,thick);
                        Band(light,y+wa+thick+.045f,y+wb+thick+.045f,.045f);
                    }
                    void Band(AtlasMesh mesh,float ya,float yb,float width){
                        var poly=new List<Vector3>{new Vector3(a.x,ya,a.z),new Vector3(a.x,ya+width,a.z),
                            new Vector3(b.x,yb+width,b.z),new Vector3(b.x,yb,b.z)};
                        poly=Clip(poly,bottom+.06f,true);poly=Clip(poly,top-.12f,false);
                        for(int j=2;j<poly.Count;j++)mesh.Triangle(poly[0],poly[j-1],poly[j]);
                    }
                }
            }
            dark.Build("裸露岩壁 · 深色断层纹",root,cfg.darkLayer);
            light.Build("裸露岩壁 · 浅色薄层",root,cfg.lightLayer);
        }
        static List<Vector3> Clip(List<Vector3> polygon,float level,bool above){
            var output=new List<Vector3>();if(polygon.Count==0)return output;
            var a=polygon[polygon.Count-1];float da=(a.y-level)*(above?1:-1);
            foreach(var b in polygon){float db=(b.y-level)*(above?1:-1);
                if((da>=0)!=(db>=0))output.Add(Vector3.LerpUnclamped(a,b,da/(da-db)));
                if(db>=0)output.Add(b);a=b;da=db;
            }return output;
        }
    }
}
