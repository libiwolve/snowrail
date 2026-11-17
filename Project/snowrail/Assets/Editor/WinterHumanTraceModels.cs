using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal sealed class WinterHumanTraceModels
    {
        internal const string Folder="Assets/Art/WinterHumanTraces";
        Transform root;
        readonly Material wood,iron,rust,snow,paint,glass;
        internal WinterHumanTraceModels()
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            wood=Mat("灰旧木板",new Color(.35f,.31f,.25f));iron=Mat("暗锈铁",new Color(.19f,.23f,.24f));
            rust=Mat("旧铁锈",new Color(.36f,.24f,.19f));snow=Mat("残留积雪",new Color(.83f,.88f,.90f));
            paint=Mat("剥落灰蓝漆",new Color(.29f,.39f,.41f));glass=Mat("空窗与舱底",new Color(.11f,.17f,.19f));
        }
        Material Mat(string name,Color color)
        {
            string path=Folder+"/"+name+".mat";var saved=AssetDatabase.LoadAssetAtPath<Material>(path);if(saved)return saved;
            saved=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};saved.SetColor("_BaseColor",color);saved.SetFloat("_Smoothness",.04f);AssetDatabase.CreateAsset(saved,path);return saved;
        }
        GameObject Box(string name,Vector3 at,Vector3 size,Material material,Quaternion? rotation=null)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(root,false);go.transform.localPosition=at;go.transform.localScale=size;
            go.transform.localRotation=rotation??Quaternion.identity;Object.DestroyImmediate(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=material;return go;
        }
        void Beam(string name,Vector3 a,Vector3 b,float width,Material material)
            =>Box(name,(a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),material,Quaternion.LookRotation(b-a));
        GameObject Save(string name)
        {var saved=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"/"+name+".prefab");Object.DestroyImmediate(root.gameObject);if(!saved)throw new IOException(name);return saved;}
        internal GameObject Cart()
        {
            const string name="被搬空的破推车";var saved=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/"+name+".prefab");if(saved)return saved;
            root=new GameObject(name).transform;
            // A missing wheel and a dropped shaft lower one side; the remaining load is almost empty.
            foreach(float x in new[]{-.61f,.61f})Beam("扭曲车架",new Vector3(x,.28f,-1.2f),new Vector3(x,.47f,1.1f),.12f,iron);
            for(int i=0;i<7;i++)if(i!=2&&i!=5)Box("断续车底板",new Vector3(0,.43f,-1.05f+i*.33f),new Vector3(1.33f,.09f,.26f),wood,Quaternion.Euler(0,0,-5));
            foreach(float x in new[]{-.69f,.69f})
            {
                foreach(float z in new[]{-.98f,.9f})Beam("车帮残柱",new Vector3(x,.4f,z),new Vector3(x,.99f,z),.07f,iron);
                for(int row=0;row<2;row++)Box("开裂车帮",new Vector3(x,.60f+row*.23f,row==0?.15f:-.21f),new Vector3(.07f,.15f,row==0?1.72f:1.25f),row==0?paint:wood);
            }
            Beam("裸露轮轴",new Vector3(-.95f,.37f,.20f),new Vector3(.91f,.30f,.20f),.09f,rust);
            var wheel=GameObject.CreatePrimitive(PrimitiveType.Cylinder);wheel.name="仅剩的旧车轮";wheel.transform.SetParent(root,false);wheel.transform.localPosition=new Vector3(-.91f,.38f,.20f);wheel.transform.localScale=new Vector3(.76f,.07f,.76f);wheel.transform.localRotation=Quaternion.Euler(0,0,90);Object.DestroyImmediate(wheel.GetComponent<Collider>());wheel.GetComponent<Renderer>().sharedMaterial=iron;
            for(int spoke=0;spoke<6;spoke++)
            {float a=spoke*Mathf.PI/3;Beam("轮辐",new Vector3(-.99f,.38f,.20f),new Vector3(-.99f,.38f+Mathf.Sin(a)*.32f,.20f+Mathf.Cos(a)*.32f),.035f,rust);}
            foreach(float x in new[]{-.48f,.48f})Beam("落地推杆",new Vector3(x,.38f,-.91f),new Vector3(x,-.08f,-2.32f),.065f,wood);
            // Open broken crate, without goods or an implied loot reward.
            Box("空木箱底",new Vector3(.20f,.52f,.54f),new Vector3(.54f,.05f,.49f),wood);
            foreach(float x in new[]{-.06f,.46f})Box("空箱残板",new Vector3(x,.65f,.54f),new Vector3(.045f,.22f,.49f),wood);
            Box("车底残雪",new Vector3(-.25f,.50f,-.68f),new Vector3(.65f,.08f,.36f),snow);
            Box("半埋断轮毂",new Vector3(.96f,-.09f,.70f),new Vector3(.30f,.28f,.28f),rust,Quaternion.Euler(0,20,12));
            return Save(name);
        }
        internal GameObject FishingBoat()
        {
            const string name="废弃小捕捞船";var saved=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/"+name+".prefab");if(saved)return saved;
            root=new GameObject(name).transform;
            var rim=BoatRim();var mesh=BoatHull();AssetDatabase.CreateAsset(mesh,Folder+"/FishingHull.asset");
            var hull=new GameObject("风化空船壳");hull.transform.SetParent(root,false);hull.AddComponent<MeshFilter>().sharedMesh=mesh;hull.AddComponent<MeshRenderer>().sharedMaterial=paint;
            Box("空货舱暗底",new Vector3(0,.12f,-.67f),new Vector3(1.25f,.08f,2.4f),glass);
            for(int i=0;i<rim.Length;i++)if(i!=1)Beam("缺段船舷",rim[i],rim[(i+1)%rim.Length],.08f,wood);
            for(int rib=0;rib<5;rib++)Beam("空舱横肋",new Vector3(-.78f,.26f,-1.5f+rib*.55f),new Vector3(.78f,.26f,-1.5f+rib*.55f),.07f,wood);
            Box("残破驾驶室后壁",new Vector3(0,1.18f,1.92f),new Vector3(1.35f,1.04f,.09f),paint);
            foreach(float x in new[]{-.66f,.66f})Box("驾驶室侧壁",new Vector3(x,.99f,1.27f),new Vector3(.07f,.66f,1.3f),wood);
            foreach(float x in new[]{-.64f,.64f})Beam("前窗残框",new Vector3(x,.7f,.65f),new Vector3(x,1.75f,.65f),.07f,iron);
            Beam("窗顶横框",new Vector3(-.66f,1.75f,.65f),new Vector3(.66f,1.75f,.65f),.07f,iron);
            Box("掀掉半边的舱顶",new Vector3(.34f,1.78f,1.3f),new Vector3(.74f,.10f,1.47f),rust,Quaternion.Euler(0,0,7));
            Box("舱顶残雪",new Vector3(.40f,1.85f,1.48f),new Vector3(.48f,.06f,.83f),snow,Quaternion.Euler(0,0,7));
            Beam("折断捕捞桅杆",new Vector3(-.75f,.60f,-.10f),new Vector3(-.71f,2.55f,-.08f),.10f,rust);
            Beam("下垂吊臂",new Vector3(-.71f,2.5f,-.08f),new Vector3(.37f,1.16f,-1.50f),.075f,iron);
            Beam("残留吊索",new Vector3(.37f,1.16f,-1.50f),new Vector3(.41f,.32f,-1.47f),.018f,iron);
            Box("空鱼箱底",new Vector3(.18f,.36f,-.75f),new Vector3(.58f,.06f,.67f),wood);
            Box("货舱残雪",new Vector3(-.3f,.23f,-1.52f),new Vector3(.58f,.09f,.77f),snow);
            return Save(name);
        }
        static Vector3[] BoatRim()=>new[]{new Vector3(0,.82f,-3.2f),new Vector3(1.02f,.66f,-1.6f),new Vector3(1.16f,.63f,1.75f),new Vector3(.78f,.64f,2.55f),new Vector3(-.78f,.64f,2.55f),new Vector3(-1.16f,.63f,1.75f),new Vector3(-1.02f,.66f,-1.6f)};
        static Mesh BoatHull()
        {
            var b=new JourneyArtGeometry.Builder();var rim=BoatRim();
            for(int i=0;i<rim.Length;i++)
            {
                int next=(i+1)%rim.Length;
                var a=rim[i];var d=rim[next];
                Vector3 lowA=new Vector3(a.x*.72f,-.55f,a.z*.92f),lowD=new Vector3(d.x*.72f,-.55f,d.z*.92f);
                b.Triangle(a,d,lowD,Color.white);b.Triangle(a,lowD,lowA,Color.white);
                b.Triangle(d,a,lowA+Vector3.up*.04f,Color.white);b.Triangle(d,lowA+Vector3.up*.04f,lowD+Vector3.up*.04f,Color.white);
                b.Triangle(lowA,lowD,new Vector3(0,-.55f,0),Color.white);
            }
            return b.Mesh("低面旧船壳");
        }
        [MenuItem("Snowrail/聚落与沿线/修正废船折面船底")]
        static void RepairHull()
        {
            string path=Folder+"/FishingHull.asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!saved)throw new InvalidOperationException("先建立捕捞船源模型。");
            string backup=WinterFishingRemains.Output+"/hull-before-repair.asset";
            Directory.CreateDirectory(WinterFishingRemains.Output);if(!File.Exists(backup))File.Copy(path,backup);
            var mesh=BoatHull();try
            {
                saved.Clear();saved.indexFormat=mesh.indexFormat;saved.vertices=mesh.vertices;saved.triangles=mesh.triangles;
                saved.normals=mesh.normals;saved.colors=mesh.colors;saved.uv=mesh.uv;saved.RecalculateBounds();
                EditorUtility.SetDirty(saved);AssetDatabase.SaveAssets();
            }
            finally{Object.DestroyImmediate(mesh);}
        }
        [MenuItem("Snowrail/聚落与沿线/建立废弃推车与捕捞船源模型")]
        static void Create(){var models=new WinterHumanTraceModels();models.Cart();models.FishingBoat();AssetDatabase.SaveAssets();Debug.Log("破推车和残破捕捞船源模型已保存。尚需通过同源摆放入口接入地图。");}
    }
}
