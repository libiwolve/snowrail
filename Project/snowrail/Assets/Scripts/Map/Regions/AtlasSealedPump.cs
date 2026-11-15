using UnityEngine;

namespace Snowrail.Map.Regions
{
    internal static class AtlasSealedPump
    {
        internal static void Add(AtlasMesh metal,AtlasMesh wood,AtlasMesh paint,AtlasMesh snow)
        {
            // Six-sided piston casing surrounds the existing intake stem on the same dry bank cell.
            for(int i=0;i<6;i++){
                float a=i*Mathf.PI/3,b=(i+1)*Mathf.PI/3;
                var p=new Vector3(Mathf.Cos(a)*.15f,.29f,.15f+Mathf.Sin(a)*.15f);
                var q=new Vector3(Mathf.Cos(b)*.15f,.29f,.15f+Mathf.Sin(b)*.15f);
                metal.Quad(p,p+Vector3.up*.49f,q+Vector3.up*.49f,q);
                metal.Triangle(new Vector3(0,.78f,.15f),q+Vector3.up*.49f,p+Vector3.up*.49f);
            }
            // The long hand lever is tied down, with a weathered wooden grip.
            var pivot=new Vector3(.09f,.95f,.15f);var bend=new Vector3(.30f,1.12f,-.10f);var grip=new Vector3(.47f,.67f,-.34f);
            Beam(metal,new Vector3(0,.7f,.15f),pivot,.075f);Beam(metal,pivot,bend,.065f);Beam(metal,bend,grip,.065f);
            Beam(wood,grip,grip+new Vector3(.015f,-.17f,-.065f),.09f);
            Beam(metal,new Vector3(.31f,.86f,-.10f),new Vector3(.14f,.56f,.12f),.025f);
            // A little octagonal handwheel and padlocked clamp indicate a shut valve.
            var center=new Vector3(.28f,.67f,-.04f);
            Beam(metal,new Vector3(.02f,.67f,.15f),center,.07f);
            for(int i=0;i<8;i++){
                float a=i*Mathf.PI/4,b=(i+1)*Mathf.PI/4;
                Vector3 P(float angle)=>center+new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*.20f;
                Beam(metal,P(a),P(b),.032f);if(i%2==0)Beam(metal,center,P(a),.022f);
            }
            metal.Box(new Vector3(0,.81f,.53f),new Vector3(.23f,.23f,.045f),Quaternion.identity);
            paint.Box(new Vector3(0,.81f,.557f),new Vector3(.13f,.05f,.018f),Quaternion.Euler(0,0,35));
            metal.Box(new Vector3(.35f,.48f,-.08f),new Vector3(.12f,.14f,.07f),Quaternion.Euler(0,0,-12));
            Beam(metal,new Vector3(.31f,.55f,-.08f),new Vector3(.31f,.62f,-.08f),.024f);
            Beam(metal,new Vector3(.39f,.55f,-.08f),new Vector3(.39f,.62f,-.08f),.024f);
            Beam(metal,new Vector3(.31f,.62f,-.08f),new Vector3(.39f,.62f,-.08f),.024f);
            snow.Box(new Vector3(0,.91f,.36f),new Vector3(.15f,.03f,.27f),Quaternion.identity);
        }
        static void Beam(AtlasMesh mesh,Vector3 a,Vector3 b,float width)=>
            mesh.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
    }
}
