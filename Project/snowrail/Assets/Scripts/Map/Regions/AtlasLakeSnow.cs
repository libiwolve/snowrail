using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Sample the same wind field on both sides of a hex edge and clip at the snow line.
    public static class AtlasLakeSnow
    {
        public static void Add(AtlasMesh target,Vector3 center,Vector3[] corners,AtlasSceneryProfile s,int seed)
        {
            float a=s.snowBearing*Mathf.Deg2Rad;
            var along=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
            var across=new Vector2(-along.y,along.x);
            float Value(Vector3 p){
                var xz=new Vector2(p.x,p.z);
                float u=Vector2.Dot(xz,along)/s.snowBandLength+(seed&255)*.31f;
                float v=Vector2.Dot(xz,across)/s.snowBandWidth+((seed>>8)&255)*.17f;
                float bend=Mathf.PerlinNoise(u*.9f+23,v*.15f+51);
                return Mathf.PerlinNoise(u+13,v*.67f+bend*1.6f+31)-s.snowThreshold;
            }
            var lift=Vector3.up*.018f;float mid=Value(center),prev=Value(corners[0]);
            for(int i=0;i<6;i++){
                var next=corners[(i+1)%6];float n=Value(next);
                Clip(target,center+lift,next+lift,corners[i]+lift,mid,n,prev);prev=n;
            }
        }
        static void Clip(AtlasMesh m,Vector3 a,Vector3 b,Vector3 c,float x,float y,float z)
        {
            bool i=x>=0,j=y>=0,k=z>=0;
            if(i==j&&j==k){if(i)m.Triangle(a,b,c);return;}
            // Rotate the odd vertex into A; preserve the upward winding.
            if(i==j){Clip(m,c,a,b,z,x,y);return;}
            if(i==k){Clip(m,b,c,a,y,z,x);return;}
            var ab=Vector3.Lerp(a,b,x/(x-y));var ac=Vector3.Lerp(a,c,x/(x-z));
            if(i)m.Triangle(a,ab,ac);
            else m.Quad(ab,b,c,ac);
        }
    }
}
