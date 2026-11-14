using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class WinterRadiationWarningArt
    {
        const string Folder="Assets/Art/WinterLocalRadiation";
        internal static GameObject Sign()
        {
            const string path=Folder+"/残破辐射警示牌.prefab";var saved=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(saved)return saved;
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            Material Material(string name,Color color)
            {
                string p=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(p);if(m)return m;
                m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.03f);AssetDatabase.CreateAsset(m,p);return m;
            }
            var yellow=Material("褪色警示黄",new Color(.57f,.48f,.25f));var rust=Material("锈蚀牌架",new Color(.27f,.25f,.22f));
            var dark=Material("旧警示黑",new Color(.12f,.15f,.15f));var snow=Material("警示牌残雪",new Color(.83f,.88f,.9f));
            var root=new GameObject("残破辐射警示牌");
            try
            {
                void Box(string name,Vector3 at,Vector3 size,Material material)
                {
                    var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(root.transform,false);go.transform.localPosition=at;go.transform.localScale=size;
                    Object.DestroyImmediate(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=material;
                }
                Box("锈杆",new Vector3(0,.65f,0),new Vector3(.09f,1.8f,.09f),rust);
                Box("旧黄牌",new Vector3(0,1.45f,-.02f),new Vector3(.95f,.74f,.055f),yellow);
                Box("边缘残雪",new Vector3(-.12f,1.83f,-.02f),new Vector3(.68f,.035f,.06f),snow);
                Box("剥落漆",new Vector3(-.37f,1.20f,-.052f),new Vector3(.19f,.08f,.009f),rust);
                var builder=new JourneyArtGeometry.Builder();
                // Three separated annular lobes and a centre dot, on both sides of the plate.
                for(int side=0;side<2;side++)
                {
                    float z=side==0?-.055f:.015f;
                    Vector3 Point(float radius,float angle)=>new Vector3(Mathf.Cos(angle)*radius,1.46f+Mathf.Sin(angle)*radius,z);
                    void Triangle(Vector3 a,Vector3 b,Vector3 c){builder.Triangle(a,b,c,Color.white);builder.Triangle(a,c,b,Color.white);}
                    for(int arm=0;arm<3;arm++)for(int s=0;s<5;s++)
                    {
                        float a=(arm*120+30+s*12)*Mathf.Deg2Rad,b=a+12*Mathf.Deg2Rad;
                        Triangle(Point(.11f,a),Point(.29f,a),Point(.29f,b));Triangle(Point(.11f,a),Point(.29f,b),Point(.11f,b));
                    }
                    for(int i=0;i<12;i++)Triangle(Point(0,0),Point(.065f,i*Mathf.PI/6),Point(.065f,(i+1)*Mathf.PI/6));
                }
                var mesh=builder.Mesh("旧辐射警示符号");AssetDatabase.CreateAsset(mesh,Folder+"/WarningSymbol.asset");
                var mark=new GameObject("褪色辐射标记");mark.transform.SetParent(root.transform,false);mark.AddComponent<MeshFilter>().sharedMesh=mesh;mark.AddComponent<MeshRenderer>().sharedMaterial=dark;
                saved=PrefabUtility.SaveAsPrefabAsset(root,path);if(!saved)throw new IOException(path);return saved;
            }
            finally{Object.DestroyImmediate(root);}
        }
    }
}
