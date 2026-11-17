using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class SnowRescueArt
    {
        public const string Id="snow-rescue";
        const string Folder=AtlasTraceAssets.Folder+"/SnowRescue";
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild(){
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var rule=AssetDatabase.LoadAssetAtPath<AtlasTraceRule>(Folder+"/Rule.asset");
            if(!rule){
                rule=ScriptableObject.CreateInstance<AtlasTraceRule>();rule.id=Id;rule.displayName="坡下的旧救援点";
                rule.condition=AtlasTraceCondition.SnowRunout;rule.faceUphillSource=true;rule.useRemainingSpace=true;rule.afterFixedPlaces=true;rule.priority=-10;
                rule.radius=3.6f;rule.maximumSlope=.9f;rule.maximumFootprintRelief=1.6f;rule.minimumUphillRelief=6;
                rule.railDistance=new Vector2(8,60);rule.settlementDistance=new Vector2(35,210);rule.probability=.65f;
                rule.scenario="旧铁路旁的积雪坡脚留着断牵引杆的救援拖橇、撕裂的空担架和朝山坡延伸的标杆。这里曾组织过搜寻，但现场无法说明被救者的下落。";
                rule.explorationHooks=new[]{"old-rescue-marker","torn-search-route","empty-stretcher"};
                rule.variants=new[]{Make(p,0),Make(p,1)};AssetDatabase.CreateAsset(rule,Folder+"/Rule.asset");
            }
            rule.afterFixedPlaces=true;EditorUtility.SetDirty(rule);
            if(!p.traces.rules.Contains(rule)){p.traces.rules=p.traces.rules.Concat(new[]{rule}).ToArray();EditorUtility.SetDirty(p.traces);}
            AssetDatabase.SaveAssets();Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        static GameObject Make(RegionAtlasProfile p,int variant){
            string stem="Rescue-"+variant,path=Folder+"/"+stem+".prefab";
            var found=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(found)return found;
            var root=new GameObject("旧救援点 · "+(variant==0?"裂布空橇":"翻倒担架"));
            var wood=new AtlasMesh();var iron=new AtlasMesh();var cloth=new AtlasMesh();var snow=new AtlasMesh();var paint=new AtlasMesh();
            try{
                // An empty rescue sled: two turned-up skis and broken towing shafts.
                foreach(float x in new[]{-.66f,.66f}){
                    Beam(iron,new Vector3(x,.14f,-1.35f),new Vector3(x,.14f,1.15f),.11f);
                    Beam(iron,new Vector3(x,.14f,1.15f),new Vector3(x,.43f,1.6f),.11f);
                    foreach(float z in new[]{-.9f,.8f})Beam(iron,new Vector3(x,.14f,z),new Vector3(x,.5f,z),.075f);
                    Beam(wood,new Vector3(x,.51f,-1.2f),new Vector3(x,.51f,1.3f),.12f);
                }
                for(int i=0;i<6;i++)if(i!=3)wood.Box(new Vector3(0,.49f,-1.1f+i*.43f),new Vector3(1.32f,.1f,.28f),Quaternion.identity);
                Beam(wood,new Vector3(-.66f,.51f,1.25f),new Vector3(-.5f,.18f,2.36f),.09f);
                Beam(wood,new Vector3(.66f,.51f,1.25f),new Vector3(.59f,.4f,1.67f),.09f);
                Beam(wood,new Vector3(1.45f,.13f,.5f),new Vector3(2.2f,.13f,1.3f),.09f);
                // Two poles form a torn, visibly empty canvas stretcher. Variant 1 rests tipped beside the sled.
                var rotation=Quaternion.Euler(0,variant==0?0:-16,variant==0?0:32);
                var offset=variant==0?new Vector3(0,.69f,0):new Vector3(-1.7f,.48f,-.1f);
                Vector3 P(float x,float y,float z)=>offset+rotation*new Vector3(x,y,z);
                foreach(float x in new[]{-.44f,.44f})Beam(wood,P(x,0,-1.35f),P(x,0,1.35f),.075f);
                DoubleQuad(cloth,P(-.42f,0,-1.02f),P(.42f,0,-1.02f),P(.42f,-.08f,-.15f),P(-.42f,-.04f,.12f));
                DoubleQuad(cloth,P(-.42f,-.05f,.39f),P(.42f,-.07f,.1f),P(.42f,0,1.02f),P(-.42f,0,1.02f));
                // Markers point along +Z, which the saved placement faces toward the recorded upslope source.
                for(int i=0;i<3;i++){
                    var a=new Vector3(1.75f-i*.35f,.08f,1.15f+i*.63f);
                    var b=a+new Vector3(i==1?.28f:0,i==2?1.35f:1.8f,0);
                    Beam(wood,a,b,.065f);
                    for(int stripe=0;stripe<2;stripe++)Beam(paint,Vector3.Lerp(a,b,.66f+stripe*.14f),Vector3.Lerp(a,b,.73f+stripe*.14f),.073f);
                    if(i==0)DoubleQuad(cloth,b-new Vector3(0,.12f,0),b+new Vector3(.48f,-.22f,.08f),b+new Vector3(.35f,-.48f,.05f),b-new Vector3(0,.39f,0));
                }
                // An open equipment box, without contents or a promised loot cache.
                var c=new Vector3(1.85f,.1f,-1.28f);
                wood.Box(c,new Vector3(.9f,.14f,.8f),Quaternion.Euler(0,12,0));
                foreach(float x in new[]{-.43f,.43f})wood.Box(c+new Vector3(x,.27f,0),new Vector3(.09f,.47f,.8f),Quaternion.identity);
                wood.Box(c+new Vector3(0,.27f,-.36f),new Vector3(.8f,.47f,.08f),Quaternion.identity);
                wood.Box(c+new Vector3(0,.3f,.55f),new Vector3(.88f,.08f,.74f),Quaternion.Euler(-57,0,0));
                snow.Box(new Vector3(-.1f,.58f,-.78f),new Vector3(.6f,.06f,.55f),Quaternion.identity);
                snow.Box(c+new Vector3(.12f,.10f,.05f),new Vector3(.38f,.05f,.52f),Quaternion.identity);
                Save(wood,"断杆与空木箱",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/WeatheredWood.mat"));
                Save(iron,"拖橇滑架",p.impact.rust);Save(cloth,"撕裂的空担架",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/FadedCanvas.mat"));
                Save(paint,"褪色标杆",p.impact.rust);Save(snow,"积雪",p.landscape.snow);
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Save(AtlasMesh mesh,string name,Material mat){
                    var go=mesh.Build(name,root.transform,mat);var data=go.GetComponent<MeshFilter>().sharedMesh;
                    if(data.vertices.Any(v=>new Vector2(v.x,v.z).magnitude>3.6f||v.y<-.01f))throw new InvalidDataException("救援现场越出占地："+name);
                    AssetDatabase.CreateAsset(data,Folder+"/"+stem+"-"+name+".asset");
                    var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float width)=>m.Box((a+b)*.5f,new Vector3(width,width,(b-a).magnitude),Quaternion.LookRotation(b-a));
        static void DoubleQuad(AtlasMesh m,Vector3 a,Vector3 b,Vector3 c,Vector3 d){m.Quad(a,b,c,d);m.Quad(d,c,b,a);}
    }
}
