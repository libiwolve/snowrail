using System.IO;
using UnityEngine;
using UnityEditor;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Sealed exterior shells, no interiors or exploration geometry.</summary>
    internal sealed class WinterCityModels
    {
        readonly string folder;
        readonly Material wall,brick,iron,snow,window,concrete;
        Transform root;
        public WinterCityModels(string folder)
        {
            this.folder=folder;Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            wall=Material("灰蓝保温板",new Color(.37f,.43f,.46f));brick=Material("旧赭砖",new Color(.42f,.30f,.24f));
            iron=Material("暗铁",new Color(.16f,.20f,.22f));snow=Material("屋面积雪",new Color(.84f,.89f,.91f));
            window=Material("保温窗暖色",new Color(.75f,.56f,.31f));concrete=Material("旧混凝土",new Color(.40f,.42f,.41f));
        }
        Material Material(string name,Color color)
        {
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.08f);
            AssetDatabase.CreateAsset(m,folder+"/"+name+".mat");return m;
        }
        void Box(string name,Vector3 at,Vector3 size,Material material)
        {
            var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(root,false);g.transform.localPosition=at;g.transform.localScale=size;
            Object.DestroyImmediate(g.GetComponent<Collider>());g.GetComponent<Renderer>().sharedMaterial=material;
        }
        void Shell(float w,float d,float h,Material material)
        {
            Box("封闭外墙",new Vector3(0,h/2,0),new Vector3(w,h,d),material);
            Box("基座",new Vector3(0,.13f,0),new Vector3(w+.18f,.36f,d+.18f),concrete);
            Box("厚雪屋顶",new Vector3(0,h+.12f,0),new Vector3(w+.35f,.24f,d+.35f),snow);
            Box("外部防风门",new Vector3(0,1,-d/2-.07f),new Vector3(1.15f,2,.15f),iron);
            Box("门斗雪顶",new Vector3(0,2.25f,-d/2-.6f),new Vector3(2,.18f,1.35f),snow);
            Box("门阶",new Vector3(0,.11f,-d/2-.5f),new Vector3(1.6f,.22f,1),concrete);
        }
        public GameObject Build(string name,int kind,bool dense=false,int floorCount=0,float width=0,float depth=0)
        {
            root=new GameObject(name).transform;
            if(kind<2)
            {
                int floors=floorCount>0?floorCount:dense?(kind==0?5:7):(kind==0?3:4);
                float w=width>0?width:kind==0?7.8f:8.4f,d=depth>0?depth:5.6f,h=floors*2.3f+.5f;
                Shell(w,d,h,kind==0?wall:brick);
                for(int floor=0;floor<floors;floor++)
                {
                    float y=1.5f+floor*2.3f;
                    int columns=w<7?1:2;
                    foreach(int side in new[]{-1,1})for(int x=-columns;x<=columns;x++)
                    {
                        if(floor==0&&x==0&&side==-1)continue;
                        Box("外部窗框",new Vector3(x*1.35f,y,side*(d/2+.045f)),new Vector3(.82f,1.1f,.10f),iron);
                        if((x+floor+kind)%3!=0)Box("亮窗",new Vector3(x*1.35f,y,side*(d/2+.11f)),new Vector3(.61f,.87f,.05f),window);
                    }
                    Box("楼层压条",new Vector3(0,y+.85f,-d/2-.07f),new Vector3(w,.12f,.12f),concrete);
                }
                foreach(float x in new[]{-2.5f,2.5f})Box("屋顶通风机",new Vector3(x,h+.6f,.8f),new Vector3(.65f,1,.75f),iron);
                Box("背面保温竖管",new Vector3(w/2-.6f,h/2,d/2+.18f),new Vector3(.26f,h,.28f),iron);
                if(floors<=3)
                {
                    // Low old houses have shallow snow-covered gables, distinct from the tower roofs.
                    float rise=d*.18f,angle=Mathf.Atan2(rise,d/2)*Mathf.Rad2Deg;
                    foreach(int side in new[]{-1,1})
                    {
                        Box("低层坡雪屋面",new Vector3(0,h+.25f+rise/2,side*d/4),new Vector3(w+.45f,.22f,Mathf.Sqrt(d*d/4+rise*rise)+.16f),snow);
                        root.GetChild(root.childCount-1).localRotation=Quaternion.Euler(side*angle,0,0);
                    }
                }
            }
            else if(kind==2)
            {
                Shell(10,8,5.5f,brick);
                foreach(float x in new[]{-3f,3f})
                {
                    Box("供热烟囱",new Vector3(x,8.3f,1.6f),new Vector3(1.1f,9.6f,1.1f),brick);
                    Box("烟囱帽",new Vector3(x,13.15f,1.6f),new Vector3(1.35f,.25f,1.35f),iron);
                }
                for(int i=0;i<5;i++)Box("进气百叶",new Vector3(-5.08f,1.5f+i*.45f,0),new Vector3(.16f,.18f,4),iron);
                Box("外部保温总管",new Vector3(0,1,4.5f),new Vector3(8,.6f,.7f),iron);
            }
            else if(kind==3)
            {
                Shell(9,7,4,wall);
                Box("维修库外门",new Vector3(0,1.6f,-3.57f),new Vector3(4.4f,3.1f,.18f),iron);
                for(int i=0;i<4;i++)Box("库门横筋",new Vector3(0,.7f+i*.7f,-3.69f),new Vector3(4.1f,.08f,.1f),concrete);
                Box("屋顶设备罩",new Vector3(1,4.7f,1),new Vector3(2,1.2f,2),iron);
            }
            else if(kind==4)
            {
                Shell(8,6,4,concrete);
                foreach(float x in new[]{-2f,2f})Box("发电机排气筒",new Vector3(x,4.8f,1),new Vector3(.45f,2.5f,.5f),iron);
                for(int i=0;i<4;i++)Box("设备间散热格栅",new Vector3(4.08f,1+i*.5f,0),new Vector3(.15f,.2f,3.6f),iron);
            }
            else
            {
                Shell(4.5f,4.5f,7,wall);
                Box("保温水箱",new Vector3(0,6,0),new Vector3(5.4f,3,5.4f),iron);
                Box("水箱雪盖",new Vector3(0,7.6f,0),new Vector3(5.6f,.25f,5.6f),snow);
            }
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,folder+"/"+name+".prefab");Object.DestroyImmediate(root.gameObject);return prefab;
        }
    }
}
