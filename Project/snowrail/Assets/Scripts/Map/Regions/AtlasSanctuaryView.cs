using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasSanctuaryView
    {
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,Transform parent){
            if(plan.sanctuaries==null)return;
            foreach(var s in plan.sanctuaries){
                if(s.regionIndex!=region)continue;
                var root=new GameObject("桃花源 · 地热粮谷 ["+s.id+"]").transform;root.SetParent(parent,false);root.position=s.position;root.rotation=Quaternion.Euler(0,s.farmYaw,0);
                foreach(var m in profile.sanctuary.farm.modules){var g=Object.Instantiate(m.prefab,root);g.transform.localPosition=m.offset;g.transform.localRotation=Quaternion.Euler(0,m.yaw,0);g.transform.localScale=Vector3.one*m.scale;}
                // Shallow insulated supply pipes: a visual for the explicitly designated ground heat, not a boiler simulation.
                var pipes=new AtlasMesh();var stone=new AtlasMesh();var wood=new AtlasMesh();
                foreach(float z in new[]{-3f,3f}){
                    pipes.Box(new Vector3(-1,.16f,z),new Vector3(8,.18f,.18f),Quaternion.identity);
                    pipes.Box(new Vector3(2.6f,.16f,z*.5f),new Vector3(.18f,.18f,Mathf.Abs(z)),Quaternion.identity);
                }
                stone.Box(new Vector3(2.6f,.22f,0),new Vector3(.9f,.44f,.9f),Quaternion.identity);
                pipes.Box(new Vector3(2.6f,.55f,0),new Vector3(.3f,.65f,.3f),Quaternion.identity);
                // One small loaded sled, positioned on the inner courtyard rather than blocking the pass.
                foreach(float x in new[]{4.4f,5.2f})wood.Box(new Vector3(x,.16f,1.1f),new Vector3(.12f,.2f,1.8f),Quaternion.identity);
                wood.Box(new Vector3(4.8f,.3f,1.1f),new Vector3(1.1f,.15f,1.5f),Quaternion.identity);
                for(int i=0;i<3;i++)stone.Box(new Vector3(4.8f,.55f,.6f+i*.47f),new Vector3(.7f,.35f,.4f),Quaternion.Euler(0,i*7,0));
                pipes.Build("地热井与保温管",root,profile.landscape.railSteel);wood.Build("运粮橇",root,profile.landscape.timber);stone.Build("井盖与粮袋",root,profile.sanctuary.soil);
            }
        }
    }
}
