using System.IO;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Exterior modules only, shared by all small settlement sizes through SettlementArtKit.
    internal sealed class WinterSmallSettlementModels
    {
        readonly string folder;
        readonly Material timber,plaster,iron,snow,glass,brick;
        Transform root;
        public WinterSmallSettlementModels(string folder)
        {
            this.folder=folder;Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            timber=Mat("旧木板",new Color(.31f,.24f,.18f));plaster=Mat("灰绿保温墙",new Color(.38f,.46f,.42f));
            iron=Mat("炉铁",new Color(.19f,.23f,.24f));snow=Mat("覆雪",new Color(.83f,.88f,.90f));
            glass=Mat("小暖窗",new Color(.82f,.56f,.27f));brick=Mat("烟囱砖",new Color(.42f,.26f,.21f));
        }
        Material Mat(string name,Color color)
        {
            var existing=AssetDatabase.LoadAssetAtPath<Material>(folder+"/"+name+".mat");if(existing)return existing;
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.SetColor("_BaseColor",color);mat.SetFloat("_Smoothness",.1f);
            AssetDatabase.CreateAsset(mat,folder+"/"+name+".mat");return mat;
        }
        GameObject Box(string name,Vector3 at,Vector3 size,Material material,Quaternion? rotation=null)
        {
            var box=GameObject.CreatePrimitive(PrimitiveType.Cube);box.name=name;box.transform.SetParent(root,false);box.transform.localPosition=at;
            box.transform.localScale=size;box.transform.localRotation=rotation??Quaternion.identity;
            Object.DestroyImmediate(box.GetComponent<Collider>());box.GetComponent<Renderer>().sharedMaterial=material;return box;
        }
        void Roof(float w,float d,float eave,float rise)
        {
            var b=new JourneyArtGeometry.Builder();float x=w*.5f,z=d*.5f;
            var a=new Vector3(-x,eave,-z);var c=new Vector3(x,eave,-z);var top=new Vector3(0,eave+rise,-z);
            b.Triangle(a,top,c,Color.white);b.Triangle(a+Vector3.forward*d,c+Vector3.forward*d,top+Vector3.forward*d,Color.white);
            var mesh=b.Mesh("封闭山墙");AssetDatabase.CreateAsset(mesh,folder+"/"+root.name+"-Gable.asset");
            var go=new GameObject("外部山墙");go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=timber;
            float angle=Mathf.Atan2(rise,x)*Mathf.Rad2Deg,length=Mathf.Sqrt(rise*rise+x*x);
            foreach(int sign in new[]{-1,1})
            {
                Box("积雪屋面",new Vector3(sign*w*.25f,eave+rise*.5f,0),new Vector3(length+.15f,.16f,d+.3f),snow,Quaternion.Euler(0,0,-sign*angle));
                Box("檐口",new Vector3(sign*(x+.03f),eave-.04f,0),new Vector3(.16f,.18f,d+.3f),iron);
            }
        }
        public GameObject Build(string name,int kind)
        {
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/"+name+".prefab");if(existing)return existing;
            root=new GameObject(name).transform;
            if(kind<=1)
            {
                float w=kind==0?3.8f:4.4f,d=kind==0?4.2f:4.6f,h=2.5f;
                Box("浅石基",new Vector3(0,.05f,0),new Vector3(w+.18f,.3f,d+.18f),iron);
                Box("封闭住宅墙体",new Vector3(0,h*.5f+.12f,0),new Vector3(w,h,d),kind==0?timber:plaster);Roof(w,d,h+.12f,1.05f);
                Box("保温外门",new Vector3(.35f,1.05f,-d*.5f-.04f),new Vector3(.85f,1.8f,.14f),iron);
                Box("挡风门斗",new Vector3(.35f,2.14f,-d*.5f-.45f),new Vector3(1.6f,.14f,1),snow);
                foreach(float x in new[]{-1.14f,1.45f})Box("外窗",new Vector3(x,1.7f,-d*.5f-.08f),new Vector3(.54f,.65f,.12f),glass);
                foreach(int side in new[]{-1,1})for(int j=0;j<5;j++)Box("横向墙板",new Vector3(0,.45f+j*.42f,side*d*.5f),new Vector3(w+.05f,.045f,.08f),timber);
                Box("炉烟囱",new Vector3(-w*.28f,3.2f,.65f),new Vector3(.4f,2.1f,.42f),brick);
                Box("烟囱盖",new Vector3(-w*.28f,4.28f,.65f),new Vector3(.62f,.12f,.64f),iron);
                Box("入户踏步",new Vector3(.35f,.08f,-d*.5f-.5f),new Vector3(1.1f,.18f,.75f),timber);
            }
            else if(kind==2||kind==3)
            {
                float w=kind==2?4.8f:3.4f,d=kind==2?4:3.2f;
                Box("仓房外墙",new Vector3(0,1.25f,0),new Vector3(w,2.5f,d),kind==2?timber:brick);Roof(w,d,2.5f,.8f);
                Box("设备间外门",new Vector3(0,1,-d*.5f-.06f),new Vector3(1.7f,2,.13f),iron);
                if(kind==3)
                {
                    Box("公用炉烟囱",new Vector3(-1,3,.4f),new Vector3(.6f,3,.7f),iron);
                    for(int i=0;i<4;i++)Box("散热百叶",new Vector3(1.74f,1+i*.25f,0),new Vector3(.07f,.12f,1.2f),iron);
                }
            }
            else if(kind==4)
            {
                Box("储水保温柜",new Vector3(0,1,0),new Vector3(1.4f,2,1.5f),plaster);
                Box("柜顶积雪",new Vector3(0,2.08f,0),new Vector3(1.6f,.16f,1.7f),snow);
                Box("水阀",new Vector3(0,.7f,-.84f),new Vector3(.12f,.12f,.25f),iron);
            }
            else
            {
                foreach(float x in new[]{-1f,1f})foreach(float z in new[]{-.65f,.65f})Box("木棚柱",new Vector3(x,1,z),new Vector3(.12f,2,.12f),timber);
                Box("木棚雪顶",new Vector3(0,2,0),new Vector3(2.4f,.16f,1.8f),snow);
                for(int i=0;i<4;i++)for(int j=0;j<3;j++)Box("储备劈柴",new Vector3(-.7f+i*.45f,.2f+j*.3f,0),new Vector3(.33f,.25f,1.1f),timber);
            }
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,folder+"/"+name+".prefab");Object.DestroyImmediate(root.gameObject);return prefab;
        }
    }
}
