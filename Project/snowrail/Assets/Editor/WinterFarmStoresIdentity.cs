using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterFarmStoresIdentity
    {
        const string Source="Assets/Art/WinterGrainDepotV02/FarmWithGrainLoading.prefab";
        const string Folder="Assets/Art/WinterFarmStoresIdentity";
        public const string Marker="粮食分类储藏外观";
        [MenuItem("Snowrail/聚落/丰富桃花源分类粮仓")]
        public static void Apply()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请退出运行。");
            string backup=Path.GetFullPath("../../美术/主项目集成-2026-11-13/settlement-community/farm");
            Directory.CreateDirectory(backup);if(!File.Exists(backup+"/Farm-before.prefab"))File.Copy(Source,backup+"/Farm-before.prefab");
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var root=PrefabUtility.LoadPrefabContents(Source);
            try
            {
                var hosts=Enumerable.Range(0,3).Select(i=>root.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="grain/"+i)).ToArray();
                if(hosts.All(h=>h.Find(Marker)))return;
                if(hosts.Any(h=>h.Find(Marker)))throw new InvalidOperationException("粮仓存在部分编辑，请保留检查。");
                for(int i=0;i<hosts.Length;i++)
                {
                    var host=hosts[i];var original=host.GetComponentsInChildren<Renderer>(true);var bounds=Bounds(host);
                    var model=Build(i);var instance=(GameObject)PrefabUtility.InstantiatePrefab(model,host);
                    instance.name=Marker;var mb=Bounds(instance.transform);
                    float scale=Mathf.Min(bounds.size.x/mb.size.x,bounds.size.y/mb.size.y,bounds.size.z/mb.size.z)*.99f;
                    instance.transform.localScale=Vector3.one*scale;
                    instance.transform.localPosition=new Vector3(bounds.center.x-mb.center.x*scale,bounds.min.y-mb.min.y*scale,bounds.center.z-mb.center.z*scale);
                    foreach(var r in original){r.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(r);}
                }
                if(!PrefabUtility.SaveAsPrefabAsset(root,Source))throw new IOException("分类粮仓保存失败。");
                AssetDatabase.SaveAssets();Debug.Log("桃花源已接入麦粮仓、土豆保鲜库、种子留存房外观。");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        static GameObject Build(int type)
        {
            string name=new[]{"麦粮装袋仓","土豆保鲜库","种子留存房"}[type],path=Folder+"/"+name+".prefab";
            var saved=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(saved)return saved;
            var root=new GameObject(name);
            try
            {
                var wood=Mat("旧深木",new Color(.31f,.25f,.19f));var board=Mat("浅木板",new Color(.51f,.41f,.28f));
                var stone=Mat("保温石墙",new Color(.38f,.43f,.42f));var iron=Mat("旧铁",new Color(.17f,.23f,.25f));
                var snow=Mat("积雪",new Color(.87f,.92f,.92f));var cloth=Mat("麻袋",new Color(.63f,.58f,.43f));
                var potato=Mat("土豆",new Color(.49f,.37f,.23f));var green=Mat("旧绿漆",new Color(.31f,.43f,.36f));
                var amber=Mat("暖色窗",new Color(.85f,.63f,.27f));
                GameObject Shape(string n,PrimitiveType primitive,Vector3 at,Vector3 size,Material material,Quaternion? rot=null)
                {
                    var go=GameObject.CreatePrimitive(primitive);go.name=n;Object.DestroyImmediate(go.GetComponent<Collider>());
                    go.transform.SetParent(root.transform,false);go.transform.localPosition=at;go.transform.localScale=size;go.transform.localRotation=rot??Quaternion.identity;
                    go.GetComponent<Renderer>().sharedMaterial=material;return go;
                }
                void Box(string n,float x,float y,float z,float w,float h,float d,Material mat)=>Shape(n,PrimitiveType.Cube,new Vector3(x,y,z),new Vector3(w,h,d),mat);
                void Beam(string n,Vector3 a,Vector3 b,float width,Material mat)=>Shape(n,PrimitiveType.Cube,(a+b)*.5f,new Vector3(width,(b-a).magnitude,width),mat,Quaternion.FromToRotation(Vector3.up,b-a));
                // Same envelope for three warehouses; front remains open enough to read the different contents.
                Box("架高防潮底台",0,.10f,0,4.8f,.20f,4.0f,stone);
                Box("仓房背墙",0,1.45f,1.87f,4.65f,2.5f,.16f,type==1?stone:wood);
                foreach(int s in new[]{-1,1})
                {
                    Box("保温侧墙",s*2.27f,1.45f,0,.18f,2.5f,3.85f,type==1?stone:wood);
                    Box("入口厚木柱",s*2.24f,1.44f,-1.85f,.18f,2.5f,.18f,wood);
                    Shape("积雪折坡顶",PrimitiveType.Cube,new Vector3(s*1.17f,2.96f,0),new Vector3(2.55f,.12f,4.18f),snow,Quaternion.Euler(0,0,-s*14));
                }
                Box("门额",0,2.57f,-1.88f,4.55f,.25f,.20f,wood);
                var gable=new JourneyArtGeometry.Builder();
                foreach(int s in new[]{-1,1})
                {
                    var a=new Vector3(-2.30f,2.60f,s*1.92f);var b=new Vector3(2.30f,2.60f,s*1.92f);var c=new Vector3(0,3.25f,s*1.92f);
                    gable.Triangle(a,b,c,Color.white);gable.Triangle(a,c,b,Color.white);
                }
                var mesh=gable.Mesh(name+"山墙");AssetDatabase.CreateAsset(mesh,Folder+"/"+name+"山墙.asset");
                var attic=new GameObject("封闭山墙");attic.transform.SetParent(root.transform,false);attic.AddComponent<MeshFilter>().sharedMesh=mesh;attic.AddComponent<MeshRenderer>().sharedMaterial=wood;
                Box("厚门侧收",-1.88f,1.37f,-1.94f,.56f,2.30f,.11f,type==2?green:wood);
                Box("用途图形底牌",.15f,2.60f,-2.025f,1.55f,.27f,.08f,type==2?green:iron);
                Box("门槛残雪",1.65f,.23f,-1.68f,.62f,.06f,.33f,snow);
                // Each shed has its own unmistakable goods rather than a copied generic box pile.
                if(type==0)
                {
                    for(int row=0;row<2;row++)for(int i=0;i<4;i++)
                    {
                        float x=-1.10f+i*.72f,z=.48f+row*.65f;
                        Shape("扎口麦袋",PrimitiveType.Capsule,new Vector3(x,.70f,z),new Vector3(.56f,.48f,.48f),cloth);
                        Box("袋口扎绳",x,1.13f,z,.20f,.07f,.16f,wood);
                    }
                    Box("装袋工作台",.7f,.92f,-.91f,1.8f,.12f,.75f,board);
                    foreach(int s in new[]{-1,1})Box("装袋台腿",.7f+s*.70f,.53f,-.91f,.12f,.72f,.54f,wood);
                    Box("量粮方斗",.7f,1.15f,-.91f,.59f,.34f,.47f,cloth);
                    Beam("麦穗标识主茎",new Vector3(-.35f,2.51f,-2.08f),new Vector3(-.35f,2.70f,-2.08f),.035f,cloth);
                    for(int i=0;i<3;i++)foreach(int s in new[]{-1,1})Beam("麦芒",new Vector3(-.35f,2.54f+i*.05f,-2.08f),new Vector3(-.35f+s*.11f,2.59f+i*.05f,-2.08f),.03f,cloth);
                }
                else if(type==1)
                {
                    for(int row=0;row<2;row++)for(int col=0;col<3;col++)
                    {
                        float x=-.9f+col*.92f,z=-.7f+row*1.48f;
                        Box("透气筐底",x,.29f,z,.78f,.12f,.95f,wood);
                        for(int s=-1;s<=1;s+=2)for(int j=0;j<3;j++)
                        {
                            Box("筐侧条",x+s*.38f,.4f+j*.14f,z,.055f,.09f,.95f,board);
                            Box("筐端条",x,.4f+j*.14f,z+s*.45f,.78f,.09f,.055f,board);
                        }
                        for(int k=0;k<8;k++)Shape("土豆",PrimitiveType.Sphere,new Vector3(x+(k%3-1)*.20f,.61f+(k%2)*.07f,z+(k/3-1)*.25f),new Vector3(.23f,.18f,.18f),potato);
                    }
                    for(int j=0;j<4;j++)Box("通风百叶",1.90f,1.65f+j*.16f,1.76f,.42f,.055f,.07f,iron);
                    for(int i=0;i<3;i++)Shape("土豆图形",PrimitiveType.Sphere,new Vector3(-.35f+i*.20f,2.59f,-2.075f),new Vector3(.17f,.12f,.035f),cloth);
                }
                else
                {
                    Box("种子抽屉柜",.2f,1.13f,1.42f,3.12f,1.8f,.62f,wood);
                    for(int row=0;row<4;row++)for(int col=0;col<5;col++)
                    {
                        float x=-1.05f+col*.62f,y=.48f+row*.40f;
                        Box("分类抽屉",x,y,1.07f,.55f,.32f,.06f,col%2==0?green:board);
                        Box("纸签",x-.10f,y,1.03f,.16f,.08f,.02f,cloth);Box("抽屉拉手",x+.13f,y,1.02f,.12f,.035f,.035f,iron);
                    }
                    Box("分种台",0,.96f,-.72f,2.8f,.13f,.90f,board);
                    foreach(int s in new[]{-1,1})Box("工作台脚",s*1.17f,.57f,-.72f,.13f,.72f,.65f,wood);
                    for(int i=0;i<4;i++)Box("种子盘",-.91f+i*.60f,1.06f,-.72f,.48f,.10f,.50f,green);
                    Beam("嫩芽标识",new Vector3(-.26f,2.49f,-2.075f),new Vector3(-.26f,2.70f,-2.075f),.035f,cloth);
                    foreach(int s in new[]{-1,1})Shape("种叶",PrimitiveType.Sphere,new Vector3(-.26f+s*.10f,2.62f,-2.075f),new Vector3(.18f,.07f,.035f),cloth,Quaternion.Euler(0,0,s*25));
                    Box("壁灯",1.68f,2.1f,1.73f,.27f,.32f,.16f,amber);
                }
                saved=PrefabUtility.SaveAsPrefabAsset(root,path);return saved;
            }
            finally{Object.DestroyImmediate(root);}
        }
        static Material Mat(string name,Color color)
        {
            string path=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m)return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.12f);AssetDatabase.CreateAsset(m,path);return m;
        }
        static Bounds Bounds(Transform root)
        {
            bool first=true;var b=new Bounds();foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!filter.sharedMesh)continue;foreach(var v in filter.sharedMesh.vertices)
                {
                    var p=root.InverseTransformPoint(filter.transform.TransformPoint(v));if(first){b=new Bounds(p,Vector3.zero);first=false;}else b.Encapsulate(p);
                }
            }
            if(first)throw new InvalidOperationException("粮仓缺少既有网格。");return b;
        }
    }
}
