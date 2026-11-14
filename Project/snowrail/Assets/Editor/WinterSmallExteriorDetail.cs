using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Adds replaceable prefab details within each already fitted module's bounds.
    internal sealed class WinterSmallExteriorDetail
    {
        const string Folder="Assets/Art/WinterSmallSettlements/Modules/";
        readonly Transform root;
        readonly Material timber,iron,snow,glass,plaster,endgrain;
        public WinterSmallExteriorDetail(GameObject target){
            root=target.transform;
            Material Mat(string n){var m=AssetDatabase.LoadAssetAtPath<Material>(Folder+n+".mat");if(!m)throw new FileNotFoundException(n);return m;}
            timber=Mat("旧木板");iron=Mat("炉铁");snow=Mat("覆雪");glass=Mat("小暖窗");plaster=Mat("灰绿保温墙");
            endgrain=AssetDatabase.LoadAssetAtPath<Material>(Folder+"柴木切面.mat");
            if(!endgrain){endgrain=new Material(timber);endgrain.name="柴木切面";endgrain.SetColor("_BaseColor",new Color(.51f,.40f,.28f));AssetDatabase.CreateAsset(endgrain,Folder+"柴木切面.mat");}
        }
        GameObject Box(Transform parent,string n,Vector3 p,Vector3 size,Material m,Quaternion? rot=null){
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=n;Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent,false);go.transform.localPosition=p;go.transform.localRotation=rot??Quaternion.identity;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=m;return go;
        }
        Transform Group(string n){var old=root.Find(n);if(old)Object.DestroyImmediate(old.gameObject);var go=new GameObject(n);go.transform.SetParent(root,false);return go.transform;}
        void Beam(Transform g,string n,Vector3 a,Vector3 b,float width,Material m)=>Box(g,n,(a+b)*.5f,new Vector3(width,(b-a).magnitude,width),m,Quaternion.FromToRotation(Vector3.up,b-a));
        void Window(Transform group,Vector3 at,Quaternion facing){
            var g=new GameObject("厚窗框与护板").transform;g.SetParent(group,false);g.localPosition=at;g.localRotation=facing;
            Box(g,"内窗暗框",Vector3.zero,new Vector3(.70f,.83f,.06f),iron);
            Box(g,"内窗暖色",new Vector3(0,0,-.038f),new Vector3(.52f,.61f,.025f),glass);
            foreach(int s in new[]{-1,1}){
                Box(g,"木窗竖框",new Vector3(s*.31f,0,-.05f),new Vector3(.08f,.79f,.07f),timber);
                Box(g,"木窗横框",new Vector3(0,s*.365f,-.05f),new Vector3(.65f,.075f,.07f),timber);
            }
            Box(g,"窗心",new Vector3(0,0,-.07f),new Vector3(.035f,.63f,.035f),timber);
            Box(g,"窗台",new Vector3(0,-.425f,-.018f),new Vector3(.76f,.075f,.15f),timber);
            Box(g,"窗台积雪",new Vector3(-.07f,-.38f,-.042f),new Vector3(.57f,.028f,.10f),snow);
            Box(g,"收起的护板",new Vector3(-.50f,0,.025f),new Vector3(.27f,.73f,.06f),plaster);
            for(int i=0;i<2;i++)Box(g,"护板铁箍",new Vector3(-.5f,-.21f+i*.43f,-.015f),new Vector3(.29f,.05f,.025f),iron);
        }
        public void House(bool insulated){
            float w=insulated?4.4f:3.8f,d=insulated?4.6f:4.2f;
            var g=Group("寒地住屋外饰");
            foreach(var t in root.Cast<Transform>().Where(t=>t.name=="外窗"))Window(g,t.localPosition,Quaternion.identity);
            foreach(int side in new[]{-1,1})
                Window(g,new Vector3(side*(w*.5f+.005f),1.55f,side<0?.45f:-.42f),Quaternion.Euler(0,side<0?90:-90,0));
            foreach(int s in new[]{-1,1}){
                Box(g,"门斗侧墙",new Vector3(.35f+s*.64f,1.11f,-d*.5f-.42f),new Vector3(.14f,1.9f,.69f),insulated?plaster:timber);
                Box(g,"门斗前柱",new Vector3(.35f+s*.64f,1.11f,-d*.5f-.78f),new Vector3(.15f,1.91f,.10f),iron);
            }
            Box(g,"门斗上楣",new Vector3(.35f,1.99f,-d*.5f-.78f),new Vector3(1.29f,.14f,.10f),timber);
            Box(g,"旧门加强板",new Vector3(.35f,.44f,-d*.5f-.12f),new Vector3(.76f,.32f,.025f),timber);
            Box(g,"门拉手",new Vector3(.65f,1.13f,-d*.5f-.155f),new Vector3(.035f,.18f,.035f),snow);
            for(int side=-1;side<=1;side+=2){
                Box(g,"侧墙勒脚",new Vector3(side*(w*.5f+.015f),.31f,0),new Vector3(.07f,.21f,d-.1f),iron);
                foreach(float z in new[]{-d*.5f+.10f,d*.5f-.10f})Box(g,"护角",new Vector3(side*(w*.5f+.015f),1.49f,z),new Vector3(.075f,2.18f,.16f),timber);
            }
            if(!root.Find("四坡雪顶")){
                var a=new Vector3(-w*.44f,2.76f,-d*.5f-.025f);var c=new Vector3(0,3.61f,-d*.5f-.025f);
                Beam(g,"山墙檐板",a,c,.10f,timber);Beam(g,"山墙檐板",c,new Vector3(w*.44f,2.76f,a.z),.10f,timber);
                Box(g,"阁楼气口",new Vector3(0,2.91f,-d*.5f-.03f),new Vector3(.33f,.18f,.04f),iron);
            }
        }
        public void Utility(bool boiler){
            float w=boiler?3.4f:4.8f,d=boiler?3.2f:4;
            var g=Group("生产屋外饰");
            foreach(int s in new[]{-1,1}){
                Box(g,"门边框",new Vector3(s*.91f,1.12f,-d*.5f-.07f),new Vector3(.12f,2.24f,.10f),timber);
                Box(g,"门铰链",new Vector3(s*.62f,1.65f,-d*.5f-.13f),new Vector3(.40f,.055f,.028f),snow);
                foreach(float z in new[]{-d*.5f+.1f,d*.5f-.1f})Box(g,"厚墙护角",new Vector3(s*(w*.5f-.035f),1.2f,z),new Vector3(.09f,2.4f,.17f),iron);
            }
            Box(g,"门额",new Vector3(0,2.23f,-d*.5f-.08f),new Vector3(1.94f,.13f,.12f),timber);
            Box(g,"对开门缝",new Vector3(0,1.04f,-d*.5f-.128f),new Vector3(.04f,1.92f,.035f),timber);
            if(!boiler)for(int s=-1;s<=1;s+=2)
                Beam(g,"仓门斜撑",new Vector3(s*.78f,.25f,-d*.5f-.105f),new Vector3(s*.09f,1.85f,-d*.5f-.105f),.08f,timber);
            else Box(g,"炉房检修盖",new Vector3(0,1.64f,d*.5f+.025f),new Vector3(.72f,.52f,.04f),iron);
        }
        public void Wood(){
            // Keep root identity; callers confirmed instances override only their placement.
            foreach(var t in root.Cast<Transform>().ToArray())Object.DestroyImmediate(t.gameObject);
            var g=Group("棚架与柴垛");
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2){
                float h=z<0?1.78f:1.96f;
                Box(g,"棚柱",new Vector3(x,h*.5f,z*.65f),new Vector3(.12f,h,.12f),timber);
            }
            for(int x=-1;x<=1;x+=2)Beam(g,"侧面斜撑",new Vector3(x,.85f,.65f),new Vector3(x,1.7f,-.35f),.085f,timber);
            for(int i=0;i<7;i++)Box(g,"背墙稀木板",new Vector3(-.9f+i*.3f,.91f,.715f),new Vector3(.22f,1.55f,.065f),timber);
            var roof=Quaternion.Euler(-5.8f,0,0);
            Box(g,"单坡旧木顶",new Vector3(0,1.89f,0),new Vector3(2.38f,.09f,1.77f),timber,roof);
            Box(g,"顶上薄雪",new Vector3(-.01f,1.956f,.015f),new Vector3(2.36f,.07f,1.73f),snow,roof);
            var log=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"劈柴八角.asset");if(!log){log=Log();AssetDatabase.CreateAsset(log,Folder+"劈柴八角.asset");}
            for(int row=0;row<4;row++)for(int i=0;i<(row==3?4:5);i++){
                var go=new GameObject("带切面的木柴");go.transform.SetParent(g,false);
                go.transform.localPosition=new Vector3(-.75f+i*.35f+(row==3?.12f:0),.22f+row*.29f,-.02f+Mathf.Sin(i*3+row)*.035f);
                go.transform.localScale=new Vector3(.30f,.27f,.98f+((i+row)%3)*.035f);
                go.transform.localRotation=Quaternion.Euler(0,0,((i+row)%3-1)*12f);
                go.AddComponent<MeshFilter>().sharedMesh=log;go.AddComponent<MeshRenderer>().sharedMaterials=new[]{timber,endgrain};
            }
        }
        static Mesh Log(){
            var sides=new JourneyArtGeometry.Builder();var ends=new JourneyArtGeometry.Builder();var front=new Vector3(0,0,-.5f);var back=-front;
            for(int i=0;i<8;i++){
                float a=i*Mathf.PI/4,c=(i+1)*Mathf.PI/4;
                var p=new Vector3(Mathf.Cos(a)*.5f,Mathf.Sin(a)*.5f,0);var q=new Vector3(Mathf.Cos(c)*.5f,Mathf.Sin(c)*.5f,0);
                sides.Triangle(p+front,q+back,p+back,Color.white);sides.Triangle(p+front,q+front,q+back,Color.white);
                ends.Triangle(front,q+front,p+front,Color.white);ends.Triangle(back,p+back,q+back,Color.white);
            }
            var aMesh=sides.Mesh("柴皮");var bMesh=ends.Mesh("柴心");var m=new Mesh{name="劈柴八角"};
            m.CombineMeshes(new[]{new CombineInstance{mesh=aMesh,transform=Matrix4x4.identity},new CombineInstance{mesh=bMesh,transform=Matrix4x4.identity}},false,true);
            Object.DestroyImmediate(aMesh);Object.DestroyImmediate(bMesh);return m;
        }
    }
}
