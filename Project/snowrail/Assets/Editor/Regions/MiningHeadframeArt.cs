using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class MiningHeadframeArt
    {
        public const string Folder=SettlementArtAssets.Folder+"/MineHeadframes";
        public const string Original="Assets/Art/WinterCoalMineExterior/煤矿竖井与提升架.prefab";
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild()
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var original=AssetDatabase.LoadAssetAtPath<GameObject>(Original);
            if(!original)throw new InvalidDataException("缺少原煤矿井架");
            var variants=new[]{Make(p,original,0),Make(p,original,1)};int changed=0;
            foreach(var rule in p.settlementArt.rules.Where(r=>r.livelihood=="coal"))
                for(int i=0;i<rule.variants.Length;i++){
                    var combo=rule.variants[i];
                    var module=combo.modules.Single(m=>m.prefab==original||variants.Contains(m.prefab));
                    module.prefab=variants[(i+(rule.scale=="Town"?1:0))%variants.Length];EditorUtility.SetDirty(combo);changed++;
                }
            if(changed!=8)throw new InvalidDataException("四级矿业聚落应接入八份组合");
            p.Validate();AssetDatabase.SaveAssets();
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }

        static GameObject Make(RegionAtlasProfile p,GameObject original,int variant)
        {
            string name=variant==0?"木撑单轮井架":"钢撑双轮井架",path=Folder+"/"+name+".prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing;
            var root=new GameObject(name);var wood=new AtlasMesh();var steel=new AtlasMesh();var rust=new AtlasMesh();
            var stone=new AtlasMesh();var dark=new AtlasMesh();var snow=new AtlasMesh();
            var structure=variant==0?wood:steel;
            try{
                // Six-sided closed mouth is a surface cue, not an excavated underground room.
                Ring(stone,new Vector3(0,.18f,0),1.08f,.72f,.30f,6,Quaternion.Euler(90,0,0));
                Ring(dark,new Vector3(0,.08f,0),.74f,0,.06f,6,Quaternion.Euler(90,0,0));
                foreach(float z in new[]{-.78f,.78f})foreach(float side in new[]{-1f,1f}){
                    var foot=new Vector3(side*1.65f,.20f,z);var top=new Vector3(side*.55f,5.65f,z*.77f);
                    Box(stone,foot-Vector3.up*.10f,new Vector3(.60f,.20f,.58f));
                    Beam(structure,foot,top,variant==0?.25f:.19f);
                    Box(rust,Vector3.Lerp(foot,top,.07f),new Vector3(.31f,.24f,.31f));
                }
                foreach(float z in new[]{-.78f,.78f}){
                    foreach(float h in new[]{2.2f,4.35f}){
                        float x=Mathf.Lerp(1.65f,.55f,h/5.65f);
                        Beam(structure,new Vector3(-x,h,z),new Vector3(x,h,z),.16f);
                    }
                    Beam(rust,new Vector3(-1.5f,.7f,z),new Vector3(1.17f,2.2f,z),.095f);
                    Beam(rust,new Vector3(1.5f,.7f,z),new Vector3(-1.17f,2.2f,z),.095f);
                    Beam(steel,new Vector3(-1.17f,2.2f,z),new Vector3(.8f,4.35f,z),.09f);
                    if(variant==1)Beam(steel,new Vector3(1.17f,2.2f,z),new Vector3(-.8f,4.35f,z),.09f);
                }
                // Exposed sheaves sit above the narrow maintenance deck; no broad roof hides them in the map view.
                foreach(float z in variant==0?new[]{0f}:new[]{-.39f,.39f}){
                    float radius=variant==0?.98f:.86f;
                    var wheel=new Vector3(0,5.68f,z);
                    Ring(rust,wheel,radius,radius-.15f,.13f,12,Quaternion.identity);
                    for(int k=0;k<6;k++){
                        float a=(k*60+(variant==0?0:15))*Mathf.Deg2Rad;
                        Beam(steel,wheel,wheel+new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*(radius-.12f),.085f);
                    }
                    Ring(steel,wheel,.19f,0,.26f,6,Quaternion.identity);
                    Beam(dark,wheel+Vector3.left*(radius-.05f),new Vector3(-radius+.05f,.45f,z),.045f);
                    Beam(dark,wheel+Vector3.right*(radius-.05f),new Vector3(1.38f,.75f,1.43f),.045f);
                }
                Beam(steel,new Vector3(0,5.68f,-.92f),new Vector3(0,5.68f,.92f),.18f);
                foreach(float z in new[]{-.78f,.78f}){
                    Box(steel,new Vector3(0,5.68f,z),new Vector3(.4f,.3f,.26f));
                    Beam(structure,new Vector3(-.55f,5.55f,z),new Vector3(.55f,5.55f,z),.21f);
                }
                for(int i=0;i<5;i++)Box(wood,new Vector3(-.63f+i*.31f,4.49f,.83f),new Vector3(.27f,.11f,.68f));
                foreach(float x in new[]{-.76f,.76f})Beam(steel,new Vector3(x,4.48f,1.12f),new Vector3(x,5.12f,1.12f),.065f);
                Beam(steel,new Vector3(-.76f,5.12f,1.12f),new Vector3(variant==0?.32f:.76f,5.12f,1.12f),.065f);
                Box(snow,new Vector3(-.46f,4.57f,.86f),new Vector3(.50f,.055f,.52f));
                // Narrow external ladder, grounded winch and partially exposed cage.
                foreach(float x in new[]{.94f,1.39f})Beam(steel,new Vector3(x,.15f,1.15f),new Vector3(x-.42f,4.48f,.94f),.06f);
                for(int k=0;k<12;k++){
                    var at=Vector3.Lerp(new Vector3(.94f,.15f,1.15f),new Vector3(.52f,4.48f,.94f),.035f+k*.079f);
                    Beam(steel,at,at+Vector3.right*.45f,.055f);
                }
                Box(stone,new Vector3(1.38f,.15f,1.43f),new Vector3(1.1f,.30f,.88f));
                Ring(dark,new Vector3(1.38f,.75f,1.43f),.29f,0,.64f,12,Quaternion.Euler(0,90,0));
                foreach(float x in new[]{1.01f,1.75f}){
                    Ring(rust,new Vector3(x,.75f,1.43f),.39f,0,.08f,12,Quaternion.Euler(0,90,0));
                    Box(steel,new Vector3(x,.40f,1.43f),new Vector3(.16f,.48f,.4f));
                }
                foreach(float x in new[]{-.36f,.36f})foreach(float z in new[]{-.3f,.3f})Beam(steel,new Vector3(x,.35f,z),new Vector3(x,1.67f,z),.065f);
                Box(steel,new Vector3(0,1.67f,0),new Vector3(.82f,.09f,.70f));
                Box(wood,new Vector3(0,.37f,0),new Vector3(.80f,.09f,.68f));
                foreach(float x in new[]{-1.12f,1.12f}){
                    Box(wood,new Vector3(x,.28f,0),new Vector3(.30f,.1f,1.35f));
                    foreach(float z in new[]{-.53f,.53f})Beam(rust,new Vector3(x,.3f,z),new Vector3(x,1.05f,z),.065f);
                    Beam(rust,new Vector3(x,1.05f,-.53f),new Vector3(x,1.05f,.53f),.065f);
                }
                foreach(float x in new[]{-.55f,.55f})Box(snow,new Vector3(x,.36f,-.74f),new Vector3(.38f,.07f,.25f));
                Box(snow,new Vector3(-1.65f,.24f,-.78f),new Vector3(.45f,.08f,.40f));
                Box(snow,new Vector3(1.37f,.33f,1.60f),new Vector3(.82f,.07f,.39f));
                Attach(wood,"旧木踏板与支撑",p.landscape.timber);Attach(steel,"井架铁构与轮辐",p.landscape.railSteel);
                Attach(rust,"旧提升轮与护栏",p.impact.rust);Attach(stone,"六边井圈与基座",p.scenery.exposedRock);
                Attach(dark,"井面与钢缆",AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/WinterCoalMineExterior/封闭井口暗面.mat"));
                Attach(snow,"残雪",p.landscape.snow);
                // Retain the previous envelope and module transforms so all layers share the same support bounds.
                var from=SettlementArtAssets.Bounds(root);var to=SettlementArtAssets.Bounds(original);
                var scale=new Vector3(to.size.x/from.size.x,to.size.y/from.size.y,to.size.z/from.size.z);
                foreach(var filter in root.GetComponentsInChildren<MeshFilter>()){
                    var mesh=filter.sharedMesh;mesh.vertices=mesh.vertices.Select(v=>to.min+Vector3.Scale(v-from.min,scale)).ToArray();
                    mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,Folder+"/"+name+"-"+filter.name+".asset");
                    var owner=filter.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Attach(AtlasMesh m,string key,Material material){if(!material)throw new InvalidDataException("矿井外观缺少材质："+key);m.Build(key,root.transform,material);}
            }finally{Object.DestroyImmediate(root);}
        }
        static void Box(AtlasMesh m,Vector3 at,Vector3 size)=>m.Box(at,size,Quaternion.identity);
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float width)=>m.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
        static void Ring(AtlasMesh m,Vector3 p,float outer,float inner,float depth,int sides,Quaternion rotation)
        {
            Vector3 Point(float r,int k,float z)=>p+rotation*new Vector3(r*Mathf.Cos(k*Mathf.PI*2/sides),r*Mathf.Sin(k*Mathf.PI*2/sides),z);
            for(int k=0;k<sides;k++){
                var a=Point(outer,k,depth*.5f);var b=Point(outer,k+1,depth*.5f);var c=Point(inner,k+1,depth*.5f);var d=Point(inner,k,depth*.5f);
                var aa=Point(outer,k,-depth*.5f);var bb=Point(outer,k+1,-depth*.5f);var cc=Point(inner,k+1,-depth*.5f);var dd=Point(inner,k,-depth*.5f);
                if(inner==0){m.Triangle(a,b,c);m.Triangle(aa,cc,bb);}else{m.Quad(a,b,c,d);m.Quad(aa,dd,cc,bb);m.Quad(d,c,cc,dd);}
                m.Quad(a,aa,bb,b);
            }
        }
    }
}
