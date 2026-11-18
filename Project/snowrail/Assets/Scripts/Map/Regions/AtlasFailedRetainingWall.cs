using System;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Structural remnants of an existing failed embankment; no new hazard or water source.
    internal static class AtlasFailedRetainingWall
    {
        internal static void Build(AtlasRouteDamage damage,AtlasRouteDamageProfile settings,
            Func<float,float,Vector3> ground,Quaternion rotation,AtlasMesh concrete,AtlasMesh iron,AtlasMesh snow)
        {
            float height=settings.retainingPanelHeight;
            float reach=Mathf.Min(3.8f,damage.radius*.54f);
            foreach(float side in new[]{-1f,1f}){
                // Two displaced slabs survive on each side of the broken railbed.
                for(int piece=0;piece<2;piece++){
                    float x=side*(1.65f+piece*.35f),z=side*(reach-piece*1.55f);
                    var foot=ground(x,z);float h=height*(piece==0?1:.64f);
                    var yaw=rotation*Quaternion.Euler(0,side*(piece==0?8:29),side*12);
                    concrete.Box(foot+Vector3.up*(h*.5f),new Vector3(.36f,h,1.35f),yaw);
                    var top=foot+Vector3.up*(h*.5f)+yaw*Vector3.up*(h*.5f);
                    snow.Box(top+Vector3.up*.04f,new Vector3(.39f,.09f,.92f),yaw);
                    foreach(float end in new[]{-.43f,.43f}){
                        var start=top+yaw*Vector3.forward*end;
                        var bend=start+Vector3.up*.26f+rotation*Vector3.right*side*.18f;
                        Beam(iron,start,bend,.045f);
                        Beam(iron,bend,bend+rotation*Vector3.forward*.24f,.045f);
                    }
                }
            }
            // The missing middle panel lies on the sampled slope, with open reinforcing bars.
            var a=ground(-.8f,-1.0f);var b=ground(.9f,.6f);
            var direction=(b-a).normalized;var q=Quaternion.LookRotation(direction);
            var center=(a+b)*.5f+Vector3.up*.19f;
            concrete.Box(center,new Vector3(1.15f,.32f,Vector3.Distance(a,b)),q);
            snow.Box(center+Vector3.up*.19f-q*Vector3.forward*.35f,new Vector3(.75f,.08f,.8f),q);
            for(int i=0;i<3;i++){
                var start=b+q*Vector3.right*((i-1)*.38f)+Vector3.up*.2f;
                var end=start+direction*.55f+Vector3.up*(i==1?.26f:.06f);
                Beam(iron,start,end,.045f);
            }
        }
        static void Beam(AtlasMesh mesh,Vector3 a,Vector3 b,float width)=>
            mesh.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
    }
}
