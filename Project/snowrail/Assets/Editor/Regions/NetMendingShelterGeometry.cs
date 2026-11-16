using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    internal static class NetMendingShelterGeometry
    {
        internal static GameObject Build(RegionAtlasProfile profile,int variant){
            var root=new GameObject(variant==0?"六边雪檐补网棚":"斜板背墙补网棚");
            var wood=new AtlasMesh();var roof=new AtlasMesh();var snow=new AtlasMesh();var net=new AtlasMesh();
            var corners=new[]{new Vector3(-2,0,-.05f),new Vector3(-1.6f,0,-.38f),new Vector3(1.6f,0,-.38f),new Vector3(2,0,-.05f),new Vector3(2,0,.9f),new Vector3(-2,0,.9f)};
            float Height(float z)=>1.9f+(z+1)*.14f;
            var center=new Vector3(0,Height(0),0);
            for(int i=0;i<corners.Length;i++){
                var a=corners[i];var b=corners[(i+1)%corners.Length];a.y=Height(a.z);b.y=Height(b.z);
                roof.Triangle(center,b,a);roof.Triangle(center-Vector3.up*.09f,a-Vector3.up*.09f,b-Vector3.up*.09f);
                roof.Quad(a,b,b-Vector3.up*.09f,a-Vector3.up*.09f);
                float[] cover=variant==0?new[]{.87f,.66f,.82f,.91f,.94f,.92f}:new[]{.77f,.84f,.65f,.88f,.94f,.91f};
                var c=center+Vector3.up*.07f;var sa=Vector3.Lerp(center,a,cover[i])+Vector3.up*.07f;var sb=Vector3.Lerp(center,b,cover[(i+1)%6])+Vector3.up*.07f;
                snow.Triangle(c,sb,sa);
            }
            foreach(float x in new[]{-1.62f,1.62f})foreach(float z in new[]{-.20f,.64f}){
                Beam(wood,new Vector3(x,0,z),new Vector3(x,Height(z)-.08f,z),.13f);
                Beam(wood,new Vector3(x,.96f,z),new Vector3(x+(x<0?.4f:-.4f),1.75f,z),.09f);
            }
            // Slatted windbreak only at the back: keep the working side open and readable.
            for(int i=0;i<9;i++){
                float x=-1.47f+i*.3675f;Box(wood,new Vector3(x,.78f,.68f),new Vector3(.31f,1.55f,.08f));
            }
            Beam(wood,new Vector3(-1.56f,.25f,.73f),new Vector3(1.56f,variant==0?1.3f:1.5f,.73f),.08f);
            Box(wood,new Vector3(.82f,.73f,.10f),new Vector3(1.15f,.10f,.60f));
            foreach(float x in new[]{.35f,1.29f})Box(wood,new Vector3(x,.36f,.10f),new Vector3(.1f,.72f,.12f));
            // Hanging mending panel, with an incomplete lower corner and slack hem.
            Vector3 Point(int x,int y)=>new Vector3(-1.40f+x*.27f,.12f+y*.26f-.10f*Mathf.Sin(x*Mathf.PI/4),-.72f+.08f*Mathf.Sin(y));
            for(int y=0;y<5;y++)for(int x=0;x<4;x++){
                if(x==3&&y==0)continue;
                Beam(net,Point(x,y),Point(x+1,y+1),.023f);Beam(net,Point(x+1,y),Point(x,y+1),.023f);
            }
            Beam(wood,new Vector3(-1.50f,1.47f,-.72f),new Vector3(-.2f,1.47f,-.72f),.07f);
            foreach(float x in new[]{-1.5f,-.2f})Beam(net,new Vector3(x,1.47f,-.72f),new Vector3(x,1.95f,-.24f),.035f);
            // A low empty hexagonal basket, not a promise of stored catch.
            var basket=new Vector3(.84f,.02f,-.57f);
            for(int k=0;k<6;k++){
                var a=new Vector3(Mathf.Cos(k*Mathf.PI/3),0,Mathf.Sin(k*Mathf.PI/3))*.29f;
                var b=new Vector3(Mathf.Cos((k+1)*Mathf.PI/3),0,Mathf.Sin((k+1)*Mathf.PI/3))*.29f;
                for(int h=0;h<3;h++)Beam(wood,basket+a+Vector3.up*(.07f+h*.10f),basket+b+Vector3.up*(.07f+h*.10f),.045f);
            }
            wood.Build("敞开木架与修网台",root.transform,profile.landscape.timber);
            roof.Build("六边低檐铁皮",root.transform,profile.landscape.railSteel);
            snow.Build("檐上整片积雪",root.transform,profile.landscape.snow);
            net.Build("垂落待补的网",root.transform,profile.landscape.railSteel);
            return root;
        }
        static void Box(AtlasMesh mesh,Vector3 p,Vector3 size)=>mesh.Box(p,size,Quaternion.identity);
        static void Beam(AtlasMesh mesh,Vector3 a,Vector3 b,float width)=>mesh.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
    }
}
