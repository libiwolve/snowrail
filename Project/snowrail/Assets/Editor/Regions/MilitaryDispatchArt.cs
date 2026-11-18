using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    public static class MilitaryDispatchArt
    {
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild(){
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            const string folder=RegionAtlasScene.Art+"/RouteReports";
            const string path=folder+"/DispatchCabinet.prefab";
            var paper=AssetDatabase.LoadAssetAtPath<Material>(folder+"/OldPaper.mat");
            if(!paper)throw new InvalidDataException("缺少调度抄件的旧纸材质");
            var go=new GameObject("旧铁路电话箱");
            var metal=p.landscape.railSteel;var dark=p.routeDamage.charredWood;var rust=p.impact.rust;
            try{
                Box("混凝土基座",0,.12f,0,.8f,.24f,.6f,p.impact.concrete);
                Box("铸铁立柱",0,.56f,0,.23f,.75f,.23f,metal);
                Box("箱背",0,1.28f,-.1f,.9f,.85f,.15f,rust);
                foreach(float sign in new[]{-1f,1f})Box("侧板",sign*.44f,1.28f,.04f,.055f,.86f,.35f,rust);
                Box("搁板",0,.87f,.04f,.90f,.05f,.36f,rust);
                Box("旧听筒",-.18f,1.39f,0,.38f,.065f,.11f,dark,0,-8);
                foreach(float sign in new[]{-1f,1f})Box("听筒端",-.18f+sign*.15f,1.35f-sign*.02f,.02f,.10f,.13f,.12f,dark);
                Box("垂落的听筒线",-.30f,1.1f,.01f,.024f,.38f,.025f,dark,0,-9);
                Box("收发单夹",.15f,1.17f,0,.35f,.44f,.06f,metal);
                Box("折角抄件",.15f,1.19f,.048f,.27f,.31f,.018f,paper,0,5);
                Box("压纸夹",.16f,1.34f,.068f,.18f,.035f,.025f,rust);
                Box("半开的铁门",-.58f,1.28f,.437f,.53f,.83f,.045f,rust,58);
                Box("挡雪檐",0,1.75f,.02f,1.05f,.065f,.54f,metal);
                Box("残雪",.045f,1.80f,-.01f,.88f,.04f,.46f,p.landscape.snow);
                p.reports.dispatchCabinet=PrefabUtility.SaveAsPrefabAsset(go,path);
                if(!p.reports.dispatchCabinet)throw new IOException("未保存电话箱模型");
                void Box(string name,float x,float y,float z,float w,float h,float d,Material mat,float yaw=0,float roll=0){
                    var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;Object.DestroyImmediate(g.GetComponent<Collider>());
                    var t=g.transform;t.SetParent(go.transform,false);t.localPosition=new Vector3(x,y,z);
                    t.localRotation=Quaternion.Euler(0,yaw,roll);t.localScale=new Vector3(w,h,d);g.GetComponent<Renderer>().sharedMaterial=mat;
                }
            }finally{Object.DestroyImmediate(go);}
            p.reports.militaryDispatchEnabled=true;EditorUtility.SetDirty(p.reports);AssetDatabase.SaveAssets();
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            var r=plan.reports.Single(s=>s.dispatchCabinet);
            var d=AtlasRouteDamagePlanner.Find(plan,r.legIndex,r.choice);
            var leg=plan.legs[r.legIndex];
            if(d==null||d.kind!=AtlasRouteDamageKind.MilitaryBlast||leg.End(r.choice)!=AtlasRouteEnd.BrokenTrack||
                !plan.impacts.Any(i=>i.id==d.relatedImpactId))throw new InvalidDataException("没有相符的爆坑断轨");
            float spare=RegionAtlasPlan.Length(leg.approach)-RegionAtlasPlan.ClosestArc(leg.approach,r.railPosition)-8;
            if(spare<=0)throw new InvalidDataException("记录必须可在锁定选路前读取");
            var folder="../../美术/地区远征-末班车抄件/"+plan.worldId;Directory.CreateDirectory(folder);
            var block=world.initialRegions.FirstOrDefault(b=>b.index==r.regionIndex);
            var root=block?.visual;
            try{
                if(!root){
                    root=new GameObject("后续地区预览");var field=new RegionAtlasField(plan,world.profile);
                    var build=RegionAtlasVisuals.Build(plan,world.profile,field.Generate(r.regionIndex),field,root.transform);while(build.MoveNext()){}
                }
                if(!root.transform.Find(r.ObjectName+" ["+r.id+"]"))throw new InvalidDataException("电话箱实体缺失");
                var focus=r.position+Vector3.up*.95f;camera.orthographic=true;camera.orthographicSize=2.25f;
                camera.transform.position=focus+Quaternion.Euler(0,r.yaw,0)*new Vector3(2,1.7f,5);
                camera.transform.LookAt(focus);RegionSceneCapture.Capture(camera,Path.Combine(folder,"电话箱近景.png"));
                RegionSceneCapture.Frame(camera,(leg.fork+r.position)*.5f,16);RegionSceneCapture.Capture(camera,Path.Combine(folder,"出站前的旧电话箱.png"));
            }finally{if(block==null&&root)Object.DestroyImmediate(root);}
            world.persist=false;world.Initialize();
            if(world.KnowsRoute(r.legIndex,r.choice)||AtlasRouteIntel.Read(world,r.id,r.railPosition,false,false)||
                AtlasRouteIntel.Read(world,r.id,r.railPosition,true,true)||AtlasRouteIntel.Read(world,r.id,r.railPosition+Vector3.up*100,true,false)||
                !AtlasRouteIntel.Read(world,r.id,r.railPosition,true,false)||world.Memory.knownRoutes.Count!=1||!world.KnowsRoute(r.legIndex,r.choice))
                throw new InvalidDataException("军事抄件的主动查阅或知识隔离失败");
            if(!RegionAtlasExploration.TryCapture(world,r.position,3,Vector2.zero,Vector2.up,1,"route-report",0,out var area,out var error)||
                !area.Area.Places.Any(s=>s.PlaceId==plan.worldId+"/"+r.id))throw new InvalidDataException("探险快照缺同一电话箱："+error);
            File.WriteAllText(Path.Combine(folder,"result.txt"),plan.worldId+"\n"+r.id+" region="+r.regionIndex+" site="+r.siteId+" center="+r.centerCell+" cells="+r.footprint.Length+
                " range="+Vector3.Distance(r.position,r.railPosition)+" marginBeforeLock="+spare+"\n"+AtlasRouteIntel.Text(plan,r)+"\n"+d.id+" -> "+d.relatedImpactId);
        }
    }
}
