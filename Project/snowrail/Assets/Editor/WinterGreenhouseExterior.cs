using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class WinterGreenhouseExterior
    {
        internal const string Folder="Assets/Art/WinterFoodSanctuaryV01/Modules/";
        internal static void Apply(GameObject root,bool wheat)
        {
            string name=wheat?"小麦暖棚":"土豆暖棚";
            var crop=root.transform.Find("种植").GetComponent<MeshFilter>().sharedMesh;
            var built=WinterCropGeometry.Build(wheat).Mesh(name+"-种植");
            // Mesh setters notify the renderer; CopySerialized alone can leave old GPU buffers alive.
            crop.Clear();crop.indexFormat=built.indexFormat;crop.vertices=built.vertices;crop.normals=built.normals;
            crop.colors32=built.colors32;crop.uv=built.uv;crop.triangles=built.triangles;crop.bounds=built.bounds;
            crop.UploadMeshData(false);EditorUtility.SetDirty(crop);Object.DestroyImmediate(built);
            var old=root.transform.Find("暖棚外饰");if(old)Object.DestroyImmediate(old.gameObject);
            var detail=new GameObject("暖棚外饰").transform;detail.SetParent(root.transform,false);
            var frame=AssetDatabase.LoadAssetAtPath<Material>(Folder+"保温框架.mat");
            var earth=AssetDatabase.LoadAssetAtPath<Material>(Folder+"暖土.mat");
            if(!frame||!earth)throw new FileNotFoundException("缺少暖棚框架或土壤材质。");
            void Box(string n,Vector3 at,Vector3 size,Material mat,Quaternion? rotation=null){
                var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=n;Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(detail,false);go.transform.localPosition=at;go.transform.localRotation=rotation??Quaternion.identity;
                go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=mat;
            }
            void Beam(string n,Vector3 a,Vector3 b,float width)=>Box(n,(a+b)*.5f,new Vector3(width,(b-a).magnitude,width),frame,Quaternion.FromToRotation(Vector3.up,b-a));
            var corners=new Vector3[6];for(int i=0;i<6;i++)corners[i]=new Vector3(Mathf.Cos(i*Mathf.PI/3)*5.8f,.12f,Mathf.Sin(i*Mathf.PI/3)*5.8f);
            for(int i=0;i<6;i++)
            {
                var a=corners[i];var z=corners[(i+1)%6];var middle=(a+z)*.5f;
                // Front side has a central door; other facets have one mullion.
                if(i!=4){Beam("侧窗中梃",middle,middle+Vector3.up*2.5f,.055f);Beam("保温裙板上沿",a+Vector3.up*.36f,z+Vector3.up*.36f,.07f);}
                else
                {
                    foreach(int sign in new[]{-1,1})Beam("暖棚门框",middle+Vector3.right*sign*.52f,middle+Vector3.right*sign*.52f+Vector3.up*2.12f,.085f);
                    Beam("暖棚门楣",middle+new Vector3(-.52f,2.12f,0),middle+new Vector3(.52f,2.12f,0),.085f);
                    Box("门下保温板",middle+new Vector3(0,.36f,0),new Vector3(.95f,.68f,.07f),frame);
                    Box("门拉手",middle+new Vector3(.36f,1.10f,-.075f),new Vector3(.045f,.23f,.045f),frame);
                }
                Beam("顶棚分格",middle+Vector3.up*2.5f,Vector3.up*4,.045f);
            }
            // Raised soil strips stay inside the existing hex parcel and preserve its central footpath.
            for(float z=-3.9f;z<=3.9f;z+=.78f)
            {
                float half=Mathf.Sqrt(20-z*z);float length=half-.62f;
                if(length<=0)continue;
                foreach(int sign in new[]{-1,1})Box("暖土种植垄",new Vector3(sign*(.62f+length*.5f),.135f,z),new Vector3(length,.035f,.32f),earth);
            }
        }
    }
}
