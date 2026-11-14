using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class WinterStopIdentityModels
    {
        internal const string Folder="Assets/Art/WinterStopIdentity";
        internal static GameObject Ensure(bool timber,bool sign)
        {
            string key=(timber?"Timber":"Supply")+(sign?"Sign":"Windbreak"),path=Folder+"/"+key+".prefab";
            var saved=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(saved)return saved;
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            Material Mat(string name,Color color)
            {
                string file=Folder+"/"+name+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(file);if(material)return material;
                var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)throw new InvalidOperationException("缺少URP材质。");
                material=new Material(shader){name=name};material.SetColor("_BaseColor",color);material.SetFloat("_Smoothness",.12f);
                AssetDatabase.CreateAsset(material,file);return material;
            }
            var wood=Mat("旧木板",new Color(.33f,.25f,.18f));var iron=Mat("炉铁",new Color(.22f,.28f,.28f));
            var green=Mat("补给灰绿",new Color(.38f,.47f,.43f));var snow=Mat("覆雪",new Color(.88f,.92f,.93f));
            var cut=Mat("木端与标记",new Color(.65f,.54f,.34f));var root=new GameObject(key);
            try
            {
                GameObject Shape(string name,PrimitiveType type,Vector3 at,Vector3 size,Material material,Vector3 rotation=default)
                {
                    var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(root.transform,false);
                    go.transform.localPosition=at;go.transform.localScale=size;go.transform.localEulerAngles=rotation;
                    Object.DestroyImmediate(go.GetComponent<Collider>());go.GetComponent<MeshRenderer>().sharedMaterial=material;return go;
                }
                void Box(string name,float x,float y,float z,float w,float h,float d,Material m,float tilt=0)
                    =>Shape(name,PrimitiveType.Cube,new Vector3(x,y,z),new Vector3(w,h,d),m,new Vector3(0,0,tilt));
                void Mark(float y,float z)
                {
                    if(timber)
                    {
                        foreach(var p in new[]{new Vector2(-.10f,0),new Vector2(.10f,0),new Vector2(0,.17f)})
                        {
                            Shape("原木标记外圈",PrimitiveType.Cylinder,new Vector3(p.x,y+p.y,z),new Vector3(.17f,.018f,.17f),wood,new Vector3(90,0,0));
                            Shape("原木标记切面",PrimitiveType.Cylinder,new Vector3(p.x,y+p.y,z-.02f),new Vector3(.12f,.01f,.12f),cut,new Vector3(90,0,0));
                        }
                    }
                    else
                    {
                        Box("货箱标记",0,y+.06f,z,.32f,.28f,.025f,cut);
                        Box("箱板中缝",0,y+.06f,z-.02f,.025f,.28f,.015f,iron);
                        Box("打包横带",0,y+.06f,z-.03f,.32f,.035f,.015f,iron);
                    }
                }
                if(sign)
                {
                    foreach(float x in new[]{-.23f,.23f})Box("标牌立柱",x,.7f,.04f,.07f,1.4f,.08f,wood);
                    Box("用途木牌",0,1.3f,0,.70f,.43f,.07f,timber?wood:green);
                    Box("标牌薄雪",0,1.53f,0,.73f,.04f,.1f,snow);Mark(1.23f,-.055f);
                }
                else
                {
                    foreach(float x in new[]{-.82f,.82f})Box("挡风棚立柱",x,.85f,.14f,.09f,1.7f,.09f,timber?wood:iron);
                    for(int i=0;i<6;i++)Box("挡风板",0,.38f+i*.19f,.16f,1.65f,.17f,.065f,timber?wood:green);
                    Box("下方坐板",0,.42f,-.015f,1.45f,.09f,.28f,wood);
                    foreach(float x in new[]{-.62f,.62f})Box("坐板支脚",x,.21f,.02f,.07f,.42f,.12f,iron);
                    Shape("单坡铁檐",PrimitiveType.Cube,new Vector3(0,1.73f,0),new Vector3(1.9f,.065f,.42f),iron,new Vector3(-8,0,0));
                    Shape("檐上积雪",PrimitiveType.Cube,new Vector3(0,1.775f,0),new Vector3(1.89f,.045f,.41f),snow,new Vector3(-8,0,0));
                    Box("后板用途牌",0,1.28f,.105f,.49f,.42f,.035f,timber?iron:wood);Mark(1.21f,.075f);
                    Box("侧边挡风片",-.84f,.92f,.025f,.055f,1.05f,.29f,timber?wood:green);
                }
                saved=PrefabUtility.SaveAsPrefabAsset(root,path);if(!saved)throw new IOException("停靠点模型保存失败。");
                AssetDatabase.SaveAssets();return saved;
            }
            finally{Object.DestroyImmediate(root);}
        }
    }
}
