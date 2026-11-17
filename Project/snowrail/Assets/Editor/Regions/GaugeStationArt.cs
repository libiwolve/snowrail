using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class GaugeStationArt
    {
        public const string Folder=AtlasTraceAssets.Folder+"/GaugeStation";
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var rule=p.traces.rules.Single(r=>r.id=="confluence-gauge");
            rule.variants=new[]{Make(p,rule,0),Make(p,rule,1)};
            EditorUtility.SetDirty(rule);AssetDatabase.SaveAssets();
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        static GameObject Make(RegionAtlasProfile p,AtlasTraceRule rule,int variant){
            string stem="OldGauge-"+variant,path=Folder+"/"+stem+".prefab";
            var found=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(found)return found;
            var root=new GameObject("冻河旧量水架 · "+variant);
            var wood=new AtlasMesh();var iron=new AtlasMesh();var cable=new AtlasMesh();
            var enamel=new AtlasMesh();var marks=new AtlasMesh();var snow=new AtlasMesh();
            try{
                // The existing +Z orientation faces the recorded confluence; all pieces stay on dry land.
                var left=new Vector3(-1.12f,1.90f,.42f);
                var right=new Vector3(.74f,variant==0?1.90f:1.60f,.42f);
                Beam(wood,new Vector3(-1.12f,.08f,.42f),left,.16f);
                Beam(wood,new Vector3(.86f,.08f,.42f),right,.16f);
                Beam(wood,left+Vector3.left*.12f,right+Vector3.right*.18f,.17f);
                Beam(wood,new Vector3(-1.12f,1.18f,.42f),left+Vector3.right*.48f,.10f);
                Beam(wood,new Vector3(.86f,1.12f,.42f),right+Vector3.left*.40f,.10f);
                foreach(float x in new[]{-1.12f,.86f}){
                    Box(wood,x,.09f,.15f,.22f,.16f,1.1f);
                    Beam(iron,new Vector3(x,.12f,-.36f),new Vector3(x,.68f,.42f),.045f);
                }
                for(int k=0;k<5;k++){
                    if(k==3)continue;
                    wood.Box(new Vector3(-.20f,.09f,-.18f-k*.25f),new Vector3(1.4f,.13f,.19f),Quaternion.Euler(0,k==4?variant*12:0,0));
                }
                // Porcelain gauge face and worn black/red graduations, readable without invented numbers.
                Box(enamel,-1.12f,.96f,.53f,.27f,1.65f,.045f);
                for(int k=0;k<11;k++){
                    if(k==7)continue;
                    float width=k%5==0?.24f:.12f;
                    Box(k%5==0?iron:marks,-1.24f+width*.5f,.22f+k*.145f,.562f,width,.026f,.015f);
                }
                Box(iron,-1.20f,1.45f,.57f,.055f,.16f,.018f);
                Box(iron,-1.01f,.38f,.57f,.045f,.10f,.018f);
                // Open-spoked crank and drum replace the former solid placeholder cube.
                var drum=new Vector3(.60f,.86f,.69f);
                foreach(float x in new[]{.32f,.87f}){
                    Beam(iron,new Vector3(x,.11f,.32f),new Vector3(x,.92f,.69f),.07f);
                    Beam(iron,new Vector3(x,.11f,1.00f),new Vector3(x,.92f,.69f),.07f);
                    Ring(iron,new Vector3(x,.86f,.69f),.28f,.045f,Quaternion.Euler(0,90,0),true);
                }
                Beam(iron,drum+Vector3.left*.34f,drum+Vector3.right*.46f,.10f);
                for(int k=0;k<6;k++)Ring(cable,drum+Vector3.right*(-.20f+k*.078f),.15f,.028f,Quaternion.Euler(0,90,0),false);
                var crank=drum+Vector3.right*.48f;
                Beam(iron,crank,crank+new Vector3(0,-.27f,.14f),.055f);
                Beam(wood,crank+new Vector3(0,-.27f,.14f),crank+new Vector3(.23f,-.27f,.14f),.07f);
                var pulley=Vector3.Lerp(left,right,.56f)+new Vector3(0,-.17f,.20f);
                Ring(iron,pulley,.16f,.038f,Quaternion.identity,true);
                Beam(cable,drum+new Vector3(0,.15f,0),pulley+Vector3.left*.13f,.018f);
                Beam(cable,pulley+Vector3.right*.14f,pulley+new Vector3(.20f,-.76f,.04f),.018f);
                for(int k=0;k<3;k++)Beam(cable,pulley+new Vector3(.20f,-.76f,.04f),pulley+new Vector3(.16f+k*.04f,-.94f,.02f+k*.02f),.012f);
                // An empty, open-front cabinet. The old ledger is only a visual hook, not a reward container.
                Box(iron,1.48f,.56f,-.86f,.69f,1.04f,.05f);
                foreach(float x in new[]{1.15f,1.81f})Box(iron,x,.56f,-.58f,.05f,1.04f,.57f);
                foreach(float y in new[]{.06f,.43f,1.08f})Box(iron,1.48f,y,-.58f,.70f,.055f,.57f);
                var hinge=new Vector3(1.82f,.56f,-.29f);var doorTurn=Quaternion.Euler(0,65,0);
                iron.Box(hinge+doorTurn*Vector3.right*.30f,new Vector3(.6f,.99f,.045f),doorTurn);
                Box(enamel,1.41f,.48f,-.48f,.33f,.045f,.25f);
                for(int k=0;k<3;k++)Box(marks,1.41f,.507f,-.56f+k*.05f,.22f,.007f,.012f);
                Box(snow,1.42f,1.13f,-.62f,.58f,.055f,.44f);
                Box(snow,-.26f,.18f,-.66f,.62f,.055f,.45f);
                Beam(snow,left+new Vector3(.14f,.11f,0),right+new Vector3(-.22f,.11f,0),.075f);
                if(variant==1)wood.Box(new Vector3(-1.65f,.08f,-.74f),new Vector3(.14f,.14f,1.1f),Quaternion.Euler(0,-26,0));
                Save(wood,"残木架与踏板",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/WeatheredWood.mat"));
                Save(iron,"绞盘与敞开记录柜",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/Rust.mat"));
                Save(cable,"卷线与断缆",p.bridges.steel);Save(marks,"褪色刻度",p.bridges.steel);
                Save(enamel,"旧标尺与记录簿",AssetDatabase.LoadAssetAtPath<Material>(RegionAtlasScene.Art+"/RouteReports/OldPaper.mat"));
                Save(snow,"架上残雪",p.landscape.snow);
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Save(AtlasMesh mesh,string name,Material material){
                    if(!material)throw new InvalidDataException("量水架缺少材质："+name);
                    var go=mesh.Build(name,root.transform,material);var m=go.GetComponent<MeshFilter>().sharedMesh;
                    if(m.vertices.Any(v=>new Vector2(v.x,v.z).magnitude>rule.radius||v.y<-.01f))throw new InvalidDataException("量水架超出原干地占地："+name);
                    AssetDatabase.CreateAsset(m,Folder+"/"+stem+"-"+name+".asset");
                    var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static void Box(AtlasMesh m,float x,float y,float z,float w,float h,float d)=>m.Box(new Vector3(x,y,z),new Vector3(w,h,d),Quaternion.identity);
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float width)=>m.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
        static void Ring(AtlasMesh m,Vector3 center,float radius,float width,Quaternion rotation,bool spokes){
            const int count=12;
            Vector3 P(int i)=>center+rotation*new Vector3(Mathf.Cos(i*Mathf.PI*2/count),Mathf.Sin(i*Mathf.PI*2/count),0)*radius;
            for(int i=0;i<count;i++){Beam(m,P(i),P(i+1),width);if(spokes&&i%3==0)Beam(m,center,P(i),width*.75f);}
        }
    }
}
