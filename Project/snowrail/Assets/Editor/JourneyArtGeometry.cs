using System;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    /// <summary>Low-cost review art, deliberately separate from the world's authoritative PCG.</summary>
    public static class JourneyArtGeometry
    {
        internal sealed class Builder
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Color32> colors = new List<Color32>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> triangles = new List<int>();
            public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
            {
                int start = vertices.Count;
                vertices.AddRange(new[] { a, b, c });
                for (int i = 0; i < 3; i++) { colors.Add(color); uv.Add(Vector2.zero); triangles.Add(start + i); }
            }
            readonly List<Vector2> sizes = new List<Vector2>();
            public void Proxy(Vector4 tree, int variant,int palette=0)
            {
                for (int mode=0;mode<2;mode++)
                {
                    int start=vertices.Count;
                    foreach (var corner in new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)})
                    {
                        vertices.Add(new Vector3(tree.x,tree.y,tree.z));uv.Add(corner);
                        colors.Add(new Color32((byte)(mode*255),(byte)variant,(byte)(255-palette),255));
                        sizes.Add(new Vector2(tree.w*.72f,tree.w));
                    }
                    triangles.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
                }
            }
            public void Beam(Vector3 a,Vector3 b,float radius,Color color)
            {
                Vector3 axis=(b-a).normalized;
                Vector3 u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized*radius;
                Vector3 v=Vector3.Cross(axis,u).normalized*radius;
                for(int side=0;side<5;side++)
                {
                    float angle=side*Mathf.PI*2/5,next=(side+1)*Mathf.PI*2/5;
                    Vector3 p=u*Mathf.Cos(angle)+v*Mathf.Sin(angle),q=u*Mathf.Cos(next)+v*Mathf.Sin(next);
                    Triangle(a+p,b+q,a+q,color);Triangle(a+p,b+p,b+q,color);
                }
            }
            public Mesh Mesh(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0,uv); mesh.SetTriangles(triangles,0);
                if(sizes.Count==vertices.Count && sizes.Count>0)mesh.SetUVs(1,sizes);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                if(sizes.Count>0){var bounds=mesh.bounds;bounds.Expand(24);mesh.bounds=bounds;}
                return mesh;
            }
        }

        public static Mesh Terrain(JourneyArtProfile p, float x, float z, string name)
        {
            if(p.hexSteps)return HexTerrain(p,x,z,name);
            var b = new Builder(); int count = Mathf.CeilToInt(p.chunkSize / p.terrainStep);
            float step = p.chunkSize / count;
            for (int i = 0; i < count; i++) for (int j = 0; j < count; j++)
            {
                float px = x + i * step, pz = z + j * step;
                var a = new Vector3(px, p.Height(px,pz), pz);
                var c = new Vector3(px+step, p.Height(px+step,pz+step), pz+step);
                var d = new Vector3(px+step, p.Height(px+step,pz), pz);
                var e = new Vector3(px, p.Height(px,pz+step), pz+step);
                Color snow = Color.Lerp(new Color(.68f,.76f,.79f), new Color(.88f,.92f,.92f), Mathf.PerlinNoise(px*.013f,pz*.013f));
                float slope = Mathf.Max(Mathf.Abs(a.y-c.y),Mathf.Abs(d.y-e.y))/step;
                Color color = Color.Lerp(snow,new Color(.35f,.41f,.44f),Mathf.Clamp01((slope-.3f)*1.5f));
                b.Triangle(a,e,c,color); b.Triangle(a,c,d,color);
            }
            return b.Mesh(name);
        }

        static Mesh HexTerrain(JourneyArtProfile p,float x,float z,string name)
        {
            var b=new Builder();float radius=p.terrainStep/Mathf.Sqrt(3),rowHeight=radius*1.5f;
            for(int row=Mathf.CeilToInt(z/rowHeight);row*rowHeight<z+p.chunkSize;row++)
            {
                float offset=(row&1)*.5f;
                for(int col=Mathf.CeilToInt(x/p.terrainStep-offset);(col+offset)*p.terrainStep<x+p.chunkSize;col++)
                {
                    float px=(col+offset)*p.terrainStep,pz=row*rowHeight;
                    float h=p.HexHeight(px,pz);
                    var center=new Vector3(px,h,pz);
                    Color snow=Color.Lerp(new Color(.74f,.80f,.82f),new Color(.87f,.91f,.91f),Mathf.PerlinNoise(px*.013f,pz*.013f));
                    float slope=Mathf.Abs(p.Height(px+4,pz)-p.Height(px-4,pz))/8;
                    float dz=(p.Height(px,pz+4)-p.Height(px,pz-4))/8;
                    var macroNormal=new Vector3(-(p.Height(px+4,pz)-p.Height(px-4,pz))/8,1,-dz).normalized;
                    float ridgeShade=.52f+.48f*Mathf.Clamp01(Vector3.Dot(macroNormal,new Vector3(-.35f,.8f,-.45f).normalized));
                    float rock=Mathf.Clamp01((slope-.35f)*1.3f+Mathf.Max(0,h-35)*.003f);
                    Color cap=Color.Lerp(snow,new Color(.34f,.42f,.45f),rock)*ridgeShade;
                    for(int side=0;side<6;side++)
                    {
                        float a=(30+side*60)*Mathf.Deg2Rad,next=(90+side*60)*Mathf.Deg2Rad;
                        var u=center+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);
                        var v=center+new Vector3(Mathf.Cos(next)*radius,0,Mathf.Sin(next)*radius);
                        b.Triangle(center,v,u,cap);
                        float normal=(60+side*60)*Mathf.Deg2Rad;
                        float neighbor=p.HexHeight(px+Mathf.Cos(normal)*p.terrainStep,pz+Mathf.Sin(normal)*p.terrainStep);
                        if(neighbor>=h-.01f)continue;
                        var lowerU=new Vector3(u.x,neighbor,u.z);var lowerV=new Vector3(v.x,neighbor,v.z);
                        b.Triangle(u,v,lowerV,cap*.80f);b.Triangle(u,lowerV,lowerU,cap*.80f);
                    }
                }
            }
            return b.Mesh(name);
        }

        public static List<Vector4> Trees(JourneyArtProfile p, float x, float z, int id)
        {
            var random = new System.Random(p.seed + id * 7919);
            var result = new List<Vector4>();
            for (float dx = p.treeSpacing*.5f; dx < p.chunkSize; dx += p.treeSpacing)
            for (float dz = p.treeSpacing*.5f; dz < p.chunkSize; dz += p.treeSpacing)
            {
                float px=x+dx+((float)random.NextDouble()-.5f)*p.treeSpacing*.8f;
                float pz=z+dz+((float)random.NextDouble()-.5f)*p.treeSpacing*.8f;
                if (random.NextDouble() > p.ForestDensity(px,pz)) continue;
                if (Vector2.Distance(new Vector2(px,pz),p.surveyAnchors[0]) < 32 ||
                    Vector2.Distance(new Vector2(px,pz),p.surveyAnchors[p.surveyAnchors.Length-1]) < 32) continue;
                if(p.dressing && !p.dressing.IsClear(new Vector2(px,pz),18))continue;
                // The survey eye is a separate review tool: keep only its narrow passage clear.
                bool onSurvey=false;
                for(int segment=1;segment<p.surveyAnchors.Length;segment++)
                {
                    var a=p.surveyAnchors[segment-1];var line=p.surveyAnchors[segment]-a;
                    float t=Mathf.Clamp01(Vector2.Dot(new Vector2(px,pz)-a,line)/line.sqrMagnitude);
                    if(Vector2.Distance(new Vector2(px,pz),a+line*t)<2.5f){onSurvey=true;break;}
                }
                if(onSurvey)continue;
                result.Add(new Vector4(px,p.SurfaceHeight(px,pz),pz,p.treeHeight*(.7f+(float)random.NextDouble()*.6f)));
            }
            return result;
        }

        public static int Variant(Vector4 tree)
        {
            float v=Mathf.Repeat(tree.x*.173f+tree.z*.317f,1);
            return v<.15f?2:v<.58f?1:0;
        }
        public static Mesh Forest(List<Vector4> trees, string name)
        {
            var b = new Builder();
            foreach (var tree in trees) Tree(b,tree,Variant(tree));
            return b.Mesh(name);
        }
        public static Mesh TreeModel(int variant,string name)
        {
            var b=new Builder();Tree(b,new Vector4(0,0,0,4),variant);return b.Mesh(name);
        }
        static void Tree(Builder b,Vector4 tree,int variant)
        {
            Vector3 origin=new Vector3(tree.x,tree.y-.06f,tree.z);
            float h=tree.w,phase=Mathf.Repeat(tree.x*.13f+tree.z*.19f,6.28f);
            Color bark=new Color(.26f,.23f,.20f);
            b.Beam(origin,origin+Vector3.up*h*(variant==2?.95f:.9f),h*.028f,bark);
            if(variant==2)
            {
                for(int i=0;i<7;i++)
                {
                    float angle=phase+i*2.4f,y=h*(.3f+i*.075f);
                    Vector3 from=origin+Vector3.up*y;
                    Vector3 to=from+new Vector3(Mathf.Cos(angle)*h*.22f,h*.13f,Mathf.Sin(angle)*h*.22f);
                    b.Beam(from,to,h*.012f,bark);
                }
                return;
            }
            for(int tier=0;tier<4;tier++)
            {
                float bottom=h*(.15f+tier*.18f),top=bottom+h*.30f,radius=h*(.32f-tier*.065f);
                Color green=Color.Lerp(new Color(.13f,.24f,.22f),new Color(.23f,.34f,.28f),Mathf.Repeat(tree.x*.17f+tree.z*.3f,1));
                for(int side=0;side<7;side++)
                {
                    float a=side*Mathf.PI*2/7+phase,next=(side+1)*Mathf.PI*2/7+phase;
                    float ra=radius*(.88f+.12f*Mathf.Sin(side*2.1f+tier)),rb=radius*(.88f+.12f*Mathf.Sin((side+1)*2.1f+tier));
                    Vector3 u=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)),v=new Vector3(Mathf.Cos(next),0,Mathf.Sin(next));
                    Vector3 p0=origin+Vector3.up*bottom+u*ra,p1=origin+Vector3.up*bottom+v*rb;
                    Vector3 p2=origin+Vector3.up*top+v*radius*.16f,p3=origin+Vector3.up*top+u*radius*.16f;
                    b.Triangle(p0,p2,p1,green);b.Triangle(p0,p3,p2,green);
                    b.Triangle(origin+Vector3.up*top,p2,p3,green);
                    if(variant==1 && side%3!=1)
                    {
                        Vector3 q0=Vector3.Lerp(p0,p3,.54f)+Vector3.up*.018f,q1=Vector3.Lerp(p1,p2,.54f)+Vector3.up*.018f;
                        Color snow=new Color(.79f,.85f,.84f);
                        b.Triangle(q0,p2+Vector3.up*.02f,q1,snow);b.Triangle(q0,p3+Vector3.up*.02f,p2+Vector3.up*.02f,snow);
                    }
                }
            }
        }
        public static Mesh Overview(List<Vector4> trees, JourneyArtProfile p, string name)
        {
            var b=new Builder();foreach(var t in trees)b.Proxy(t,Variant(t));return b.Mesh(name);
        }
    }
}

