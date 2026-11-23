using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class ForestryYardArt
    {
        public const string Folder=SettlementArtAssets.Folder+"/ForestryYards";
        public const string Original=SettlementArtAssets.Folder+"/TimberSawYard.prefab";
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild()
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var original=AssetDatabase.LoadAssetAtPath<GameObject>(Original);
            if(!original)throw new InvalidDataException("缺少原林业作业模板");
            var variants=new[]{Make(p,original,0),Make(p,original,1)};int changed=0;
            foreach(var rule in p.settlementArt.rules.Where(r=>r.livelihood=="forestry"))
                for(int i=0;i<rule.variants.Length;i++){
                    var combo=rule.variants[i];
                    combo.modules.Single(m=>m.prefab==original||variants.Contains(m.prefab)).prefab=variants[i%2];
                    EditorUtility.SetDirty(combo);changed++;
                }
            if(changed!=8)throw new InvalidDataException("林业外观需要接入四级八份组合");
            p.Validate();AssetDatabase.SaveAssets();
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        static GameObject Make(RegionAtlasProfile p,GameObject original,int variant)
        {
            string name=variant==0?"锯马长锯与六棱木垛":"旧圆锯台与板材垛",path=Folder+"/"+name+".prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing;
            var root=new GameObject(name);var wood=new AtlasMesh();var cut=new AtlasMesh();var iron=new AtlasMesh();
            var blade=new AtlasMesh();var dark=new AtlasMesh();var snow=new AtlasMesh();
            try{
                // Hexagonal bark and visible end grain read as logs at the ordinary map angle.
                foreach(float z in new[]{-.95f,.76f})Box(wood,new Vector3(-1.13f,.07f,z),new Vector3(1.62f,.14f,.18f));
                int rows=variant==0?3:2;
                for(int row=0;row<rows;row++)for(int k=0;k<3-row;k++){
                    var center=new Vector3(-1.65f+k*.48f+row*.24f,.35f+row*.42f,-.25f+(k%2)*.08f);
                    Log(center,.245f,2.18f-row*.14f,Quaternion.identity);
                    if(row==rows-1)SnowCap(center+Vector3.up*.225f,.22f,1.45f-row*.18f);
                }
                foreach(float x in new[]{-1.93f,-.39f})foreach(float z in new[]{-.91f,.65f})
                    Beam(wood,new Vector3(x,.10f,z),new Vector3(x,.63f,z),.10f);
                // Keep broad snow on the ground, not an opaque lid over the whole timber pile.
                SnowCap(new Vector3(-1.68f,.08f,.96f),.46f,.45f);
                if(variant==0){
                    foreach(float z in new[]{-.42f,.72f}){
                        Beam(wood,new Vector3(.52f,.02f,z),new Vector3(1.28f,.81f,z),.11f);
                        Beam(wood,new Vector3(1.48f,.02f,z),new Vector3(.72f,.81f,z),.11f);
                        Beam(wood,new Vector3(.62f,.30f,z),new Vector3(1.38f,.30f,z),.09f);
                    }
                    Beam(wood,new Vector3(1,.3f,-.46f),new Vector3(1,.3f,.76f),.1f);
                    Log(new Vector3(1,.83f,.18f),.19f,2.0f,Quaternion.identity);
                    // A crosscut saw rests across the log: two handles and downward teeth, no moving machine.
                    Box(blade,new Vector3(1,1.075f,-.38f),new Vector3(1.50f,.14f,.035f));
                    for(int k=0;k<12;k++){
                        float x=.26f+k*.125f;
                        Tooth(blade,new Vector3(x,1.005f,-.38f),new Vector3(x+.105f,1.005f,-.38f),new Vector3(x+.04f,.925f,-.38f),.035f);
                    }
                    foreach(float x in new[]{.20f,1.80f}){
                        Box(wood,new Vector3(x,1.16f,-.38f),new Vector3(.11f,.43f,.10f));
                        Box(iron,new Vector3(x,1.045f,-.38f),new Vector3(.15f,.12f,.12f));
                    }
                }else{
                    foreach(float x in new[]{.38f,1.65f})foreach(float z in new[]{-.17f,.61f})
                        Beam(wood,new Vector3(x,.02f,z),new Vector3(x,.67f,z),.115f);
                    foreach(float z in new[]{-.16f,.61f})Beam(wood,new Vector3(.30f,.28f,z),new Vector3(1.75f,.28f,z),.09f);
                    foreach(float z in new[]{-.12f,.53f})Box(wood,new Vector3(1,.70f,z),new Vector3(1.98f,.12f,.35f));
                    var center=new Vector3(.98f,.78f,.20f);
                    Disk(blade,center,.38f,.035f,24,Quaternion.identity);
                    for(int k=0;k<24;k++){
                        float a=k*Mathf.PI/12,b=(k+.78f)*Mathf.PI/12,c=(k+.30f)*Mathf.PI/12;
                        Tooth(blade,center+new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*.378f,
                            center+new Vector3(Mathf.Cos(b),Mathf.Sin(b),0)*.378f,
                            center+new Vector3(Mathf.Cos(c),Mathf.Sin(c),0)*.43f,.035f);
                    }
                    Disk(iron,center,.09f,.13f,6,Quaternion.identity);
                    Disk(iron,new Vector3(1.65f,.30f,.29f),.23f,.10f,8,Quaternion.identity);
                    Beam(dark,new Vector3(1.01f,.90f,.29f),new Vector3(1.83f,.44f,.29f),.035f);
                    Beam(dark,new Vector3(.90f,.67f,.29f),new Vector3(1.49f,.13f,.29f),.035f);
                    Box(iron,new Vector3(1.67f,.25f,.70f),new Vector3(.50f,.48f,.36f));
                    Box(cut,new Vector3(.94f,.79f,-.11f),new Vector3(1.78f,.10f,.28f));
                    Box(iron,new Vector3(.85f,.84f,.61f),new Vector3(1.40f,.08f,.055f));
                    SnowCap(new Vector3(1.64f,.79f,.56f),.30f,.24f);
                }
                // Air gaps and cross-battens distinguish sawn boards from the neighbouring roundwood.
                for(int layer=0;layer<3;layer++){
                    foreach(float z in new[]{-1.28f,-1.02f})Box(cut,new Vector3(.96f,.07f+layer*.13f,z),new Vector3(1.65f-(layer%2)*.08f,.10f,.21f));
                    if(layer<2)foreach(float x in new[]{.40f,1.48f})Box(wood,new Vector3(x,.14f+layer*.13f,-1.15f),new Vector3(.07f,.04f,.57f));
                }
                SnowCap(new Vector3(.66f,.39f,-1.12f),.65f,.42f);
                var strip=new Vector3(-.03f,.045f,.93f);
                wood.Box(strip,new Vector3(.15f,.085f,.67f),Quaternion.Euler(0,-22,0));
                cut.Box(strip+new Vector3(.18f,0,.02f),new Vector3(.11f,.07f,.51f),Quaternion.Euler(0,19,0));
                Attach(wood,"树皮与旧木",p.landscape.timber);
                Attach(cut,"原木切面与板材",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/RoadsideWork/CutWood.mat"));
                Attach(iron,"旧铁件",p.landscape.railSteel);Attach(blade,"可见锯齿",BladeMaterial());
                Attach(dark,"锯缝与传动带",AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/WinterCoalMineExterior/封闭井口暗面.mat"));
                Attach(snow,"局部覆雪",p.landscape.snow);
                var from=SettlementArtAssets.Bounds(root);var to=SettlementArtAssets.Bounds(original);
                var scale=new Vector3(to.size.x/from.size.x,to.size.y/from.size.y,to.size.z/from.size.z);
                foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
                    var mesh=f.sharedMesh;mesh.vertices=mesh.vertices.Select(v=>to.min+Vector3.Scale(v-from.min,scale)).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
                    AssetDatabase.CreateAsset(mesh,Folder+"/"+name+"-"+f.name+".asset");
                    var owner=f.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Attach(AtlasMesh m,string label,Material mat){if(!mat)throw new InvalidDataException("林业外观缺少材质："+label);m.Build(label,root.transform,mat);}
                void SnowCap(Vector3 at,float width,float length){
                    snow.Box(at,new Vector3(width,.07f,length*.65f),Quaternion.identity);
                    snow.Box(at+new Vector3(width*.08f,-.015f,length*.25f),new Vector3(width*.7f,.07f,length*.4f),Quaternion.identity);
                }
                void Log(Vector3 center,float radius,float length,Quaternion rotation){
                    Disk(wood,center,radius,length,6,rotation);
                    foreach(float side in new[]{-1f,1f}){
                        var end=center+rotation*Vector3.forward*(side*(length*.5f+.005f));
                        Disk(cut,end,radius*.82f,.016f,6,rotation);
                        Beam(dark,end+rotation*new Vector3(-radius*.18f,-radius*.11f,side*.013f),end+rotation*new Vector3(radius*.36f,radius*.20f,side*.013f),.014f);
                    }
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static Material BladeMaterial(){
            string path=Folder+"/OldSawSteel.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m)return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",new Color(.40f,.47f,.49f));m.SetFloat("_Metallic",.35f);m.SetFloat("_Smoothness",.12f);
            AssetDatabase.CreateAsset(m,path);return m;
        }
        static void Box(AtlasMesh m,Vector3 at,Vector3 size)=>m.Box(at,size,Quaternion.identity);
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float width)=>m.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
        static void Disk(AtlasMesh m,Vector3 p,float r,float depth,int sides,Quaternion q){
            var front=p+q*Vector3.forward*(depth*.5f);var back=p-q*Vector3.forward*(depth*.5f);
            for(int k=0;k<sides;k++){
                var u=q*new Vector3(Mathf.Cos(k*Mathf.PI*2/sides),Mathf.Sin(k*Mathf.PI*2/sides),0)*r;
                var v=q*new Vector3(Mathf.Cos((k+1)*Mathf.PI*2/sides),Mathf.Sin((k+1)*Mathf.PI*2/sides),0)*r;
                m.Triangle(front,front+u,front+v);m.Triangle(back,back+v,back+u);m.Quad(front+u,back+u,back+v,front+v);
            }
        }
        static void Tooth(AtlasMesh m,Vector3 a,Vector3 b,Vector3 c,float depth){
            var d=Vector3.forward*(depth*.5f);m.Triangle(a+d,b+d,c+d);m.Triangle(a-d,c-d,b-d);
            m.Quad(a+d,a-d,b-d,b+d);m.Quad(b+d,b-d,c-d,c+d);m.Quad(c+d,c-d,a-d,a+d);
        }
    }
}
