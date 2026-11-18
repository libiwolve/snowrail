using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class CoalProspectArt
    {
        const string Folder=AtlasTraceAssets.Folder+"/CoalProspect",Id="coal-prospect";
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild(){
            var profile=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var rule=AssetDatabase.LoadAssetAtPath<AtlasTraceRule>(Folder+"/Rule.asset");
            if(!rule){
                rule=ScriptableObject.CreateInstance<AtlasTraceRule>();rule.id=Id;rule.displayName="封孔的煤层试钻架";
                rule.condition=AtlasTraceCondition.CoalProspect;rule.useRemainingSpace=true;
                rule.radius=3.5f;rule.maximumSlope=.65f;rule.maximumFootprintRelief=2;rule.probability=1;
                rule.settlementDistance=new Vector2(25,160);rule.railDistance=new Vector2(8,88);
                rule.scenario="矿区勘探曾在这里取过岩芯。钻杆已经抽走，孔口封住，木槽里只剩几段交错的岩样。";
                rule.explorationHooks=new[]{"borehole-number","core-sample-log"};
                rule.variants=new[]{Prefab(profile)};
                AssetDatabase.CreateAsset(rule,Folder+"/Rule.asset");
            }
            if(!profile.traces.rules.Contains(rule)){
                profile.traces.rules=profile.traces.rules.Concat(new[]{rule}).ToArray();EditorUtility.SetDirty(profile.traces);
            }
            AssetDatabase.SaveAssets();Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        static GameObject Prefab(RegionAtlasProfile profile){
            var root=new GameObject("封孔的煤层试钻架");var iron=new AtlasMesh();var timber=new AtlasMesh();var rock=new AtlasMesh();var snow=new AtlasMesh();
            try{
                void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w){m.Box((a+b)/2,new Vector3(w,w,(b-a).magnitude),Quaternion.LookRotation(b-a));}
                var crown=new Vector3(-.65f,3.65f,.15f);var feet=new[]{new Vector3(-1.85f,0,-1),new Vector3(.62f,0,-1),new Vector3(-.7f,0,1.55f)};
                foreach(var foot in feet)Beam(iron,foot,crown,.15f);
                for(int i=0;i<3;i++){var a=feet[i];var b=feet[(i+1)%3];Beam(iron,Vector3.Lerp(a,crown,.27f),Vector3.Lerp(b,crown,.27f),.095f);
                    Beam(iron,Vector3.Lerp(a,crown,.27f),Vector3.Lerp(b,crown,.62f),.075f);}
                iron.Box(crown,new Vector3(.52f,.23f,.26f),Quaternion.identity);
                Beam(iron,crown,crown+new Vector3(.04f,-1.6f,.08f),.055f);
                iron.Box(new Vector3(-.65f,.10f,.15f),new Vector3(.82f,.2f,.82f),Quaternion.Euler(0,45,0));
                timber.Box(new Vector3(-.65f,.25f,.15f),new Vector3(1,.10f,.22f),Quaternion.Euler(0,36,0));
                // Open sectioned core tray and dark core segments; not a cache or an ore stockpile.
                var tray=new Vector3(1.58f,0,.12f);
                timber.Box(tray+Vector3.up*.23f,new Vector3(1.15f,.16f,2.15f),Quaternion.identity);
                foreach(float x in new[]{-.56f,0,.56f})timber.Box(tray+new Vector3(x,.37f,0),new Vector3(.07f,.17f,2.15f),Quaternion.identity);
                foreach(float z in new[]{-1.04f,1.04f})timber.Box(tray+new Vector3(0,.37f,z),new Vector3(1.14f,.17f,.08f),Quaternion.identity);
                for(int i=0;i<5;i++)rock.Box(tray+new Vector3(i%2==0?-.28f:.27f,.37f,-.77f+i*.33f),new Vector3(.21f,.15f,.29f),Quaternion.Euler(0,i*3,0));
                snow.Box(tray+new Vector3(.25f,.34f,.70f),new Vector3(.36f,.06f,.49f),Quaternion.identity);
                // Bent rack and two abandoned drill rods.
                foreach(float z in new[]{-.55f,.7f})timber.Box(new Vector3(-2.02f,.10f,z),new Vector3(.84f,.2f,.22f),Quaternion.identity);
                foreach(float x in new[]{-2.23f,-1.9f})Beam(iron,new Vector3(x,.27f,-1.3f),new Vector3(x+.07f,.27f,1.4f),.085f);
                Save(iron,"锈铁",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/Rust.mat"));
                Save(timber,"旧木",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/WeatheredWood.mat"));
                Save(rock,"岩芯",profile.scenery.exposedRock);Save(snow,"残雪",profile.landscape.snow);
                return PrefabUtility.SaveAsPrefabAsset(root,Folder+"/Prospect.prefab");
                void Save(AtlasMesh m,string name,Material mat){var o=m.Build(name,root.transform,mat);var mesh=o.GetComponent<MeshFilter>().sharedMesh;
                    if(mesh.vertices.Any(v=>new Vector2(v.x,v.z).magnitude>3.5f))throw new InvalidDataException("试钻架外观超出占地");
                    AssetDatabase.CreateAsset(mesh,Folder+"/"+name+".asset");var owner=o.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);}
            }finally{Object.DestroyImmediate(root);}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera cam){
            var hits=plan.traces.Where(t=>t.ruleId==Id).ToArray();string output="../../美术/地区远征-试钻遗址/"+plan.worldId;
            Directory.CreateDirectory(output);File.WriteAllText(output+"/count.txt",hits.Length.ToString());if(hits.Length==0)return;
            world.persist=false;world.Initialize();cam.cullingMask&=~(1<<31);
            int coal=System.Array.IndexOf(plan.nature.resourceIds,"coal");
            foreach(var t in hits){
                if(t.resourceSourceCell<0||(plan.nature.cells[t.resourceSourceCell].resources&(1<<coal))==0||plan.sites.Single(s=>s.id==t.relatedSiteId).livelihood!="coal")throw new InvalidDataException("试钻遗址缺少资源或生计依据");
                if(!RegionAtlasExploration.TryCapture(world,t.position,6,Vector2.zero,Vector2.up,1,"prospect",0,out var area,out var error))throw new InvalidDataException(error);
                var extra=AtlasTraceContext.Capture(world,area);if(extra.traces.Single(v=>v.id==t.id).resourceSourceCell!=t.resourceSourceCell)throw new InvalidDataException("试钻线索未交接");
                File.WriteAllText(output+"/"+t.id+"-hooks.json",JsonUtility.ToJson(extra,true));
            }
            var site=hits.OrderByDescending(t=>world.initialRegions.Any(b=>b.index==t.regionIndex)).First();GameObject temp=null;
            try{
                if(!world.initialRegions.Any(b=>b.index==site.regionIndex)){
                    temp=new GameObject("试钻架临时地区");var task=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(site.regionIndex),world.Field,temp.transform);while(task.MoveNext()){}
                }
                var focus=site.position+Vector3.up*.8f;RegionSceneCapture.Frame(cam,focus,23);RegionSceneCapture.Capture(cam,output+"/试钻架与荒野.png");
                cam.orthographicSize=4;cam.transform.position=focus+Quaternion.Euler(0,site.yaw,0)*new Vector3(3.2f,4,-6);cam.transform.LookAt(focus);
                RegionSceneCapture.Capture(cam,output+"/试钻架近处.png");
            }finally{if(temp){foreach(var o in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){o.transient=false;Object.DestroyImmediate(o.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}}
        }
    }
}
