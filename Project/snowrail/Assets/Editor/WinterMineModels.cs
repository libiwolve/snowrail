using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Art modules only. Siting and any terrain aperture belong to the authoritative world.
    internal sealed class WinterMineModels
    {
        readonly string folder;
        readonly Transform root;
        readonly Material rock, timber, iron, rust, snow, dark, ore;
        public WinterMineModels(Transform root,string folder)
        {
            this.root=root;this.folder=folder;
            rock=Mat("冻岩",new Color(.31f,.39f,.42f));timber=Mat("老木支护",new Color(.28f,.20f,.14f));
            iron=Mat("铁件",new Color(.16f,.22f,.24f));rust=Mat("锈皮",new Color(.40f,.24f,.16f));
            snow=Mat("风积雪",new Color(.83f,.89f,.91f));dark=Mat("洞内暗面",new Color(.025f,.042f,.046f));ore=Mat("矿石",new Color(.10f,.14f,.15f));
        }
        Material Mat(string name,Color color)
        {
            string path=folder+"/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat)return mat;
            mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.SetColor("_BaseColor",color);mat.SetFloat("_Smoothness",.09f);
            AssetDatabase.CreateAsset(mat,path);return mat;
        }
        GameObject Box(string name,Vector3 at,Vector3 size,Material mat)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(root,false);
            go.transform.localPosition=at;go.transform.localScale=size;Object.DestroyImmediate(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=mat;return go;
        }
        void Beam(string name,Vector3 a,Vector3 b,float width,Material mat)
        {
            var go=Box(name,(a+b)*.5f,new Vector3(width,Vector3.Distance(a,b),width),mat);
            go.transform.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);
        }
        void Mesh(string name,JourneyArtGeometry.Builder builder,Material material)
        {
            var mesh=builder.Mesh(name);AssetDatabase.CreateAsset(mesh,folder+"/"+name+".asset");
            var go=new GameObject(name);go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
        public void Anchor(string name,Vector3 position)
        {
            var go=new GameObject(name);go.transform.SetParent(root,false);go.transform.localPosition=position;
        }
        void Boulder(string name,Vector3 at,Vector3 size,int seed,Material mat)
        {
            var random=new System.Random(seed);var b=new JourneyArtGeometry.Builder();
            var rim=new Vector3[7];
            for(int i=0;i<7;i++){float a=i*Mathf.PI*2/7,r=.78f+(float)random.NextDouble()*.22f;rim[i]=at+Vector3.Scale(new Vector3(Mathf.Cos(a)*r, .28f+(float)random.NextDouble()*.25f,Mathf.Sin(a)*r),size);}
            var top=at+new Vector3(size.x*.11f,size.y, -size.z*.13f);
            for(int i=0;i<7;i++)
            {
                int j=(i+1)%7;var a=rim[i];var c=rim[j];var lowA=new Vector3(a.x,at.y-.12f,a.z);var lowC=new Vector3(c.x,at.y-.12f,c.z);
                b.Triangle(a,top,c,Color.white);b.Triangle(a,c,lowC,Color.white);b.Triangle(a,lowC,lowA,Color.white);
            }
            Mesh(name,b,mat);
        }
        public void Portal(bool entranceOnly=false)
        {
            Vector2[] inside={new Vector2(-1.9f,-.1f),new Vector2(-2.15f,1.6f),new Vector2(-1.8f,2.9f),new Vector2(-.9f,3.7f),
                new Vector2(.7f,3.8f),new Vector2(1.9f,2.8f),new Vector2(2.15f,1.4f),new Vector2(1.9f,-.1f)};
            Vector2[] outside={new Vector2(-6,-.3f),new Vector2(-6.2f,2.5f),new Vector2(-4.6f,5.8f),new Vector2(-2.1f,7.4f),
                new Vector2(1.5f,6.8f),new Vector2(4.7f,5.7f),new Vector2(6.2f,2.5f),new Vector2(5.5f,-.3f)};
            float depth=entranceOnly?.6f:6f;
            if(entranceOnly)for(int i=0;i<outside.Length;i++)outside[i]=new Vector2(outside[i].x*.78f,outside[i].y*.72f);
            var b=new JourneyArtGeometry.Builder();var cap=new JourneyArtGeometry.Builder();
            Vector3 Inner(int i,float z)=>new Vector3(inside[i].x*(1-z*.018f),inside[i].y,z);
            Vector3 Outer(int i,float z)=>new Vector3(outside[i].x*(1-z*.018f),outside[i].y-z*.1f,z+.25f*Mathf.Sin(i*1.3f));
            void Quad(JourneyArtGeometry.Builder mesh,Vector3 a,Vector3 c,Vector3 d,Vector3 e){mesh.Triangle(a,c,d,Color.white);mesh.Triangle(a,d,e,Color.white);}
            for(int i=0;i<inside.Length-1;i++)
            {
                var a=Outer(i,.8f);var c=Outer(i+1,.8f);var d=Inner(i+1,0);var e=Inner(i,0);
                var mid=(a+c+d+e)*.25f+Vector3.back*(.25f+.12f*(i%3));
                b.Triangle(a,c,mid,Color.white);b.Triangle(c,d,mid,Color.white);b.Triangle(d,e,mid,Color.white);b.Triangle(e,a,mid,Color.white);
                Quad(b,e,d,Inner(i+1,depth),Inner(i,depth));
                Quad(b,Outer(i,depth),Outer(i+1,depth),c,a);
                if(i>=2&&i<=4)Quad(cap,a+Vector3.up*.07f,Outer(i,depth-.2f)+Vector3.up*.07f,Outer(i+1,depth-.2f)+Vector3.up*.07f,c+Vector3.up*.07f);
            }
            Mesh("不规则岩壁洞口",b,rock);Mesh("岩脊断续积雪",cap,snow);
            Box(entranceOnly?"入口封闭暗面_无内部":"深部视觉暗面_非探险通道",new Vector3(0,1.8f,depth+.1f),new Vector3(4.3f,4,.12f),dark);
            Box("洞底碎石基底",new Vector3(0,-.12f,entranceOnly?.1f:2.8f),new Vector3(4,.22f,entranceOnly?1:6.6f),rock);
            for(int i=0;i<(entranceOnly?1:3);i++)
            {
                float z=.3f+i*1.8f;
                Beam("左支护",new Vector3(-1.72f,-.2f,z),new Vector3(-1.72f,2.65f,z),.27f,timber);
                Beam("右支护",new Vector3(1.72f,-.2f,z),new Vector3(1.72f,2.65f,z),.27f,timber);
                Beam("顶梁",new Vector3(-1.88f,2.8f,z),new Vector3(1.88f,2.8f,z),.31f,timber);
                Beam("左斜撑",new Vector3(-1.7f,2.05f,z),new Vector3(-1.05f,2.75f,z),.16f,timber);
                Beam("右斜撑",new Vector3(1.7f,2.05f,z),new Vector3(1.05f,2.75f,z),.16f,timber);
                foreach(float x in new[]{-1.72f,1.72f})Box("支护铁箍",new Vector3(x,1.95f,z),new Vector3(.29f,.15f,.29f),iron);
            }
            Box("洞口旧编号牌",new Vector3(0,3.18f,-.12f),new Vector3(1.7f,.43f,.15f),rust);
            for(int i=0;i<4;i++)Box("褪色编号刻线",new Vector3(-.52f+i*.32f,3.18f,-.21f),new Vector3(.09f,.25f,.025f),snow);
            for(int i=0;i<6;i++)
            {
                float sign=i%2==0?-1:1;
                Boulder("洞侧碎岩"+i,new Vector3(sign*(3.1f+(i/2)*1.12f),0,-.7f-(i/2)*.65f),new Vector3(.65f,.48f+(i%3)*.19f,.53f),70+i,rock);
            }
            if(!entranceOnly){for(int i=0;i<15;i++)Box("矿车木枕",new Vector3(0,.015f,-7+i*.85f),new Vector3(1.55f,.11f,.20f),timber);
            foreach(float x in new[]{-.47f,.47f})Box("矿车窄轨_仅地标美术",new Vector3(x,.11f,-1),new Vector3(.08f,.12f,12.9f),iron);}
            Anchor("地形接口_洞内方向为正Z",new Vector3(0,0,5.5f));
            Anchor("洞口中心_净宽3.1净高2.6",Vector3.zero);Anchor("接近点_等待权威路径",new Vector3(0,0,-8));
        }
        public void Loading()
        {
            foreach(float x in new[]{-1.5f,1.5f})foreach(float z in new[]{-1.25f,1.25f})
            {
                Box("脚基",new Vector3(x,-.08f,z),new Vector3(.7f,.35f,.7f),rock);
                Beam("装矿架立柱",new Vector3(x,0,z),new Vector3(x,4.3f,z),.25f,timber);
            }
            foreach(float x in new[]{-1.5f,1.5f})
            {
                Beam("侧面交叉撑",new Vector3(x,.5f,-1.25f),new Vector3(x,3.8f,1.25f),.15f,timber);
                Beam("侧面交叉撑",new Vector3(x,.5f,1.25f),new Vector3(x,3.8f,-1.25f),.15f,timber);
            }
            Box("高架平台",new Vector3(0,3.15f,0),new Vector3(3.5f,.23f,3.1f),timber);
            for(int i=0;i<6;i++)Box("平台板缝",new Vector3(-1.4f+i*.55f,3.28f,0),new Vector3(.026f,.015f,2.95f),dark);
            Box("矿斗底",new Vector3(0,3.37f,0),new Vector3(2.25f,.2f,1.95f),iron);
            foreach(float x in new[]{-1.1f,1.1f})Box("矿斗侧壁",new Vector3(x,3.93f,0),new Vector3(.13f,1.15f,2),rust);
            Box("矿斗后挡",new Vector3(0,3.93f,1),new Vector3(2.3f,1.15f,.13f),rust);
            for(int i=0;i<5;i++)Boulder("斗内矿块"+i,new Vector3((i%3-1)*.60f,3.5f,(i/3-.5f)*.7f),new Vector3(.34f,.28f,.36f),100+i,ore);
            var slide=Box("下料溜槽",new Vector3(0,2.5f,-2.05f),new Vector3(1.1f,.14f,3),iron);slide.transform.localRotation=Quaternion.Euler(-28,0,0);
            for(int i=0;i<10;i++)Box("检修梯踏",new Vector3(1.8f,.3f+i*.31f,.8f),new Vector3(.48f,.06f,.1f),iron);
            foreach(float x in new[]{1.57f,2.03f})Beam("梯边",new Vector3(x,.05f,.8f),new Vector3(x,3.4f,.8f),.065f,iron);
            Box("棚顶",new Vector3(0,4.7f,0),new Vector3(3.9f,.12f,3.4f),iron);
            Box("顶面积雪",new Vector3(-.12f,4.83f,.12f),new Vector3(3.7f,.14f,3.18f),snow);
            Anchor("矿车接料位置",new Vector3(0,0,-3.35f));
        }
        public void Cart()
        {
            Box("车架",new Vector3(0,.37f,0),new Vector3(1.2f,.18f,1.55f),iron);
            Box("车斗底",new Vector3(0,.53f,0),new Vector3(1.12f,.15f,1.46f),rust);
            foreach(float x in new[]{-.57f,.57f})Box("车斗侧板",new Vector3(x,.89f,0),new Vector3(.1f,.74f,1.5f),rust);
            foreach(float z in new[]{-.74f,.74f})Box("车斗端板",new Vector3(0,.89f,z),new Vector3(1.2f,.74f,.1f),rust);
            foreach(float x in new[]{-.49f,.49f})foreach(float z in new[]{-.5f,.5f})
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);go.name="矿车轮";go.transform.SetParent(root,false);
                go.transform.localPosition=new Vector3(x,.23f,z);go.transform.localScale=new Vector3(.41f,.075f,.41f);go.transform.localRotation=Quaternion.Euler(0,0,90);
                Object.DestroyImmediate(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=iron;
            }
            for(int i=0;i<4;i++)Boulder("车内余矿"+i,new Vector3((i%2-.5f)*.48f,.63f,(i/2-.5f)*.58f),new Vector3(.27f,.28f,.3f),200+i,ore);
        }
    }
}
