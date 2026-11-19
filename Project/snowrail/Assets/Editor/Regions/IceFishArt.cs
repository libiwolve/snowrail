using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class IceFishArt
    {
        const string Folder=RegionAtlasScene.Art+"/IceFishing";
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasIceFishProfile>(Folder+"/Settings.asset");
            if(!cfg){
                cfg=ScriptableObject.CreateInstance<AtlasIceFishProfile>();
                cfg.darkWater=Paint("孔内深水",new Color(.055f,.145f,.18f),.54f);
                cfg.iceWall=Paint("凿冰断面",new Color(.32f,.55f,.64f),.16f);
                cfg.gear=Make(p,cfg.iceWall);AssetDatabase.CreateAsset(cfg,Folder+"/Settings.asset");
            }
            p.iceFish=cfg;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();AssetDatabase.Refresh();
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        static Material Paint(string name,Color color,float smooth){
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",smooth);
            AssetDatabase.CreateAsset(m,Folder+"/"+name+".mat");return m;
        }
        static GameObject Make(RegionAtlasProfile p,Material ice){
            var root=new GameObject("凿冰绞架与空鱼筐");var wood=new AtlasMesh();var metal=new AtlasMesh();var rope=new AtlasMesh();var chips=new AtlasMesh();var snow=new AtlasMesh();
            void Box(AtlasMesh m,Vector3 pos,Vector3 size)=>m.Box(pos,size,Quaternion.identity);
            void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,(a-b).magnitude),Quaternion.LookRotation(b-a));
            try{
                foreach(float x in new[]{-.55f,.55f}){
                    Beam(wood,new Vector3(x,.03f,.54f),new Vector3(x,.8f,.30f),.075f);
                    Beam(wood,new Vector3(x,.03f,.04f),new Vector3(x,.8f,.30f),.075f);
                    Box(wood,new Vector3(x,.02f,.29f),new Vector3(.12f,.04f,.57f));
                }
                Beam(metal,new Vector3(-.64f,.75f,.30f),new Vector3(.64f,.75f,.30f),.065f);
                Box(wood,new Vector3(-.01f,.75f,.30f),new Vector3(.29f,.16f,.16f));
                foreach(float x in new[]{-.16f,.14f})Box(wood,new Vector3(x,.75f,.30f),new Vector3(.04f,.26f,.26f));
                for(int i=0;i<6;i++)Box(rope,new Vector3(-.12f+i*.042f,.75f,.30f),new Vector3(.025f,.18f,.18f));
                Beam(metal,new Vector3(-.64f,.75f,.3f),new Vector3(-.64f,.93f,.3f),.045f);
                Beam(wood,new Vector3(-.64f,.93f,.3f),new Vector3(-.76f,.93f,.3f),.055f);
                Beam(wood,new Vector3(0,.81f,.33f),new Vector3(0,.88f,-.06f),.08f);
                Beam(rope,new Vector3(0,.88f,-.06f),new Vector3(0,-.19f,-.06f),.018f);
                // Basket and broken ice rest on the surrounding ring, leaving the dark opening readable.
                var basket=new Vector3(.59f,.035f,-.28f);
                for(int k=0;k<6;k++){
                    float a=k*Mathf.PI/3,b=(k+1)*Mathf.PI/3;
                    var u=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.15f;var v=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b))*.15f;
                    Beam(wood,basket+u,basket+u+Vector3.up*.21f,.035f);
                    foreach(float h in new[]{.03f,.11f,.20f})Beam(wood,basket+u+Vector3.up*h,basket+v+Vector3.up*h,.028f);
                }
                for(int k=0;k<3;k++){
                    var pos=new Vector3(-.46f+k*.14f,.015f,-.56f-k*.04f);
                    var top=pos+Vector3.up*(.09f+k*.02f);
                    for(int i=0;i<6;i++){
                        var a=pos+new Vector3(Mathf.Cos(i*Mathf.PI/3)*.12f,0,Mathf.Sin(i*Mathf.PI/3)*.08f);
                        var b=pos+new Vector3(Mathf.Cos((i+1)*Mathf.PI/3)*.12f,0,Mathf.Sin((i+1)*Mathf.PI/3)*.08f);
                        chips.Triangle(top,b,a);
                    }
                }
                Beam(wood,new Vector3(-.66f,.03f,-.33f),new Vector3(-.67f,.06f,.20f),.04f);
                Box(metal,new Vector3(-.67f,.055f,.23f),new Vector3(.11f,.035f,.17f));
                Box(snow,new Vector3(.55f,.06f,.43f),new Vector3(.11f,.035f,.21f));
                Save(wood,"木绞架与空筐",p.landscape.timber);Save(metal,"绞轴与冰铲",p.bridges.steel);
                Save(rope,"旧绳与垂线",p.impact.ash);Save(chips,"凿下的冰片",ice);Save(snow,"脚架残雪",p.landscape.snow);
                return PrefabUtility.SaveAsPrefabAsset(root,Folder+"/IceFishingGear.prefab");
                void Save(AtlasMesh m,string part,Material mat){
                    var go=m.Build(part,root.transform,mat);AssetDatabase.CreateAsset(go.GetComponent<MeshFilter>().sharedMesh,Folder+"/"+part+".asset");
                    var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
            }finally{Object.DestroyImmediate(root);}
        }
    }
}
