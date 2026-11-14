using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Snowrail.ArtTools
{
    public static class PcgRailFootprintValidation
    {
        public static void Run()
        {
            const string output="Library/P1FootprintValidation";Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode)throw new Exception("Use the independent validation project.");
                var random=new System.Random(43819);int conservativeContacts=0;
                for(int i=0;i<10000;i++)
                {
                    float angle=(float)random.NextDouble()*Mathf.PI*2;
                    var side=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                    var center=new Vector2((float)random.NextDouble()*8-4,(float)random.NextDouble()*8-4);
                    float width=.05f+(float)random.NextDouble()*2,depth=.02f+(float)random.NextDouble();
                    bool actual=PcgRailFootprint.Overlaps(center,side,width,depth,1);
                    var forward=new Vector2(-side.y,side.x);
                    var polygon=new[]{-side*width-forward*depth,side*width-forward*depth,side*width+forward*depth,-side*width+forward*depth};
                    bool polygonActual=PcgRailFootprint.OverlapsConvex(polygon,center,1);
                    if(actual!=polygonActual)throw new Exception("General polygon differs from rectangle footprint: "+i);
                    bool expected=ClippedHex(center,side,width,depth).Count>0;
                    bool conservative=actual&&!expected&&ClippedHex(center,side,width+.00002f,depth+.00002f).Count>0;
                    if(conservative)conservativeContacts++;
                    else if(actual!=expected)throw new Exception($"SAT differs from independent polygon clipping outside contact tolerance: case {i}, actual={actual}, expected={expected}, center={center.ToString("R")}, side={side.ToString("R")}, width={width:R}, depth={depth:R}");
                    // A roadbed footprint may be a tapering/skew quadrilateral, not a rectangle.
                    polygon[2]+=side*(width*.2f);polygon[3]+=side*(width*.5f);
                    bool quad=PcgRailFootprint.OverlapsConvex(polygon,center,1),clipped=ClipToPolygon(center,polygon,0).Count>0;
                    if(quad&&!clipped&&ClipToPolygon(center,polygon,.00002f).Count>0)conservativeContacts++;
                    else if(quad!=clipped)throw new Exception("Skew polygon intersection differs from clipping: "+i);
                }
                // Contact must conservatively count as an occupied footprint; a visible gap must not.
                float edge=Mathf.Sqrt(3)*.5f+.65f;
                if(!PcgRailFootprint.Overlaps(new Vector2(edge,0),Vector2.right,.65f,.2f,1) ||
                    PcgRailFootprint.Overlaps(new Vector2(edge+.001f,0),Vector2.right,.65f,.2f,1))throw new Exception("Contact/gap regression.");
                if(PcgEngineeringForestClearance.TriangleDistanceSquared(new Vector2(-1,-1),new Vector2(1,-1),new Vector2(0,1))!=0 ||
                    Mathf.Abs(PcgEngineeringForestClearance.TriangleDistanceSquared(new Vector2(1,-1),new Vector2(1,1),new Vector2(2,0))-1)>.00001f ||
                    Mathf.Abs(PcgEngineeringForestClearance.TriangleDistanceSquared(new Vector2(1,0),new Vector2(2,0),new Vector2(3,0))-1)>.00001f)
                    throw new Exception("Forest-to-geometry interior, exterior or degenerate-triangle regression.");
                File.WriteAllText(output+"/verified.txt",$"PASS: 10000 rotated/thin rectangles and 10000 skew/taper quadrilaterals versus independent polygon clipping; touching and separated edge cases. Conservative contact cases within 0.00002 expanded bounds: {conservativeContacts}. No actual intersection may be missed. Actual map broad phase is the existing PcgFootprintCells.Cover.\n");
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
        static List<Vector2> ClipToPolygon(Vector2 center,Vector2[] boundary,float tolerance)
        {
            var polygon=new List<Vector2>();
            for(int i=0;i<6;i++){float a=(30+60*i)*Mathf.Deg2Rad;polygon.Add(center+new Vector2(Mathf.Cos(a),Mathf.Sin(a)));}
            for(int edge=0;edge<boundary.Length;edge++)
            {
                var origin=boundary[edge];var d=(boundary[(edge+1)%boundary.Length]-origin).normalized;
                var next=new List<Vector2>();
                for(int i=0;i<polygon.Count;i++)
                {
                    var a=polygon[i];var b=polygon[(i+1)%polygon.Count];var pa=a-origin;var pb=b-origin;
                    float da=d.x*pa.y-d.y*pa.x+tolerance,db=d.x*pb.y-d.y*pb.x+tolerance;
                    if(da>=0)next.Add(a);
                    if((da<0&&db>0)||(da>0&&db<0))next.Add(Vector2.LerpUnclamped(a,b,da/(da-db)));
                }
                polygon=next;
            }
            return polygon;
        }
        static List<Vector2> ClippedHex(Vector2 delta,Vector2 side,float width,float depth)
        {
            var forward=new Vector2(-side.y,side.x);var polygon=new List<Vector2>();
            for(int i=0;i<6;i++)
            {
                float angle=(30+60*i)*Mathf.Deg2Rad;var point=delta+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                polygon.Add(new Vector2(Vector2.Dot(point,side),Vector2.Dot(point,forward)));
            }
            foreach(var plane in new[]{new Vector3(1,0,width),new Vector3(-1,0,width),new Vector3(0,1,depth),new Vector3(0,-1,depth)})
            {
                var next=new List<Vector2>();
                for(int i=0;i<polygon.Count;i++)
                {
                    var a=polygon[i];var b=polygon[(i+1)%polygon.Count];
                    float da=a.x*plane.x+a.y*plane.y-plane.z,db=b.x*plane.x+b.y*plane.y-plane.z;
                    if(da<=0)next.Add(a);
                    if((da<0&&db>0)||(da>0&&db<0))next.Add(Vector2.LerpUnclamped(a,b,da/(da-db)));
                }
                polygon=next;
            }
            return polygon;
        }
    }
}
