using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    public static class WinterSupplyTownLayout
    {
        const string Town="Assets/Art/WinterAdditionalTowns/Supply";
        [MenuItem("Snowrail/聚落/将补给镇收拢为折街货场")]
        public static void Apply()=>WinterTownLayoutBaker.Apply(Town,Configure,
            "补给镇折街货场已接入，保留12户与5处既有设施。","supply-street");
        [MenuItem("Snowrail/聚落/查看补给镇折街货场")]
        public static void Capture()=>WinterRegionalCityViews.CaptureSites(
            new[]{("Supply",Town+"/Site/Appearance.asset")},"supply-street");

        public static void Configure(SettlementComposition recipe)
        {
            var lanes=new List<SettlementLane>();
            var bend=new Vector2(.5f,Mathf.Sqrt(3)*.5f);
            void Lane(string name,Vector2 a,Vector2 b,float width)=>lanes.Add(
                new SettlementLane{name=name,points=new[]{a,b},width=width});
            Lane("站务住居雪街",new Vector2(-33,0),Vector2.zero,1.3f);
            Lane("六十度货场折街",Vector2.zero,bend*24,1.5f);
            Lane("背街炉房支路",new Vector2(-33,0),new Vector2(-33,10),.8f);
            Lane("背街补给小巷",new Vector2(-33,10),new Vector2(-14,10),.8f);
            float Facing(Vector2 outward)=>Mathf.Atan2(-outward.x,-outward.y)*Mathf.Rad2Deg;
            for(int i=0;i<12;i++)
            {
                int side=i%2==0?-1:1;
                var d=i<8?Vector2.right:bend;var n=new Vector2(-d.y,d.x);
                float along=i<8?-25+(i/2)*7:9+((i-8)/2)*7;
                // Stagger the paired doorways slightly while retaining a legible compact street.
                if(side>0)along+=.65f;
                var at=d*along+n*(side*4.6f);
                var m=recipe.modules.Single(m=>m.name=="home/"+i);
                m.offset=new Vector3(at.x,0,at.y);m.yaw=Facing(-n*side);
                m.group=i<8?"站务住居街":"货场转角住居";
                var entry=recipe.entrances.Single(e=>e.moduleName==m.name);
                var door=m.offset+Quaternion.Euler(0,m.yaw,0)*Vector3.Scale(entry.threshold,m.scale);
                entry.laneJoin=d*Vector2.Dot(new Vector2(door.x,door.z),d);
            }
            void Facility(string name,Vector2 at,Vector2 outward,Vector2 join,string group)
            {
                var m=recipe.modules.Single(m=>m.name==name);
                var b=WinterAdditionalTownTemplates.LocalBounds(m.prefab);
                m.yaw=Facing(outward);m.group=group;
                var pivot=Quaternion.Euler(0,m.yaw,0)*Vector3.Scale(new Vector3(b.center.x,0,b.center.z),m.scale);
                m.offset=new Vector3(at.x-pivot.x,0,at.y-pivot.z);
                var apron=at+outward*(b.size.z*m.scale.z*.5f+.6f);
                Lane(name+"短接路",join,apron,.8f);
            }
            var normal=new Vector2(-bend.y,bend.x);
            Facility("warehouse/0",bend*24-normal*5.2f,normal,bend*24,"集运货场");
            Facility("workshop/0",bend*24+normal*5.2f,-normal,bend*24,"集运货场");
            Facility("heat/0",new Vector2(-17,14),Vector2.down,new Vector2(-17,10),"背街供暖");
            Facility("water/0",new Vector2(-24,13.5f),Vector2.down,new Vector2(-24,10),"背街储水");
            Facility("station/0",new Vector2(-32,-4.8f),Vector2.up,new Vector2(-32,0),"入镇站务");
            recipe.lanes=lanes.ToArray();
            recipe.openCourts=new[]{new Bounds(new Vector3(-20,0,10),new Vector3(16,1,2))};
            const string note=" 补给镇以折街连接站务、错位住宅与集运修配端，供暖储水置于背街；不采用中央放射布局，不新增设施或运营站。";
            if(!recipe.designNotes.Contains(note))recipe.designNotes+=note;
        }
    }
}
