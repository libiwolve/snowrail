using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class TerminusStopArt
    {
        public const string Folder=RegionAtlasScene.Art+"/TerminusStop";
        public static void Install()
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            p.terminusStop=Make(p);EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
        }
        static GameObject Make(RegionAtlasProfile p)
        {
            string path=Folder+"/OldBufferStop.prefab";
            var root=new GameObject("旧式斜撑车挡");
            var iron=new AtlasMesh();var wood=new AtlasMesh();var snow=new AtlasMesh();var paint=new AtlasMesh();
            try{
                // The saved end is the train's stopping reference. The beam sits ahead of its nose.
                foreach(float x in new[]{-.42f,.42f}){
                    Beam(iron,new Vector3(x,.06f,-.25f),new Vector3(x,.06f,2.15f),.10f);
                    Beam(iron,new Vector3(x,.06f,.85f),new Vector3(x,.55f,1.20f),.12f);
                    Beam(iron,new Vector3(x,.55f,1.20f),new Vector3(x,.06f,2.10f),.12f);
                    iron.Box(new Vector3(x,.08f,1.1f),new Vector3(.25f,.10f,.42f),Quaternion.identity);
                    iron.Box(new Vector3(x,.54f,1.01f),new Vector3(.25f,.22f,.08f),Quaternion.identity);
                }
                wood.Box(new Vector3(0,.55f,1.19f),new Vector3(1.65f,.30f,.25f),Quaternion.identity);
                // Buried sleeper stacks support the short frame beyond the rail ribbon.
                foreach(float z in new[]{.42f,1.86f})for(int layer=0;layer<3;layer++)
                    wood.Box(new Vector3(0,-.11f-layer*.21f,z),new Vector3(1.22f,.22f,.30f),Quaternion.identity);
                for(int i=0;i<4;i++)paint.Box(new Vector3(-.61f+i*.40f,.55f,1.052f),new Vector3(.16f,.25f,.018f),Quaternion.identity);
                snow.Box(new Vector3(.12f,.727f,1.20f),new Vector3(1.15f,.055f,.25f),Quaternion.identity);
                Beam(iron,new Vector3(.65f,.06f,1.74f),new Vector3(.61f,1.25f,1.74f),.065f);
                // Small, bent hex stop board: no light or automatic information reveal.
                var center=new Vector3(.61f,1.25f,1.72f);
                for(int i=0;i<6;i++){
                    float a=(30+i*60)*Mathf.Deg2Rad,b=(90+i*60)*Mathf.Deg2Rad;
                    paint.Triangle(center,center+new Vector3(Mathf.Cos(b),Mathf.Sin(b),0)*.22f,
                        center+new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*.22f);
                }
                snow.Box(center+Vector3.back*.015f,new Vector3(.29f,.045f,.02f),Quaternion.Euler(0,0,7));
                string matPath=Folder+"/FadedOxide.mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if(!mat){mat=new Material(p.routeDamage.rust);mat.SetColor("_BaseColor",new Color(.39f,.18f,.14f));AssetDatabase.CreateAsset(mat,matPath);}
                Save(iron,"车挡钢架",p.routeDamage.rust);Save(wood,"缓冲旧木梁",p.landscape.timber);
                Save(snow,"车挡积雪与旧白漆",p.landscape.snow);Save(paint,"褪色挡车条纹",mat);
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                void Save(AtlasMesh mesh,string name,Material material){
                    var go=mesh.Build(name,root.transform,material);var filter=go.GetComponent<MeshFilter>();var generated=filter.sharedMesh;
                    string meshPath=Folder+"/"+name+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                    if(old){EditorUtility.CopySerialized(generated,old);old.UploadMeshData(false);EditorUtility.SetDirty(old);filter.sharedMesh=old;Object.DestroyImmediate(generated);}
                    else AssetDatabase.CreateAsset(generated,meshPath);
                    var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static void Beam(AtlasMesh mesh,Vector3 a,Vector3 b,float width)=>
            mesh.Box((a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),Quaternion.LookRotation(b-a));
    }
}
