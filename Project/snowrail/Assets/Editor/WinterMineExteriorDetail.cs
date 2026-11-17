using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Surface dressing only: keep the fitted portal, its closed back and placement anchors.
    internal static class WinterMineExteriorDetail
    {
        const string Folder="Assets/Art/WinterMineEntranceK1Surface/Facade/";
        public static void Apply(GameObject root)
        {
            Material Mat(string name)=>AssetDatabase.LoadAssetAtPath<Material>(Folder+name+".mat")??throw new FileNotFoundException(name);
            var snow=Mat("风积雪");var iron=Mat("铁件");var rust=Mat("锈皮");
            var previous=root.transform.Find("矿口风雪外饰");if(previous)Object.DestroyImmediate(previous.gameObject);
            var detail=new GameObject("矿口风雪外饰").transform;detail.SetParent(root.transform,false);
            int faces=0;
            foreach(var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                if(!mf)continue;
                bool portal=mf.name=="不规则岩壁洞口";
                if(!portal&&!mf.name.StartsWith("洞侧碎岩",StringComparison.Ordinal))continue;
                if(mf.name.EndsWith("积雪",StringComparison.Ordinal))continue;
                var old=mf.transform.Find("贴坡积雪");if(old)Object.DestroyImmediate(old.gameObject);
                var cap=new JourneyArtGeometry.Builder();
                var mesh=mf.sharedMesh;var v=mesh.vertices;var indices=mesh.triangles;
                for(int i=0;i<indices.Length;i+=3)
                {
                    var a=v[indices[i]];var b=v[indices[i+1]];var c=v[indices[i+2]];
                    var normal=Vector3.Cross(b-a,c-a).normalized;var middle=(a+b+c)/3;
                    // Leave steep faces exposed; no snow on the inner soffit or dark backing.
                    if(normal.y<(portal?.16f:.35f)||middle.y<(portal?3.65f:.22f))continue;
                    float inset=portal?1f:.96f;
                    a=Vector3.Lerp(middle,a,inset);b=Vector3.Lerp(middle,b,inset);c=Vector3.Lerp(middle,c,inset);
                    var lift=Vector3.up*(portal?.045f:.035f);
                    cap.Triangle(a+lift,b+lift,c+lift,Color.white);
                    void Edge(Vector3 p,Vector3 q){cap.Triangle(p,q,q+lift,Color.white);cap.Triangle(p,q+lift,p+lift,Color.white);}
                    Edge(a,b);Edge(b,c);Edge(c,a);faces++;
                }
                string meshName=portal?"岩面贴坡积雪":mf.name+"积雪";
                var built=cap.Mesh(meshName);string path=Folder+meshName+".asset";
                var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(saved){EditorUtility.CopySerialized(built,saved);Object.DestroyImmediate(built);}else{AssetDatabase.CreateAsset(built,path);saved=built;}
                // Each rock has its own fitted height in the parent site prefab. Snow must inherit it.
                var surface=new GameObject("贴坡积雪");surface.transform.SetParent(mf.transform,false);
                surface.AddComponent<MeshFilter>().sharedMesh=saved;surface.AddComponent<MeshRenderer>().sharedMaterial=snow;
            }
            if(faces<6)throw new InvalidDataException("未找到矿口向上的岩面。");
            void Box(string name,Vector3 p,Vector3 size,Material m){
                var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(detail,false);go.transform.localPosition=p;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=m;
            }
            foreach(int sign in new[]{-1,1})
            {
                Box("支柱锈铁护脚",new Vector3(sign*1.72f,.17f,.145f),new Vector3(.29f,.57f,.035f),rust);
                Box("梁柱连接铁板",new Vector3(sign*1.72f,2.69f,.13f),new Vector3(.34f,.48f,.045f),iron);
                Box("顶梁连接横片",new Vector3(sign*1.59f,2.8f,.115f),new Vector3(.57f,.16f,.035f),iron);
                foreach(float y in new[]{2.52f,2.8f})Box("锻铁铆钉",new Vector3(sign*1.72f,y,.092f),new Vector3(.075f,.075f,.04f),rust);
            }
            Box("顶梁断续积雪",new Vector3(-.47f,2.974f,.28f),new Vector3(1.32f,.038f,.29f),snow);
            Box("顶梁断续积雪",new Vector3(1.23f,2.973f,.28f),new Vector3(.78f,.036f,.29f),snow);
            Box("编号牌上薄雪",new Vector3(-.13f,3.409f,-.11f),new Vector3(1.39f,.033f,.15f),snow);
        }
    }
}
