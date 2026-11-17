using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    internal static class CoalYardGeometry
    {
        public static void Heap(AtlasMesh mesh,Vector3 p,float radius,float height)
        {
            // Uneven shoulders and a broken crown replace the single pyramid peak.
            float phase=Mathf.Repeat(p.x*1.73f+p.z*.91f,Mathf.PI*2);
            var foot=new Vector3[6];var shoulder=new Vector3[6];var crown=new Vector3[6];
            for(int k=0;k<6;k++){
                float a=phase+k*Mathf.PI/3;
                var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                float noise=Mathf.Repeat(Mathf.Abs(p.x*.37f+p.z*.69f+k*.618f),1);
                foot[k]=p+d*radius*(.87f+.13f*noise);
                shoulder[k]=p+d*radius*(.53f+.17f*noise)+Vector3.up*height*(.39f+.22f*noise);
                crown[k]=p+d*radius*(.17f+.12f*noise)+Vector3.up*height*(.79f+.18f*noise);
            }
            var top=p+Vector3.up*height;
            for(int k=0;k<6;k++){
                int j=(k+1)%6;
                mesh.Quad(foot[k],shoulder[k],shoulder[j],foot[j]);
                mesh.Quad(shoulder[k],crown[k],crown[j],shoulder[j]);
                mesh.Triangle(top,crown[j],crown[k]);
            }
        }
        public static void Cart(AtlasMesh steel,AtlasMesh coal,Vector3 p)
        {
            // Four flanged wheels sit on the original mine rails; the tram remains a static prop.
            foreach(float z in new[]{-.43f,.43f}){
                Beam(steel,p+new Vector3(-.49f,-.22f,z),p+new Vector3(.49f,-.22f,z),.075f);
                foreach(float x in new[]{-.42f,.42f}){
                    Wheel(p+new Vector3(x,-.22f,z),.18f,.095f);
                    Wheel(p+new Vector3(x+Mathf.Sign(x)*.055f,-.22f,z),.205f,.025f);
                }
            }
            steel.Box(p,new Vector3(.89f,.12f,1.13f),Quaternion.identity);
            var bottom=new[]{new Vector3(-.42f,.06f,-.54f),new Vector3(.42f,.06f,-.54f),new Vector3(.42f,.06f,.54f),new Vector3(-.42f,.06f,.54f)};
            var top=new[]{new Vector3(-.57f,.73f,-.70f),new Vector3(.57f,.73f,-.70f),new Vector3(.57f,.73f,.70f),new Vector3(-.57f,.73f,.70f)};
            for(int k=0;k<4;k++){
                int j=(k+1)%4;steel.Quad(p+bottom[k],p+bottom[j],p+top[j],p+top[k]);
                steel.Quad(p+top[k],p+top[j],p+bottom[j],p+bottom[k]);
                Beam(steel,p+top[k],p+top[j],.065f);Beam(steel,p+bottom[k],p+top[k],.045f);
            }
            foreach(float side in new[]{-1f,1f})Beam(steel,p+new Vector3(0,-.04f,side*.54f),p+new Vector3(0,-.04f,side*.86f),.07f);
            Heap(coal,p+new Vector3(-.14f,.31f,-.24f),.34f,.48f);
            Heap(coal,p+new Vector3(.16f,.31f,.25f),.33f,.43f);
            void Wheel(Vector3 at,float r,float length){
                for(int k=0;k<8;k++){
                    float a=k*Mathf.PI/4,b=(k+1)*Mathf.PI/4;
                    var u=new Vector3(0,Mathf.Cos(a)*r,Mathf.Sin(a)*r);var v=new Vector3(0,Mathf.Cos(b)*r,Mathf.Sin(b)*r);
                    var front=at+Vector3.right*length*.5f;var back=at-Vector3.right*length*.5f;
                    steel.Quad(front+u,front+v,back+v,back+u);steel.Triangle(front,front+u,front+v);steel.Triangle(back,back+v,back+u);
                }
            }
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
    }
}
