using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    // Weathering stays inside the existing lookout footprint and uses its original material meshes.
    internal static class LookoutWeatheringGeometry
    {
        public static void Add(AtlasMesh wood,AtlasMesh metal,AtlasMesh snow,int variant)
        {
            // Planks are clipped to a hexagonal platform. Missing pieces expose the supporting joists.
            for(int row=0;row<11;row++){
                float z=-1.05f+row*.21f;
                float half=1.35f-(Mathf.Abs(z)+.095f)/Mathf.Sqrt(3);
                if(row==(variant==0?3:6)||row==(variant==0?7:2)){
                    float gapX=variant==0?.08f:-.27f;
                    Plank(-half,gapX-.23f,z);Plank(gapX+.29f,half,z);
                    // An angled short splinter remains on one broken end.
                    Beam(wood,new Vector3(gapX-.29f,3.64f,z),new Vector3(gapX-.04f,3.48f,z+.045f),.075f);
                }else Plank(-half,half,z);
            }
            foreach(float z in new[]{-.72f,0,.72f}){
                float width=2*(1.28f-Mathf.Abs(z)/Mathf.Sqrt(3));
                wood.Box(new Vector3(0,3.49f,z),new Vector3(width,.16f,.13f),Quaternion.identity);
            }
            // Two jagged wind boards survive on the rear railing, leaving open sight lines.
            for(int i=0;i<4;i++)if(i!=(variant==0?2:1)){
                float x=-.48f+i*.29f;
                wood.Box(new Vector3(x,3.89f,1.09f),new Vector3(.24f,.43f,.08f),Quaternion.Euler(0,0,i==3?8:0));
            }
            var sheetRotation=Quaternion.Euler(6,28,-4);var sheet=new Vector3(-2.06f,.18f,.7f);
            metal.Box(sheet,new Vector3(.79f,.065f,1.15f),sheetRotation);
            for(int i=0;i<4;i++){
                var shift=sheetRotation*new Vector3(-.31f+i*.20f,.045f,0);
                metal.Box(sheet+shift,new Vector3(.045f,.045f,1.15f),sheetRotation);
            }
            snow.Box(sheet+sheetRotation*new Vector3(-.1f,.09f,.24f),new Vector3(.48f,.045f,.56f),sheetRotation);
            wood.Box(new Vector3(-.45f,.12f,-2.45f),new Vector3(.65f,.10f,.10f),Quaternion.Euler(0,23,0));
            wood.Box(new Vector3(.43f,.10f,-2.25f),new Vector3(.56f,.08f,.11f),Quaternion.Euler(0,-18,0));
            // Small ledge snow leaves most of the old timber visible.
            snow.Box(new Vector3(-.34f,3.73f,.79f),new Vector3(.64f,.065f,.19f),Quaternion.identity);
            snow.Box(new Vector3(.32f,4.57f,1.08f),new Vector3(.45f,.045f,.08f),Quaternion.identity);
            void Plank(float a,float b,float z){if(b>a)wood.Box(new Vector3((a+b)*.5f,3.65f,z),new Vector3(b-a,.105f,.18f),Quaternion.identity);}
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float width)=>m.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
    }
}
