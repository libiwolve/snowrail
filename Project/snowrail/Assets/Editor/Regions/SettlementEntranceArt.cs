using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class SettlementEntranceArt
    {
        public static bool Capturing{get;private set;}
        const string Folder=RegionAtlasScene.Art+"/SettlementEdges/Entrances";
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var paint=Material("PeeledPaint",new Color(.57f,.62f,.59f));
            var paper=Material("OldPaper",new Color(.64f,.59f,.43f));
            p.settlementEdges.entranceMarkers=new[]{Make(p,paint,paper,false),Make(p,paint,paper,true)};
            foreach(var prefab in p.settlementEdges.entranceMarkers){
                var bounds=SettlementArtAssets.Bounds(prefab);
                for(int i=0;i<4;i++){
                    var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,0,(i&2)==0?-1:1));
                    if(new Vector2(corner.x,corner.z).magnitude>p.settlementEdges.footprintRadius || bounds.min.y<-.04f)
                        throw new InvalidDataException("入口模型超出统一预留占地");
                }
            }
            p.settlementEdges.showEntrances=true;EditorUtility.SetDirty(p.settlementEdges);AssetDatabase.SaveAssets();
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        static Material Material(string name,Color color){
            string path=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m)return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",color);
            AssetDatabase.CreateAsset(m,path);return m;
        }
        static GameObject Make(RegionAtlasProfile p,Material paint,Material paper,bool broken){
            string path=Folder+"/"+(broken?"BrokenLampBoard":"OldNoticeStand")+".prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing;
            var root=new GameObject(broken?"断灯柱与残告示板":"入镇旧告示架");
            var wood=p.landscape.sleepers;var steel=p.bridges.steel;var snow=p.landscape.snow;
            try{
                void Box(string name,Vector3 position,Vector3 size,Material mat,float tilt=0){
                    var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(root.transform,false);
                    g.transform.localPosition=position;g.transform.localScale=size;g.transform.localRotation=Quaternion.Euler(0,0,tilt);
                    Object.DestroyImmediate(g.GetComponent<Collider>());g.GetComponent<Renderer>().sharedMaterial=mat;
                }
                Box("木架左脚",new Vector3(-.48f,.74f,0),new Vector3(.13f,1.48f,.14f),wood,broken?-3:0);
                Box("木架右脚",new Vector3(.47f,broken?.52f:.72f,0),new Vector3(.12f,broken?1.04f:1.44f,.14f),wood,broken?5:0);
                for(int i=0;i<4;i++){
                    if(broken&&i==2)continue;
                    Box("残留横木",new Vector3(0,.79f+i*.15f,0),new Vector3(broken&&i==3?.75f:1.1f,.12f,.09f),wood,broken&&i==3?9:0);
                    if(i!=1)Box("剥落旧漆",new Vector3(i%2==0?-.26f:.19f,.81f+i*.15f,.051f),
                        new Vector3(.32f,.065f,.012f),paint,broken?-4:0);
                }
                Box("陈旧纸片",new Vector3(-.15f,.98f,.066f),new Vector3(.26f,.31f,.012f),paper,-8);
                Box("纸片残字",new Vector3(-.15f,1.04f,.076f),new Vector3(.16f,.018f,.008f),wood,-8);
                Box("纸片残字",new Vector3(-.12f,.96f,.076f),new Vector3(.13f,.016f,.008f),wood,-8);
                Box("缺口顶棚",new Vector3(broken?-.25f:0,1.52f,-.04f),new Vector3(broken?.65f:1.3f,.07f,.5f),wood,broken?7:0);
                Box("棚沿积雪",new Vector3(broken?-.27f:-.16f,1.57f,-.045f),new Vector3(broken?.51f:.87f,.07f,.43f),snow,broken?7:0);
                Box("背面撑条",new Vector3(-.1f,.85f,-.085f),new Vector3(.065f,.98f,.06f),wood,-42);
                if(broken){
                    Box("折下的灯杆",new Vector3(.23f,.10f,.36f),new Vector3(.65f,.095f,.09f),steel,-8);
                    Box("地面旧灯壳",new Vector3(.47f,.17f,.31f),new Vector3(.22f,.23f,.2f),steel,18);
                    Box("灯壳积雪",new Vector3(.46f,.30f,.31f),new Vector3(.21f,.035f,.18f),snow,18);
                }else{
                    Box("旧灯挂钩",new Vector3(.48f,1.61f,.12f),new Vector3(.05f,.32f,.05f),steel);
                    Box("断电灯罩",new Vector3(.48f,1.44f,.20f),new Vector3(.19f,.20f,.18f),steel);
                    Box("灯罩积雪",new Vector3(.48f,1.56f,.20f),new Vector3(.23f,.03f,.2f),snow);
                }
                Box("落地旧板",new Vector3(-.2f,.06f,.38f),new Vector3(.55f,.08f,.12f),wood,-5);
                Box("脚边雪",new Vector3(-.48f,.08f,.19f),new Vector3(.33f,.12f,.27f),snow);
                return PrefabUtility.SaveAsPrefabAsset(root,path);
            }finally{Object.DestroyImmediate(root);}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera map){
            string folder="../../美术/地区远征-聚落入口/"+plan.worldId;Directory.CreateDirectory(folder);
            var field=new RegionAtlasField(plan,world.profile);
            var entries=plan.settlementEdges.Where(e=>e.entrance).ToArray();
            if(entries.Length==0)throw new InvalidDataException("没有实际接入的聚落入口");
            foreach(var edge in entries){
                var site=plan.sites.Single(s=>s.id==edge.siteId);
                foreach(int id in edge.footprint){
                    int w=plan.cellColumns*plan.regionColumns;
                    var cell=field.Sample(edge.regionIndex,id%w%plan.cellColumns,id/w%plan.cellRows);
                    if(cell.water||cell.tree||cell.siteId!=site.id||Mathf.Abs(cell.height-edge.position.y)>.1f)
                        throw new InvalidDataException("入口没有原聚落内的干燥平坦支撑："+edge.id);
                }
            }
            var sample=entries.First(e=>world.initialRegions.Any(r=>r.index==e.regionIndex));
            var region=world.initialRegions.Single(r=>r.index==sample.regionIndex);
            var holder=region.visual.transform.Find("聚落旧迹 ["+sample.id+"]");
            if(!holder)throw new InvalidDataException("保留场景未接入入口模型");
            var town=plan.sites.Single(s=>s.id==sample.siteId);
            RegionSceneCapture.Frame(map,(town.position+town.railPosition)*.5f,15);
            holder.gameObject.SetActive(false);RegionSceneCapture.Capture(map,folder+"/之前.png");
            holder.gameObject.SetActive(true);RegionSceneCapture.Capture(map,folder+"/之后.png");
            var focus=sample.position+Vector3.up*.75f;
            map.orthographicSize=2.2f;map.aspect=16f/9;
            map.transform.position=focus+Quaternion.Euler(0,sample.yaw,0)*new Vector3(2.3f,3.5f,5);
            map.transform.LookAt(focus);RegionSceneCapture.Capture(map,folder+"/近处.png");
            world.persist=false;world.Initialize();
            if(!RegionAtlasExploration.TryCapture(world,sample.position,2,Vector2.zero,Vector2.up,1,"settlement-entrance",0,
                out var context,out string error)||!context.Area.Places.Any(p=>p.PlaceId==plan.worldId+"/"+town.id))
                throw new InvalidDataException("入口缺少原聚落身份："+error);
            File.WriteAllText(folder+"/result.txt",plan.worldId+"\n"+
                string.Join("\n",entries.Select(e=>e.id+" variant="+e.variant+" region="+e.regionIndex))+
                "\nPASS existing settlement identity, dry/flat/treeless reserved support; no new stops or events.");
            File.WriteAllText(folder+"/area.json",context.ToJson(true));
        }
    }
}
