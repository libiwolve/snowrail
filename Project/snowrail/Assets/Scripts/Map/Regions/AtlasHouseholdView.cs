using System;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasHouseholdView
    {
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasSite site,Transform yard){
            if(!site.inhabitedHousehold)return;
            if(!profile.wildHouseholds)throw new InvalidOperationException("保存的住户缺少生活陈设配置。");
            var anchor=AtlasHouseholdLayout.Anchor(plan,profile,site);
            var wood=new AtlasMesh();var cloth=new AtlasMesh();var iron=new AtlasMesh();var rot=Quaternion.LookRotation(-anchor.normalized);
            void Box(AtlasMesh m,float x,float y,float z,float w,float h,float d,float tilt=0){m.Box(anchor+rot*new Vector3(x,y,z),new Vector3(w,h,d),rot*Quaternion.Euler(0,0,tilt));}
            foreach(float x in new[]{-.74f,.74f})Box(wood,x,.55f,0,.10f,1.25f,.10f);
            Box(iron,0,1.10f,0,1.53f,.045f,.045f);
            // A folded blanket and a pair of mittens, with freshly stacked split wood below.
            Box(cloth,-.30f,.84f,.025f,.58f,.53f,.075f,-3);Box(cloth,-.29f,1.08f,-.065f,.58f,.14f,.13f,-3);
            foreach(float x in new[]{.29f,.49f}){Box(cloth,x,.98f,.03f,.12f,.24f,.10f,7);Box(cloth,x-.06f,1.00f,.045f,.07f,.11f,.08f,-20);}
            for(int i=0;i<5;i++)Box(wood,(i%3-1)*.18f+(i>=3?.09f:0),.09f+i/3*.14f,.40f,.16f,.15f,.49f+(i%2)*.07f);
            wood.Build("修整过的木架与码齐的柴",yard,profile.landscape.timber);iron.Build("晾杆",yard,profile.landscape.railSteel);cloth.Build("门前晾晒的毯子与手套",yard,profile.wildHouseholds.dryingCloth);
            AtlasHouseholdHearthView.Build(profile,site,yard);
        }
    }
}
