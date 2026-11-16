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
    public static class PumpRuinArt
    {
        const string Folder=RegionAtlasScene.Art+"/HumanTraces/PumpRuins";
        public static GameObject Make(RegionAtlasProfile p,int variant,float radius){
            string stem="FrozenPump-"+variant,path=Folder+"/"+stem+".prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing;
            var root=new GameObject("停水泵房 · "+(variant==0?"缺顶与锈泵":"坍顶与断管"));
            var brick=new AtlasMesh();var iron=new AtlasMesh();var wood=new AtlasMesh();var snow=new AtlasMesh();var ice=new AtlasMesh();var dark=new AtlasMesh();
            try{
                // Uneven courses and missing corner; the roof exposes the machinery from normal sandbox view.
                for(int row=0;row<7;row++)for(int j=0;j<6;j++){
                    float z=-1.1f+j*.44f+(row%2)*.1f;
                    if(row>4&&j<2||variant==1&&row>3&&j>3)continue;
                    brick.Box(new Vector3(-1.2f,.14f+row*.25f,z),new Vector3(.26f,.23f,.41f),Quaternion.identity);
                }
                for(int row=0;row<5;row++)for(int j=0;j<5;j++){
                    if(j==3&&row>2||j==4&&row>0)continue;
                    brick.Box(new Vector3(-.94f+j*.48f,.14f+row*.25f,1.27f),new Vector3(.45f,.23f,.25f),Quaternion.identity);
                }
                foreach(float x in new[]{-1.22f,1.13f})Beam(wood,new Vector3(x,.03f,-1.13f),new Vector3(x,x<0?1.96f:1.38f,-1.13f),.15f);
                Beam(wood,new Vector3(-1.22f,1.96f,-1.13f),new Vector3(1.13f,1.45f,-1.13f),.15f);
                iron.Box(new Vector3(-.72f,1.98f,.25f),new Vector3(.72f,.09f,2.45f),Quaternion.Euler(0,0,-8));
                snow.Box(new Vector3(-.78f,2.06f,.5f),new Vector3(.52f,.07f,1.6f),Quaternion.Euler(0,0,-8));
                iron.Box(new Vector3(variant==0?1.48f:1.08f,variant==0?.2f:.78f,-.27f),new Vector3(.7f,.08f,2),Quaternion.Euler(variant==0?6:34,14,variant==0?-12:27));
                // Motor, coupling, volute, open belt guard, and a small pressure gauge.
                brick.Box(new Vector3(-.05f,.16f,.15f),new Vector3(1.55f,.3f,1.16f),Quaternion.identity);
                Cylinder(iron,new Vector3(-.38f,.64f,.35f),.29f,.65f,Quaternion.Euler(0,90,0));
                for(int j=0;j<5;j++)Ring(iron,new Vector3(-.64f+j*.13f,.64f,.35f),.32f,.265f,Quaternion.Euler(0,90,0));
                Beam(iron,new Vector3(-.02f,.64f,.35f),new Vector3(.35f,.64f,.35f),.12f);
                Cylinder(iron,new Vector3(.48f,.64f,.35f),.4f,.25f,Quaternion.Euler(0,90,0));
                Ring(iron,new Vector3(.65f,.64f,.35f),.36f,.29f,Quaternion.Euler(0,90,0));
                Pipe(iron,new Vector3(.48f,.64f,.35f),new Vector3(.48f,.64f,-1.6f),.13f);
                Ring(iron,new Vector3(.48f,.64f,-.62f),.22f,.12f,Quaternion.identity);
                Beam(iron,new Vector3(.48f,.64f,-.7f),new Vector3(.48f,1.12f,-.7f),.075f);
                Ring(iron,new Vector3(.48f,1.12f,-.7f),.36f,.28f,Quaternion.Euler(90,0,0));
                foreach(float a in new[]{0f,120f,240f}){var v=Quaternion.Euler(0,a,0)*Vector3.right*.31f;Beam(iron,new Vector3(.48f,1.12f,-.7f),new Vector3(.48f,1.12f,-.7f)+v,.045f);}
                Cylinder(dark,new Vector3(.15f,1.02f,.24f),.16f,.05f,Quaternion.identity);
                Beam(iron,new Vector3(.15f,.77f,.25f),new Vector3(.15f,.96f,.25f),.045f);
                // Intake line disappears into snow; detached final pipe in the more ruined variant.
                Pipe(iron,new Vector3(.48f,.64f,-1.6f),new Vector3(.48f,.18f,-1.85f),.13f);
                Pipe(iron,new Vector3(.48f,.18f,-1.85f),new Vector3(variant==0?.48f:.7f,.18f,-3.25f),.13f);
                if(variant==1)Pipe(iron,new Vector3(.95f,.14f,-3.08f),new Vector3(1.8f,.14f,-2.72f),.14f);
                // A narrow trough contains dull ice, no live water or working supply promise.
                brick.Box(new Vector3(2.12f,.12f,1.02f),new Vector3(1.18f,.22f,2.25f),Quaternion.identity);
                foreach(float x in new[]{1.53f,2.71f})brick.Box(new Vector3(x,.38f,1.02f),new Vector3(.13f,.53f,2.25f),Quaternion.identity);
                foreach(float z in new[]{-.1f,2.14f})brick.Box(new Vector3(2.12f,.38f,z),new Vector3(1.18f,.53f,.13f),Quaternion.identity);
                ice.Box(new Vector3(2.12f,.38f,1.02f),new Vector3(1.03f,.08f,2.08f),Quaternion.identity);
                Beam(snow,new Vector3(1.66f,.44f,.35f),new Vector3(2.25f,.44f,.9f),.035f);
                Beam(snow,new Vector3(2.25f,.44f,.9f),new Vector3(1.97f,.44f,1.42f),.035f);
                Pipe(iron,new Vector3(.6f,.86f,.9f),new Vector3(1.65f,.86f,.9f),.09f);
                Pipe(iron,new Vector3(1.65f,.86f,.9f),new Vector3(1.78f,.61f,.9f),.09f);
                for(int i=0;i<5;i++)brick.Box(new Vector3(-1.72f+i*.22f,.11f,-1.35f-i*.15f),new Vector3(.33f,.2f,.24f),Quaternion.Euler(0,i*31,4));
                wood.Box(new Vector3(-.55f,.16f,-2.02f),new Vector3(.22f,.12f,1.8f),Quaternion.Euler(0,37,5));
                Drift(snow,new Vector3(-1.42f,-.02f,.9f),1.06f,.36f);
                Drift(snow,new Vector3(.48f,-.02f,-3.15f),.66f,.26f);
                Drift(snow,new Vector3(2.46f,.38f,1.7f),.54f,.15f);
                Build(brick,"断砖墙与水槽",Mat("ColdBrick",new Color(.34f,.35f,.34f)));
                Build(iron,"锈泵与阀门",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/Rust.mat"));
                Build(wood,"断梁",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/WeatheredWood.mat"));
                Build(snow,"六边残雪",p.landscape.snow);Build(ice,"冻结槽水",Mat("TroughIce",new Color(.37f,.52f,.58f)));
                Build(dark,"熄灭仪表",Mat("DeadGauge",new Color(.12f,.16f,.17f)));
                foreach(var m in root.GetComponentsInChildren<MeshFilter>())foreach(var v in m.sharedMesh.vertices)
                    if(new Vector2(v.x,v.z).magnitude>radius)throw new InvalidDataException("泵房模型超出已有占地。");
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Build(AtlasMesh mesh,string label,Material mat){var go=mesh.Build(label,root.transform,mat);if(!go)return;
                    AssetDatabase.CreateAsset(go.GetComponent<MeshFilter>().sharedMesh,Folder+"/"+stem+"-"+label+".asset");
                    var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);}
            }finally{Object.DestroyImmediate(root);}
        }
        static Material Mat(string name,Color c){
            string path=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)throw new InvalidOperationException("缺少沙盘使用的URP材质。");
            if(!m){m=new Material(shader){name=name};AssetDatabase.CreateAsset(m,path);}else m.shader=shader;
            m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",.08f);EditorUtility.SetDirty(m);return m;
        }
        static void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
        static void Pipe(AtlasMesh m,Vector3 a,Vector3 b,float r)=>Cylinder(m,(a+b)*.5f,r,Vector3.Distance(a,b),Quaternion.LookRotation(b-a));
        static void Cylinder(AtlasMesh m,Vector3 p,float r,float length,Quaternion q){for(int k=0;k<8;k++){float a=k*Mathf.PI/4,b=(k+1)*Mathf.PI/4;var u=q*new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,0);var v=q*new Vector3(Mathf.Cos(b)*r,Mathf.Sin(b)*r,0);var f=p+q*Vector3.forward*length*.5f;var back=p-q*Vector3.forward*length*.5f;m.Quad(back+u,back+v,f+v,f+u);m.Triangle(f,f+u,f+v);m.Triangle(back,back+v,back+u);}}
        static void Ring(AtlasMesh m,Vector3 p,float r,float inner,Quaternion q){for(int k=0;k<8;k++){float a=k*Mathf.PI/4,b=(k+1)*Mathf.PI/4;var u=q*new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);var v=q*new Vector3(Mathf.Cos(b),Mathf.Sin(b),0);m.Quad(p+u*r,p+v*r,p+v*inner,p+u*inner);m.Quad(p+u*inner,p+v*inner,p+v*r,p+u*r);}}
        static void Drift(AtlasMesh m,Vector3 p,float r,float h){for(int k=0;k<6;k++){float a=k*Mathf.PI/3,b=(k+1)*Mathf.PI/3;m.Triangle(p+Vector3.up*h,p+new Vector3(Mathf.Cos(b)*r,0,Mathf.Sin(b)*r),p+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r));}}
        public static void Install(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            Mat("ColdBrick",new Color(.34f,.35f,.34f));Mat("TroughIce",new Color(.37f,.52f,.58f));Mat("DeadGauge",new Color(.12f,.16f,.17f));
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(WatershedBaseline.ProfilePath);
            var rule=p.traces.rules.Single(r=>r.id=="water-intake");rule.variants=new[]{Make(p,0,rule.radius),Make(p,1,rule.radius)};
            EditorUtility.SetDirty(rule);AssetDatabase.SaveAssets();PumpRuinCapture.Run();
        }
    }
}
