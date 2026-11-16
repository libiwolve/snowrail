using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    internal static class FreightHoistGeometry
    {
        internal static void Add(AtlasMesh iron,AtlasMesh wood,AtlasMesh snow,int variant)
        {
            // The jib reaches over the existing empty platform, within its reserved footprint.
            var mast=new Vector3(.72f,0,-1.32f);
            Beam(iron,mast+Vector3.up*.52f,mast+Vector3.up*3.12f,.14f);
            Beam(iron,mast+Vector3.up*3.04f,new Vector3(.72f,3.04f,.65f),.14f);
            Beam(iron,mast+Vector3.up*2.10f,new Vector3(.72f,2.98f,.12f),.09f);
            var wheel=new Vector3(.72f,2.95f,.47f);
            Ring(iron,wheel,.23f,.045f);Beam(iron,wheel+Vector3.left*.18f,wheel+Vector3.right*.18f,.075f);
            foreach(float x in new[]{.48f,.96f}){
                iron.Box(new Vector3(x,.83f,-1.24f),new Vector3(.09f,.58f,.52f),Quaternion.identity);
                Ring(iron,new Vector3(x,1.12f,-1.24f),.25f,.05f);
            }
            Beam(iron,new Vector3(.44f,1.12f,-1.24f),new Vector3(1.05f,1.12f,-1.24f),.14f);
            for(int i=0;i<6;i++)Ring(iron,new Vector3(.54f+i*.068f,1.12f,-1.24f),.16f,.035f);
            // Visible cable goes from the winch up the mast, then over the end pulley.
            Beam(iron,new Vector3(.72f,1.27f,-1.24f),new Vector3(.72f,3.18f,-1.24f),.023f);
            Beam(iron,new Vector3(.72f,3.18f,-1.24f),wheel+Vector3.up*.23f,.023f);
            float bottom=variant==0?1.22f:1.65f;
            Beam(iron,wheel+Vector3.forward*.21f,new Vector3(.72f,bottom,.68f),.025f);
            Beam(iron,new Vector3(.72f,bottom,.68f),new Vector3(.72f,bottom-.15f,.77f),.045f);
            Beam(iron,new Vector3(.72f,bottom-.15f,.77f),new Vector3(.72f,bottom-.1f,.9f),.045f);
            Beam(iron,new Vector3(.72f,bottom-.1f,.9f),new Vector3(.72f,bottom+.025f,.9f),.045f);
            Beam(iron,new Vector3(1.05f,1.12f,-1.24f),new Vector3(1.05f,.91f,-1.02f),.055f);
            Beam(wood,new Vector3(1.05f,.91f,-1.02f),new Vector3(1.27f,.91f,-1.02f),.075f);
            // A little snow remains on the stationary arm. No machinery motion or cargo is implied.
            snow.Box(new Vector3(.72f,3.135f,-.55f),new Vector3(.12f,.04f,.73f),Quaternion.identity);
            wood.Box(new Vector3(-.02f,.62f,.26f),new Vector3(.54f,.06f,.48f),Quaternion.Euler(0,18,0));
        }
        static void Ring(AtlasMesh mesh,Vector3 c,float radius,float thickness)
        {
            for(int i=0;i<8;i++){
                float a=i*Mathf.PI/4,b=(i+1)*Mathf.PI/4;
                Beam(mesh,c+new Vector3(0,Mathf.Cos(a),Mathf.Sin(a))*radius,c+new Vector3(0,Mathf.Cos(b),Mathf.Sin(b))*radius,thickness);
            }
        }
        static void Beam(AtlasMesh mesh,Vector3 a,Vector3 b,float w)=>mesh.Box((a+b)*.5f,new Vector3(w,w,(b-a).magnitude),Quaternion.LookRotation(b-a));
    }
}
