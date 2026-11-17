using UnityEngine;

namespace Snowrail.ArtTools
{
    // Snow held at the cold eaves. The warm crown and the middle of the panes stay clear.
    internal static class WinterGreenhouseSnow
    {
        public static JourneyArtGeometry.Builder Build(bool wheat)
        {
            var mesh=new JourneyArtGeometry.Builder();
            Vector3 Corner(int k)=>new Vector3(Mathf.Cos(k*Mathf.PI/3)*5.8f,2.62f,Mathf.Sin(k*Mathf.PI/3)*5.8f);
            for(int k=0;k<6;k++){
                var a=Corner(k);var b=Corner((k+1)%6);
                if(k%2==0)mesh.Beam(a+Vector3.up*.06f,b+Vector3.up*.06f,.12f,Color.white);
                // Unequal lengths: stronger on the two lee faces, broken patches elsewhere.
                float reach=k==1||k==2?.42f:k==0?.27f:k==3?.20f:.11f;
                float start=(k%2==0?.045f:.14f)+(wheat?.02f:0),end=k==4?.66f:.95f;
                Vector3 Roof(float along,float inset,float lift)=>Vector3.Lerp(Vector3.Lerp(a,b,along),Vector3.up*4,inset)+Vector3.up*lift;
                var lip=Roof(start,0,.04f);var inner=Roof(start,.014f,.04f);
                float[] distances={.74f,.58f,1,.65f,.88f,.04f};
                for(int n=1;n<=distances.Length;n++){
                    float along=Mathf.Lerp(start,end,n/(float)distances.Length);
                    float inset=reach*distances[n-1]*(wheat?.91f:1f);
                    var nextLip=Roof(along,0,.04f);var nextInner=Roof(along,inset,.055f);
                    mesh.Triangle(lip,inner,nextInner,Color.white);mesh.Triangle(lip,nextInner,nextLip,Color.white);
                    lip=nextLip;inner=nextInner;
                }
            }
            return mesh;
        }
    }
}
