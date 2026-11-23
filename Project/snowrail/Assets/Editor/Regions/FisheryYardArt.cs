using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class FisheryYardArt
    {
        public const string Folder=SettlementArtAssets.Folder+"/FisheryYards";
        public const string Original=SettlementArtAssets.Folder+"/FishRacksAndSmokehouse.prefab";
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild()
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var original=AssetDatabase.LoadAssetAtPath<GameObject>(Original);
            if(!original)throw new InvalidDataException("缺少原渔业模板");
            var suspended=p.supplyArt.replacements.Single(e=>e.operating==original).suspended;
            var variants=new[]{Make(p,original,0),Make(p,original,1)};int count=0;
            foreach(var rule in p.settlementArt.rules.Where(r=>r.livelihood=="fishing"))for(int i=0;i<rule.variants.Length;i++){
                var combo=rule.variants[i];combo.modules.Single(m=>m.prefab==original||variants.Contains(m.prefab)).prefab=variants[i%2];
                EditorUtility.SetDirty(combo);count++;
            }
            if(count!=8)throw new InvalidDataException("渔业模板应接入八份组合");
            // Every new source keeps the same existing supply-state replacement, including old-world fallback.
            p.supplyArt.replacements=p.supplyArt.replacements.Where(e=>!variants.Contains(e.operating))
                .Concat(variants.Select(v=>new AtlasSupplyArtEntry{operating=v,suspended=suspended})).ToArray();
            EditorUtility.SetDirty(p.supplyArt);p.Validate();AssetDatabase.SaveAssets();
            BuildSavedSources();
        }
        public static void BuildSavedSources(){Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}}
        static GameObject Make(RegionAtlasProfile p,GameObject original,int variant)
        {
            string name=variant==0?"挂鱼架与旧熏房":"垂网架与六边鱼筐",path=Folder+"/"+name+".prefab";
            var root=new GameObject(name);var wood=new AtlasMesh();var iron=new AtlasMesh();var rope=new AtlasMesh();
            var catchMesh=new AtlasMesh();var snow=new AtlasMesh();var dark=new AtlasMesh();
            try{
                foreach(float x in new[]{-1.83f,.65f}){
                    Beam(wood,new Vector3(x,0,0),new Vector3(x,2.27f,0),.14f);
                    Beam(wood,new Vector3(x,.05f,.56f),new Vector3(x,1.19f,0),.11f);
                    Beam(wood,new Vector3(x,.05f,-.30f),new Vector3(x,.76f,0),.10f);
                }
                Box(wood,new Vector3(-.59f,2.15f,0),new Vector3(2.75f,.16f,.17f));
                Box(snow,new Vector3(-.94f,2.26f,.025f),new Vector3(1.77f,.065f,.17f));
                var fishPositions=variant==0?new[]{-1.53f,-.94f,-.35f,.24f}:new[]{-.03f,.43f};
                for(int i=0;i<fishPositions.Length;i++){
                    float x=fishPositions[i],top=1.92f-(i%2)*.10f;
                    Beam(rope,new Vector3(x,2.08f,0),new Vector3(x,top,-.08f),.024f);
                    Fish(new Vector3(x,top-.50f,-.08f),1-(i%2)*.12f);
                }
                if(variant==1){
                    // Diamond meshes follow a sagging cloth outline rather than a rectangular fence.
                    Vector3 Net(float u,float v)=>new Vector3(-1.73f+u*1.31f,.44f+v*1.60f-.30f*Mathf.Sin(u*Mathf.PI)*(.3f+.7f*v),.05f+.14f*Mathf.Sin(u*Mathf.PI)*(1-v));
                    const int columns=5,rows=5;
                    for(int y=0;y<rows;y++)for(int x=0;x<columns;x++){
                        float u=x/(float)columns,v=y/(float)rows,uu=(x+1)/(float)columns,vv=(y+1)/(float)rows;
                        Beam(rope,Net(u,v),Net(uu,vv),.018f);Beam(rope,Net(uu,v),Net(u,vv),.018f);
                    }
                    for(int i=0;i<columns;i++)Beam(rope,Net(i/(float)columns,1),Net((i+1)/(float)columns,1),.034f);
                    Beam(rope,Net(0,0),Net(0,1),.03f);Beam(rope,Net(1,0),Net(1,1),.03f);
                }else{
                    // A folded net lies below the empty part of the rack, leaving fish silhouettes uncluttered.
                    for(int k=0;k<6;k++){
                        var a=new Vector3(-1.54f+k*.25f,.055f+Mathf.Abs(k-2)*.012f,.53f);
                        Beam(rope,a,a+new Vector3(.15f,.015f,.40f),.025f);
                    }
                    for(int k=0;k<3;k++)Beam(rope,new Vector3(-1.50f,.07f,.59f+k*.12f),new Vector3(-.17f,.07f,.64f+k*.12f),.025f);
                }
                // Closed working door, slatted siding and a capped cold flue; no fire/smoke or production simulation.
                Box(dark,new Vector3(1.63f,.58f,0),new Vector3(1.10f,1.16f,1.12f));
                foreach(float z in new[]{-.58f,.58f})for(int k=0;k<5;k++){
                    if(z<0&&k>0&&k<4)continue;
                    Box(wood,new Vector3(1.12f+k*.255f,.58f,z),new Vector3(.23f,1.16f,.08f));
                }
                foreach(float x in new[]{1.06f,2.20f})for(int k=0;k<5;k++)Box(wood,new Vector3(x,.58f,-.48f+k*.24f),new Vector3(.08f,1.16f,.22f));
                Box(iron,new Vector3(1.63f,.55f,-.625f),new Vector3(.70f,1.03f,.06f));
                foreach(float y in new[]{.26f,.87f})Box(wood,new Vector3(1.63f,y,-.67f),new Vector3(.77f,.075f,.06f));
                Beam(iron,new Vector3(1.86f,.50f,-.71f),new Vector3(1.86f,.69f,-.71f),.045f);
                foreach(float x in new[]{1.18f,1.63f,2.08f}){
                    iron.Box(new Vector3(x,1.26f,.01f),new Vector3(.44f,.085f,1.34f),Quaternion.Euler(-7,0,0));
                    snow.Box(new Vector3(x-.035f,1.34f,.17f),new Vector3(.35f,.065f,.99f),Quaternion.Euler(-7,0,0));
                }
                Box(iron,new Vector3(1.97f,1.61f,.35f),new Vector3(.17f,.74f,.17f));
                Box(iron,new Vector3(1.97f,2.0f,.35f),new Vector3(.29f,.06f,.29f));
                // Open hexagonal basket; its contents are deliberately not a stockpile or loot promise.
                var basket=new Vector3(-.72f,.05f,1.03f);float r=.43f;
                for(int k=0;k<6;k++){
                    float a=k*Mathf.PI/3,b=(k+1)*Mathf.PI/3;
                    var u=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*r;var v=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b))*r;
                    dark.Triangle(basket,basket+v,basket+u);
                    for(int h=0;h<3;h++)Beam(wood,basket+u+Vector3.up*(.07f+h*.13f),basket+v+Vector3.up*(.07f+h*.13f),.055f);
                    Beam(wood,basket+u,basket+u+Vector3.up*.36f,.055f);
                    if(k<2)Beam(snow,basket+u+Vector3.up*.38f,basket+v+Vector3.up*.38f,.065f);
                }
                foreach(float radius in new[]{.13f,.21f})for(int k=0;k<8;k++){
                    float a=k*Mathf.PI/4,b=(k+1)*Mathf.PI/4;var at=new Vector3(.21f,.04f,.95f);
                    Beam(rope,at+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*radius,at+new Vector3(Mathf.Cos(b),0,Mathf.Sin(b))*radius,.032f);
                }
                Attach(wood,"旧木鱼架与筐",p.landscape.timber);Attach(iron,"熏房旧铁件",p.landscape.railSteel);
                Attach(rope,"渔网与绳",p.landscape.railSteel);Attach(catchMesh,"少量挂鱼",FishMaterial());
                Attach(snow,"鱼架残雪",p.landscape.snow);Attach(dark,"熏房与空筐暗面",AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/WinterCoalMineExterior/封闭井口暗面.mat"));
                var from=SettlementArtAssets.Bounds(root);var to=SettlementArtAssets.Bounds(original);
                var scale=new Vector3(to.size.x/from.size.x,to.size.y/from.size.y,to.size.z/from.size.z);
                foreach(var filter in root.GetComponentsInChildren<MeshFilter>()){
                    var mesh=filter.sharedMesh;mesh.vertices=mesh.vertices.Select(v=>to.min+Vector3.Scale(v-from.min,scale)).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
                    string meshPath=Folder+"/"+name+"-"+filter.name+".asset";
                    var saved=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                    if(saved){EditorUtility.CopySerialized(mesh,saved);Object.DestroyImmediate(mesh);filter.sharedMesh=saved;EditorUtility.SetDirty(saved);}
                    else AssetDatabase.CreateAsset(mesh,meshPath);
                    var owner=filter.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Attach(AtlasMesh m,string label,Material material){if(!material)throw new InvalidDataException("渔业外观缺少材质："+label);m.Build(label,root.transform,material);}
                void Fish(Vector3 center,float scaleFish){
                    var top=center+Vector3.up*.32f*scaleFish;var head=center-Vector3.up*.43f*scaleFish;
                    var points=new[]{Vector3.left*.095f,Vector3.back*.055f,Vector3.right*.095f,Vector3.forward*.055f};
                    for(int k=0;k<4;k++){
                        var a=center+points[k]*scaleFish;var b=center+points[(k+1)%4]*scaleFish;
                        catchMesh.Triangle(top,b,a);catchMesh.Triangle(head,a,b);
                    }
                    var tip=center+Vector3.up*.49f*scaleFish;
                    var left=tip+Vector3.left*.10f*scaleFish;var right=tip+Vector3.right*.10f*scaleFish;
                    catchMesh.Triangle(top,left,right);catchMesh.Triangle(top,right,left);
                    catchMesh.Triangle(center+Vector3.left*.09f*scaleFish,center+new Vector3(-.16f,.06f,0)*scaleFish,head);
                    catchMesh.Triangle(center+Vector3.left*.09f*scaleFish,head,center+new Vector3(-.16f,.06f,0)*scaleFish);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static Material FishMaterial(){
            string path=Folder+"/DriedFish.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m)return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",new Color(.38f,.44f,.42f));m.SetFloat("_Smoothness",.05f);AssetDatabase.CreateAsset(m,path);return m;
        }
        static void Box(AtlasMesh m,Vector3 at,Vector3 size)=>m.Box(at,size,Quaternion.identity);
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float width)=>m.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
    }
}
