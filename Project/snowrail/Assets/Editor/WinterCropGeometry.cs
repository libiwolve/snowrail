using System;
using UnityEngine;

namespace Snowrail.ArtTools
{
    // One deterministic source mesh per crop; the saved greenhouse prefab owns its placement.
    internal static class WinterCropGeometry
    {
        public static JourneyArtGeometry.Builder Build(bool wheat)
        {
            var b=new JourneyArtGeometry.Builder();var random=new System.Random(wheat?12051:12052);
            float Next(float a,float z)=>Mathf.Lerp(a,z,(float)random.NextDouble());
            for(float z=-4;z<=4;z+=wheat?.58f:.78f)
            for(float x=-4.4f;x<=4.4f;x+=wheat?.48f:.68f)
            {
                if(x*x+z*z>20||Mathf.Abs(x)<.65f)continue;
                var p=new Vector3(x+Next(-.06f,.06f),.16f,z+Next(-.06f,.06f));
                float yaw=Next(0,360);
                if(wheat)
                {
                    for(int stem=0;stem<3;stem++)
                    {
                        var rotation=Quaternion.Euler(0,yaw+stem*117,0);float height=Next(.68f,1.02f);
                        var basePoint=p+rotation*new Vector3(.075f,0,0);
                        var tip=basePoint+rotation*new Vector3(.10f,height,.025f);
                        b.Beam(basePoint,tip,.012f,Color.white);
                        for(int leaf=0;leaf<2;leaf++)
                        {
                            var at=Vector3.Lerp(basePoint,tip,.28f+leaf*.28f);
                            var end=at+rotation*new Vector3(leaf==0?.23f:-.24f,.13f,.03f);
                            Leaf(b,at,end,.024f);
                        }
                        // Paired grains taper to a point, readable as an ear rather than a square flag.
                        var axis=(tip-basePoint).normalized;var side=rotation*Vector3.right;
                        for(int pair=0;pair<4;pair++)
                        {
                            var at=tip+axis*(pair*.046f);float width=.043f-pair*.005f;
                            Grain(b,at-side*width,axis,side,.033f,.065f);
                            Grain(b,at+side*width,axis,side,.033f,.065f);
                        }
                        b.Beam(tip,tip+axis*.23f,.006f,Color.white);
                    }
                }
                else
                {
                    for(int stem=0;stem<3;stem++)
                    {
                        var rotation=Quaternion.Euler(0,yaw+stem*120,0);
                        var end=p+rotation*new Vector3(.26f,Next(.29f,.43f),.015f);
                        b.Beam(p,end,.014f,Color.white);
                        var axis=(end-p).normalized;var side=rotation*Vector3.forward;
                        for(int pair=0;pair<3;pair++)
                        {
                            var at=Vector3.Lerp(p,end,.35f+pair*.22f);
                            float length=.19f-pair*.021f;
                            Leaf(b,at,at+side*length+axis*.09f,.065f);
                            Leaf(b,at,at-side*length+axis*.10f,.065f);
                        }
                        Leaf(b,end-axis*.05f,end+axis*.16f,.072f);
                    }
                }
            }
            return b;
        }
        static void Leaf(JourneyArtGeometry.Builder b,Vector3 start,Vector3 end,float width)
        {
            var side=Vector3.Cross(end-start,Vector3.up).normalized*width;
            var mid=Vector3.Lerp(start,end,.48f);var ridge=mid+Vector3.up*.022f;
            // Up-facing folded leaf, with a six-point outline.
            TriangleUp(b,start,mid+side,ridge);TriangleUp(b,mid+side,end,ridge);
            TriangleUp(b,end,mid-side,ridge);TriangleUp(b,mid-side,start,ridge);
        }
        static void TriangleUp(JourneyArtGeometry.Builder b,Vector3 a,Vector3 c,Vector3 d)
        {
            if(Vector3.Cross(c-a,d-a).y<0)b.Triangle(a,d,c,Color.white);else b.Triangle(a,c,d,Color.white);
        }
        static void Grain(JourneyArtGeometry.Builder b,Vector3 at,Vector3 axis,Vector3 side,float width,float height)
        {
            var forward=Vector3.Cross(axis,side).normalized;var top=at+axis*height;var bottom=at-axis*.018f;
            var ring=new[]{at+side*width,at+forward*width*.6f,at-side*width,at-forward*width*.6f};
            for(int i=0;i<4;i++){int next=(i+1)%4;b.Triangle(ring[i],ring[next],top,Color.white);b.Triangle(ring[i],bottom,ring[next],Color.white);}
        }
    }
}
