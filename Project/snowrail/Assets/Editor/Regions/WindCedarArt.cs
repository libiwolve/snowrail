using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class WindCedarArt
    {
        const string Folder=RegionAtlasScene.Art+"/Forest/WindEdge";
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasWindEdgeProfile>(Folder+"/Settings.asset");
            if(!cfg){
                cfg=ScriptableObject.CreateInstance<AtlasWindEdgeProfile>();
                var dark=Paint("褐绿老针",new Color(.18f,.29f,.24f));var pale=Paint("灰绿枝尖",new Color(.29f,.39f,.33f));
                cfg.flagCedar=Make(false,p,dark,pale);cfg.brokenCrown=Make(true,p,dark,pale);
                AssetDatabase.CreateAsset(cfg,Folder+"/Settings.asset");
            }
            p.forest.windEdge=cfg;EditorUtility.SetDirty(p.forest);AssetDatabase.SaveAssets();AssetDatabase.Refresh();
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        static Material Paint(string name,Color color){
            string file=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(file);if(m)return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.12f);
            AssetDatabase.CreateAsset(m,file);return m;
        }
        static GameObject Make(bool broken,RegionAtlasProfile p,Material dark,Material pale){
            string name=broken?"折梢偏冠雪松":"背风旗形雪松";var root=new GameObject(name);
            var bark=new AtlasMesh();var needle=new AtlasMesh();var tips=new AtlasMesh();var snow=new AtlasMesh();
            Vector3 Trunk(float y)=>new Vector3(.055f*Mathf.Sin(y*1.5f),y,(broken?.065f:.051f)*y*y);
            void Twig(Vector3 start,Vector3 end,float r,float tip){
                var axis=(end-start).normalized;var u=Vector3.Cross(axis,Vector3.right).normalized;var v=Vector3.Cross(axis,u);
                for(int i=0;i<6;i++){
                    Vector3 Rad(int k)=>u*Mathf.Cos(k*Mathf.PI/3)+v*Mathf.Sin(k*Mathf.PI/3);
                    var a=Rad(i);var b=Rad(i+1);
                    bark.Quad(start+a*r,start+b*r,end+b*tip,end+a*tip);
                    bark.Triangle(end,end+a*tip,end+b*tip);
                }
            }
            void Spray(Vector3 origin,float angle,float length,float width,int id){
                float a=angle*Mathf.Deg2Rad;var d=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                var side=Vector3.Cross(Vector3.up,d);var tip=origin+d*length+Vector3.down*length*.19f;
                Twig(origin,tip,.047f,.012f);
                // Spread horizontal fans along a bare bough; the snow only covers the upper facets.
                for(int j=0;j<2;j++){
                    float f=j==0?.16f:.49f;var start=Vector3.Lerp(origin,tip,f);float len=length*(j==0?.73f:.57f),w=width*(j==0?1:.77f);
                    var ctr=start+d*len*.45f-Vector3.up*.065f;
                    var ring=new[]{start,ctr-side*w, start+d*len-Vector3.up*len*.24f,ctr+side*w};
                    var crown=ctr+Vector3.up*w*.76f;var belly=ctr-Vector3.up*w*.58f;
                    for(int k=0;k<4;k++){
                        var x=ring[k];var y=ring[(k+1)%4];
                        if(Vector3.Cross(x-crown,y-crown).y<0){var q=x;x=y;y=q;}
                        var baseMesh=(id+j)%3==0?tips:needle;
                        if((id+j+k)%5!=0){
                            var sx=Vector3.Lerp(crown,x,.74f);var sy=Vector3.Lerp(crown,y,.74f);
                            snow.Triangle(crown,sx,sy);baseMesh.Quad(sx,x,y,sy);
                        }else baseMesh.Triangle(crown,x,y);
                        needle.Triangle(belly,y,x);
                    }
                }
            }
            try{
                float top=broken?2.72f:3.45f;
                for(int k=0;k<5;k++)Twig(Trunk(top*k/5),Trunk(top*(k+1)/5),Mathf.Lerp(.155f,.035f,k/5f),Mathf.Lerp(.155f,.035f,(k+1)/5f));
                for(int k=0;k<(broken?5:7);k++){
                    float y=.70f+k*.37f, length=(broken?1.42f:1.38f)-k*.115f;
                    for(int j=0;j<3;j++)Spray(Trunk(y+j*.063f),(j-1)*50+(k%2==0?11:-13),length*(j==1?1:.77f),.28f-k*.016f,k*3+j);
                    var start=Trunk(y+.13f);var end=start+new Vector3(k%2==0?.13f:-.14f,.08f,-.29f);
                    Twig(start,end,.052f,.016f);Twig(Vector3.Lerp(start,end,.7f),end+new Vector3(.05f,.12f,.01f),.026f,.008f);
                }
                if(broken){var joint=Trunk(2.36f);Twig(joint,joint+new Vector3(.18f,.38f,-.09f),.065f,.023f);}
                else Spray(Trunk(3.19f),12,.45f,.14f,23);
                Save(bark,"枝干",p.landscape.timber);Save(needle,"老针",dark);Save(tips,"枝尖",pale);Save(snow,"枝雪",p.landscape.snow);
                return PrefabUtility.SaveAsPrefabAsset(root,Folder+"/"+name+".prefab");
                void Save(AtlasMesh m,string part,Material mat){
                    var go=m.Build(part,root.transform,mat);var mesh=go.GetComponent<MeshFilter>().sharedMesh;
                    AssetDatabase.CreateAsset(mesh,Folder+"/"+name+"-"+part+".asset");
                    var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
            }finally{Object.DestroyImmediate(root);}
        }
    }
}
