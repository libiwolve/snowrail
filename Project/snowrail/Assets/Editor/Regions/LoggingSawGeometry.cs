using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    internal static class LoggingSawGeometry
    {
        public static void Add(AtlasMesh wood,AtlasMesh iron,Vector3 p)
        {
            // Two-person crosscut saw resting against the cut end; no usable equipment or loot claim.
            iron.Box(p,new Vector3(1.60f,.16f,.035f),Quaternion.Euler(0,0,-8));
            var rotation=Quaternion.Euler(0,0,-8);
            Vector3 P(float x,float y,float z)=>p+rotation*new Vector3(x,y,z);
            for(int k=0;k<12;k++){
                float x=-.76f+k*.13f;
                var a=P(x,-.08f,0);var b=P(x+.10f,-.08f,0);var c=P(x+.05f,-.15f,0);
                iron.Triangle(a,b,c);iron.Triangle(c,b,a);
            }
            foreach(float x in new[]{-.88f,.88f}){
                iron.Box(P(x,0,0),new Vector3(.16f,.07f,.05f),rotation);
                wood.Box(P(x,0,0),new Vector3(.10f,.43f,.10f),rotation);
            }
        }
    }
}
