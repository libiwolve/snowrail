using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class SanctuaryCropArt
    {
        public const string Folder=SanctuaryAssets.Folder+"/CropRows";
        public const string Sources="Assets/Art/WinterFoodSanctuaryV01/Modules/";
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);int count=0;
            foreach(bool wheat in new[]{true,false}){
                string name=wheat?"小麦暖棚":"土豆暖棚";
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(Sources+name+".prefab");
                var prefab=Make(source,wheat);
                foreach(var module in p.sanctuary.farm.modules)if(module.prefab==source||module.prefab==prefab){module.prefab=prefab;count++;}
            }
            if(count!=4)throw new InvalidDataException("桃花源应有两麦两薯四座暖棚");
            EditorUtility.SetDirty(p.sanctuary.farm);p.Validate();AssetDatabase.SaveAssets();
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        static GameObject Make(GameObject source,bool wheat){
            string name=wheat?"成垄麦穗暖棚":"成垄薯叶暖棚",path=Folder+"/"+name+".prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing;
            if(!source)throw new InvalidDataException("缺少原暖棚");
            var root=Object.Instantiate(source);root.name=name;
            try{
                var crop=root.transform.Find("种植");if(!crop)throw new InvalidDataException("暖棚缺少种植层");Object.DestroyImmediate(crop.gameObject);
                var stalks=new AtlasMesh();var heads=new AtlasMesh();var earth=new AtlasMesh();var leaves=new AtlasMesh();
                for(int row=-3;row<=3;row++){
                    float z=row*1.08f,limit=Mathf.Sqrt(18.4f-z*z);
                    foreach(float side in new[]{-1f,1f}){
                        float length=limit-.86f;if(length<.25f)continue;
                        earth.Box(new Vector3(side*(.86f+length*.5f),.17f,z),new Vector3(length,.10f,.67f),Quaternion.identity);
                        for(int col=0;col<4;col++){
                            float x=1.05f+col*.80f;if(x>limit-.15f)continue;
                            var at=new Vector3(side*x,.23f,z+(col%2)*.035f);
                            float phase=(row*23+col*67+side*19)*Mathf.Deg2Rad;
                            if(wheat){
                                for(int k=0;k<3;k++){
                                    float a=phase+k*2.094f;var shift=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.13f;
                                    var top=at+shift+new Vector3(shift.x*.4f,1.05f+(col%2)*.12f,shift.z*.4f);
                                    Beam(stalks,at+shift,top,.035f);
                                    for(int grain=0;grain<3;grain++){
                                        float y=grain*.14f;float width=.095f-grain*.016f;
                                        Ear(heads,top+Vector3.up*y,width,.14f,Quaternion.Euler(0,a*Mathf.Rad2Deg,0));
                                    }
                                    Beam(heads,top+Vector3.up*.33f,top+Vector3.up*.51f,.018f);
                                    Leaf(leaves,at+shift+Vector3.up*.50f,at+shift+new Vector3(Mathf.Cos(a)*.30f,.67f,Mathf.Sin(a)*.30f),.075f);
                                }
                            }else{
                                for(int k=0;k<5;k++){
                                    float a=phase+k*Mathf.PI*2/5;var end=at+new Vector3(Mathf.Cos(a)*.44f,.30f+(k%2)*.07f,Mathf.Sin(a)*.44f);
                                    Beam(stalks,at,end,.028f);Leaf(leaves,Vector3.Lerp(at,end,.27f),end,.17f);
                                }
                                Leaf(leaves,at+Vector3.up*.18f,at+new Vector3(.10f,.62f,.08f),.14f);
                            }
                        }
                    }
                }
                Save(earth,"清楚的暖土垄",AssetDatabase.LoadAssetAtPath<Material>(Sources+"暖土.mat"));
                Save(stalks,"作物茎",Mat("CropStems",new Color(.35f,.41f,.22f)));
                Save(leaves,"作物叶",Mat(wheat?"WheatLeaves":"PotatoLeaves",wheat?new Color(.46f,.48f,.24f):new Color(.32f,.47f,.23f)));
                if(wheat)Save(heads,"成簇麦穗",Mat("WheatEars",new Color(.72f,.59f,.29f)));
                var old=SettlementArtAssets.Bounds(source);var current=SettlementArtAssets.Bounds(root);
                if((old.center-current.center).sqrMagnitude>.000001f||(old.size-current.size).sqrMagnitude>.000001f)throw new InvalidDataException("作物改变暖棚外廓");
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Save(AtlasMesh m,string key,Material mat){
                    if(!mat)throw new InvalidDataException("缺少作物材质："+key);
                    var go=m.Build(key,root.transform,mat);var mesh=go.GetComponent<MeshFilter>().sharedMesh;
                    AssetDatabase.CreateAsset(mesh,Folder+"/"+name+"-"+key+".asset");
                    var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static Material Mat(string name,Color color){string path=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m)return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.05f);AssetDatabase.CreateAsset(m,path);return m;}
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float width)=>m.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
        static void Leaf(AtlasMesh m,Vector3 a,Vector3 b,float width){
            var side=Vector3.Cross(b-a,Vector3.up).normalized*width;var mid=(a+b)*.5f;var crest=mid+Vector3.up*.06f;
            Up(m,a,mid+side,crest);Up(m,mid+side,b,crest);Up(m,b,mid-side,crest);Up(m,mid-side,a,crest);
        }
        static void Up(AtlasMesh m,Vector3 a,Vector3 b,Vector3 c){if(Vector3.Cross(b-a,c-a).y<0)m.Triangle(a,c,b);else m.Triangle(a,b,c);}
        static void Ear(AtlasMesh m,Vector3 at,float radius,float height,Quaternion q){
            var top=at+Vector3.up*height;var bottom=at-Vector3.up*.05f;
            for(int k=0;k<4;k++){
                var a=at+q*new Vector3(Mathf.Cos(k*Mathf.PI/2)*radius,0,Mathf.Sin(k*Mathf.PI/2)*radius);
                var b=at+q*new Vector3(Mathf.Cos((k+1)*Mathf.PI/2)*radius,0,Mathf.Sin((k+1)*Mathf.PI/2)*radius);
                m.Triangle(top,b,a);m.Triangle(bottom,a,b);
            }
        }
    }
}
