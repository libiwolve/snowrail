using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class SiloExteriorArt
    {
        const string Folder=RegionAtlasScene.Art+"/Impact/SiloExteriorV2";
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            p.impact.siloExterior=Make(p);EditorUtility.SetDirty(p.impact);AssetDatabase.SaveAssets();
            ImpactSceneCapture.InstallAndBuild();
        }
        public static void RefreshExterior(){
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            if(!p||!p.impact||!p.impact.siloExterior)throw new InvalidDataException("缺少已接入的军事井口配置。");
            Make(p,true);AssetDatabase.SaveAssets();
        }
        static GameObject Make(RegionAtlasProfile p,bool refresh=false){
            string path=Folder+"/BrokenSilo.prefab";var saved=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(saved&&!refresh)return saved;
            var root=new GameObject("六边井口与塌落检修架");
            var concrete=new AtlasMesh();var steel=new AtlasMesh();var dark=new AtlasMesh();var snow=new AtlasMesh();var paint=new AtlasMesh();
            try{
                // Dark sealed surface suggests a ruined shaft without making an explorable interior.
                Hex(dark,new Vector3(0,.10f,0),1.98f,.06f);
                for(int k=0;k<6;k++){
                    var a=Point(k,2.12f);var b=Point(k+1,2.12f);
                    float height=k==3?.30f:.72f;
                    Beam(concrete,a+Vector3.up*height*.5f,b+Vector3.up*height*.5f,.48f,height);
                    if(k!=3)Beam(snow,a+Vector3.up*(height+.025f),b+Vector3.up*(height+.025f),.34f,.05f);
                }
                // One heavy hex lid slid off its runner, with a recessed center and lifting eyes.
                var lid=new Vector3(1.75f,.82f,1.85f);var tilt=Quaternion.Euler(9,15,-12);
                Hex(concrete,lid,1.84f,.32f,tilt);Hex(steel,lid+tilt*Vector3.up*.325f,1.46f,.035f,tilt);
                Hex(snow,lid+tilt*new Vector3(.23f,.365f,.18f),.87f,.035f,tilt);
                // Broken ochre paint follows the six lid edges. Snow hides the center;
                // missing sections suggest wear rather than an active warning beacon.
                for(int edge=0;edge<6;edge++){
                    var a=Point(edge,1.42f);var b=Point(edge+1,1.42f);
                    for(int segment=0;segment<4;segment++){
                        if((edge*3+segment)%5==0)continue;
                        float start=(segment+.12f)/4f,end=(segment+.72f)/4f;
                        var outerA=Vector3.Lerp(a,b,start);var outerB=Vector3.Lerp(a,b,end);
                        var innerA=outerA*.80f;var innerB=outerB*.80f;
                        Vector3 Surface(Vector3 v)=>lid+tilt*(v+Vector3.up*.365f);
                        paint.Quad(Surface(outerA),Surface(innerA),Surface(innerB),Surface(outerB));
                    }
                }
                // Exposed lid runners explain the displaced cover within the existing apron.
                foreach(float x in new[]{-.95f,.95f}){
                    Beam(steel,new Vector3(x,.15f,-1.8f),new Vector3(x+1.15f,.15f,2.65f),.15f,.16f);
                }
                foreach(float x in new[]{-.65f,.65f}){
                    var e=lid+tilt*new Vector3(x,.37f,0);
                    Beam(steel,e,e+tilt*Vector3.up*.24f,.09f,.09f);
                    Beam(steel,e+tilt*Vector3.up*.24f,e+tilt*new Vector3(0,.24f,.28f),.09f,.09f);
                }
                // Two surviving gantry feet and a twisted truss across the far edge.
                var left=new Vector3(-2.15f,.72f,-1.75f);var right=new Vector3(2.0f,.72f,-1.75f);
                Beam(steel,left,left+Vector3.up*1.7f,.17f,.17f);
                Beam(steel,right,right+new Vector3(.35f,.75f,-.25f),.17f,.17f);
                var u=left+Vector3.up*1.65f;var v=right+new Vector3(.35f,.75f,-.25f);
                Beam(steel,u,v,.13f,.13f);Beam(steel,u+Vector3.up*.45f,v+Vector3.up*.45f,.13f,.13f);
                for(int k=0;k<5;k++)Beam(steel,Vector3.Lerp(u,v,k/5f)+Vector3.up*(k%2==0?0:.45f),Vector3.Lerp(u,v,(k+1)/5f)+Vector3.up*(k%2==0?.45f:0),.075f,.075f);
                Beam(steel,Vector3.Lerp(u,v,.48f),new Vector3(-.12f,.48f,-1.8f),.035f,.035f);
                // A fractured apron, not an occupied bunker or a new point of interest.
                concrete.Box(new Vector3(-1.4f,.18f,2.7f),new Vector3(1.7f,.3f,.85f),Quaternion.Euler(0,18,5));
                concrete.Box(new Vector3(-2.35f,.15f,1.95f),new Vector3(.65f,.3f,1.05f),Quaternion.Euler(0,-24,-9));
                Build(concrete,"破井圈与错位井盖",p.impact.concrete);Build(steel,"旧检修架与井盖钢面",p.impact.rust);
                Build(dark,"封闭井底暗面",p.impact.ash);Build(snow,"井缘残雪",p.landscape.snow);
                string paintPath=Folder+"/褪色警戒漆.mat";
                var paintMaterial=AssetDatabase.LoadAssetAtPath<Material>(paintPath);
                if(!paintMaterial){paintMaterial=new Material(p.impact.rust);paintMaterial.SetColor("_BaseColor",new Color(.48f,.35f,.12f));AssetDatabase.CreateAsset(paintMaterial,paintPath);}
                Build(paint,"井盖残余警戒漆",paintMaterial);
                foreach(var mf in root.GetComponentsInChildren<MeshFilter>())foreach(var vtx in mf.sharedMesh.vertices)
                    if(new Vector2(vtx.x,vtx.z).magnitude>4.8f)throw new InvalidDataException("井口外观超出原弹坑占地边界");
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Build(AtlasMesh m,string name,Material mat){var go=m.Build(name,root.transform,mat);if(!go)return;
                    var filter=go.GetComponent<MeshFilter>();var mesh=filter.sharedMesh;string meshPath=Folder+"/"+name+".asset";
                    var old=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                    if(old){EditorUtility.CopySerialized(mesh,old);EditorUtility.SetDirty(old);filter.sharedMesh=old;Object.DestroyImmediate(mesh);}
                    else AssetDatabase.CreateAsset(mesh,meshPath);
                    var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);}
            }finally{Object.DestroyImmediate(root);}
        }
        static Vector3 Point(int k,float r)=>new Vector3(Mathf.Cos(k*Mathf.PI/3)*r,0,Mathf.Sin(k*Mathf.PI/3)*r);
        static void Hex(AtlasMesh m,Vector3 p,float r,float h,Quaternion? rotation=null){
            var q=rotation??Quaternion.identity;
            for(int k=0;k<6;k++){var a=q*Point(k,r);var b=q*Point(k+1,r);var up=q*Vector3.up*h;
                m.Triangle(p+up,p+b+up,p+a+up);m.Quad(p+a,p+a+up,p+b+up,p+b);}
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w,float h)=>m.Box((a+b)*.5f,new Vector3(w,h,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
    }
}
