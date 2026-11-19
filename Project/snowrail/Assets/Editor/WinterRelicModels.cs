using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Each relic remains a replaceable prefab. The existing structural envelope is retained.
    internal sealed class WinterRelicModels
    {
        readonly Transform root;
        readonly Material metal, rust, snow, paint, dark, concrete;

        public WinterRelicModels(Transform root,string folder)
        {
            this.root=root;
            metal=Material(folder,"铁",new Color(.18f,.24f,.25f));
            rust=Material(folder,"锈",new Color(.38f,.23f,.16f));
            snow=Material(folder,"积雪",new Color(.81f,.87f,.89f));
            paint=Material(folder,"旧赭黄漆",new Color(.54f,.43f,.20f));
            dark=Material(folder,"暗缝",new Color(.07f,.105f,.11f));
            concrete=Material(folder,"风化混凝土",new Color(.41f,.46f,.45f));
        }

        static Material Material(string folder,string name,Color color)
        {
            string path=folder+"/"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material)return material;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)throw new InvalidOperationException("缺少 URP Lit 材质着色器。");
            material=new Material(shader);material.SetColor("_BaseColor",color);
            material.SetFloat("_Smoothness",.12f);AssetDatabase.CreateAsset(material,path);return material;
        }

        GameObject Shape(string name,PrimitiveType type,Vector3 at,Vector3 size,Material mat)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(root,false);
            go.transform.localPosition=at;go.transform.localScale=size;
            Object.DestroyImmediate(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=mat;return go;
        }
        GameObject Box(string name,Vector3 at,Vector3 size,Material mat)=>Shape(name,PrimitiveType.Cube,at,size,mat);
        void Beam(string name,Vector3 a,Vector3 b,float width,Material mat)
        {
            var go=Box(name,(a+b)*.5f,new Vector3(width,Vector3.Distance(a,b),width),mat);
            go.transform.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);
        }

        public void RoadMarker()
        {
            // Flat, faded directional marks on both sides; no new destination or interaction data.
            foreach(float side in new[]{-1f,1f})
            {
                float z=side*.071f;
                Box("褪漆底板",new Vector3(.1f,2.7f,z),new Vector3(1.84f,.34f,.008f),dark);
                Beam("方向箭线",new Vector3(-.52f,2.70f,z+side*.009f),new Vector3(.53f,2.70f,z+side*.009f),.045f,paint);
                Beam("箭头上",new Vector3(.53f,2.70f,z+side*.009f),new Vector3(.34f,2.82f,z+side*.009f),.04f,paint);
                Beam("箭头下",new Vector3(.53f,2.70f,z+side*.009f),new Vector3(.34f,2.58f,z+side*.009f),.04f,paint);
                for(int i=0;i<2;i++)Box("固定铆钉",new Vector3(-.75f+i*1.7f,2.7f,z+side*.014f),new Vector3(.045f,.055f,.015f),rust);
            }
            Box("底座雪盖",new Vector3(.03f,.025f,0),new Vector3(.68f,.05f,.66f),snow);
            for(int i=0;i<3;i++)Box("杆身旧色带",new Vector3(.045f,1.05f+i*.15f,0),new Vector3(.13f,.06f,.13f),paint);
            Beam("下牌斜撑",new Vector3(-.59f,1.65f,0),new Vector3(.06f,1.13f,0),.065f,rust);
        }

        public void FallenLine()
        {
            for(int j=0;j<3;j++)
            {
                float x=-3.15f+j*1.05f;
                Beam("绝缘子轴",new Vector3(x,4.63f,0),new Vector3(x,5.15f,0),.045f,metal);
                for(int i=0;i<3;i++)Shape("陶瓷绝缘盘",PrimitiveType.Cylinder,new Vector3(x,4.84f+i*.1f,0),new Vector3(.22f,.026f,.22f),concrete);
                Box("横担积雪",new Vector3(x,4.79f,-.03f),new Vector3(.43f,.045f,.16f),snow);
            }
            var points=new[]{new Vector3(-2.1f,4.75f,.08f),new Vector3(-1.6f,2.5f,.17f),new Vector3(-.4f,.45f,.33f),new Vector3(1.4f,.13f,.55f),new Vector3(3.2f,.18f,.3f),new Vector3(4.6f,.28f,.1f)};
            for(int i=1;i<points.Length;i++)Beam("断缆",points[i-1],points[i],.035f,dark);
            for(int i=0;i<3;i++)
            {
                var plate=Box("断架连接片",new Vector3(.7f+i*1.3f,.5f+i*.22f,0),new Vector3(.44f,.11f,.62f),rust);
                plate.transform.localRotation=Quaternion.Euler(0,12,10);
            }
            Box("基座碎雪",new Vector3(-2.1f,.03f,0),new Vector3(1.35f,.06f,1.3f),snow);
        }

        public void Relay()
        {
            // A sealed service entrance, not an implemented underground exploration scene.
            Box("检修门背板",new Vector3(-.6f,.94f,-1.43f),new Vector3(1.4f,1.88f,.18f),dark);
            Box("封闭铁门",new Vector3(-.6f,.91f,-1.55f),new Vector3(1.14f,1.72f,.12f),rust);
            foreach(float x in new[]{-1.27f,.07f})Box("门框",new Vector3(x,1,-1.55f),new Vector3(.16f,2,.22f),concrete);
            Box("过梁",new Vector3(-.6f,2,-1.53f),new Vector3(1.55f,.22f,.32f),concrete);
            Box("过梁积雪",new Vector3(-.65f,2.14f,-1.52f),new Vector3(1.48f,.08f,.35f),snow);
            Box("门缝",new Vector3(-.57f,.91f,-1.617f),new Vector3(.025f,1.72f,.012f),dark);
            for(int i=0;i<3;i++)Box("门上补强筋",new Vector3(-.6f,.31f+i*.55f,-1.63f),new Vector3(1.06f,.075f,.035f),metal);
            Box("旧编号底牌",new Vector3(-.6f,1.5f,-1.655f),new Vector3(.55f,.23f,.022f),paint);
            for(int i=0;i<3;i++)Box("褪色刻线",new Vector3(-.75f+i*.15f,1.5f,-1.67f),new Vector3(.045f,.13f,.015f),dark);
            Beam("锁门横闩",new Vector3(-.94f,.93f,-1.68f),new Vector3(-.30f,.93f,-1.68f),.07f,metal);
            Box("门前槛",new Vector3(-.6f,.035f,-1.7f),new Vector3(1.6f,.07f,.3f),concrete);
            Box("残存后屋顶",new Vector3(-.8f,2.4f,.85f),new Vector3(2.05f,.12f,1.25f),metal);
            Box("后檐薄雪",new Vector3(-.87f,2.49f,.92f),new Vector3(1.9f,.07f,1.1f),snow);
            Beam("背部通风管",new Vector3(-1.35f,1.8f,1.15f),new Vector3(-1.35f,3.05f,1.15f),.18f,rust);
            Box("风帽",new Vector3(-1.35f,3.06f,1.15f),new Vector3(.42f,.12f,.4f),metal);
            Box("风帽雪",new Vector3(-1.38f,3.15f,1.17f),new Vector3(.38f,.06f,.35f),snow);
            for(int i=0;i<6;i++)Box("断墙露筋",new Vector3(.1f+i*.32f,1.02f+(i%2)*.10f,-1.4f),new Vector3(.035f,.43f,.035f),rust);
            for(int i=0;i<5;i++)
            {
                var debris=Box("墙内残块",new Vector3(.4f+(i%3)*.5f,.12f,-.4f+(i/3)*.6f),new Vector3(.36f,.24f,.33f),concrete);
                debris.transform.localRotation=Quaternion.Euler(7,i*31,11);
            }
            for(int i=0;i<8;i++)Box("旧塔检修踏步",new Vector3(1.67f+i*.017f,1.0f+i*.48f,1),new Vector3(.43f,.04f,.07f),metal);
            Beam("折弯收讯架",new Vector3(1.77f,5.15f,1),new Vector3(.9f,5.6f,1),.055f,metal);
        }
    }
}
