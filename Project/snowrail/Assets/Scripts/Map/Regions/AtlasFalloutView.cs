using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasFalloutView
    {
        public static void Build(RegionAtlasPlan p,RegionAtlasProfile profile,int region,Transform root){
            if(p.fallout==null)return;
            foreach(var s in p.fallout.closures){
                if(!s.hasMarker||s.markerRegion!=region)continue;
                var go=new GameObject("封闭的取水口 ["+s.siteId+"]");go.transform.SetParent(root,false);go.transform.position=s.marker;
                var q=Quaternion.Euler(0,s.yaw,0);go.transform.rotation=q;
                var metal=new AtlasMesh();var wood=new AtlasMesh();var paint=new AtlasMesh();var snow=new AtlasMesh();
                metal.Box(new Vector3(0,.13f,.15f),new Vector3(.65f,.26f,.58f),Quaternion.identity);
                metal.Box(new Vector3(0,.54f,.15f),new Vector3(.14f,.7f,.14f),Quaternion.identity);
                metal.Box(new Vector3(0,.81f,.31f),new Vector3(.16f,.14f,.44f),Quaternion.identity);
                if(profile.fallout.detailedIntake)AtlasSealedPump.Add(metal,wood,paint,snow);
                wood.Box(new Vector3(-.52f,.57f,-.16f),new Vector3(.11f,1.14f,.11f),Quaternion.identity);
                paint.Box(new Vector3(-.52f,.99f,-.14f),new Vector3(.58f,.42f,.06f),Quaternion.identity);
                foreach(float sign in new[]{-1f,1f})metal.Box(new Vector3(-.52f,.99f,-.18f),new Vector3(.055f,.43f,.025f),Quaternion.Euler(0,0,sign*45));
                wood.Box(new Vector3(0,.51f,.12f),new Vector3(.72f,.075f,.07f),Quaternion.Euler(0,0,32));
                snow.Box(new Vector3(0,.28f,.16f),new Vector3(.56f,.035f,.48f),Quaternion.identity);
                metal.Build("封阀与止水卡",go.transform,profile.impact.rust);wood.Build("取水封条木架",go.transform,profile.landscape.timber);
                paint.Build("褪色禁水牌",go.transform,profile.fallout.warningPaint);snow.Build("泵座积雪",go.transform,profile.landscape.snow);
            }
        }
    }
}
