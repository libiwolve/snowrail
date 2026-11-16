using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class BirchBarkArt
    {
        public const string Folder="Assets/Art/RegionAtlasV02/Forest/BirchBark";
        public static GameObject[] Create(){
            if(Directory.Exists(Folder))throw new IOException("已有白桦树皮素材，不覆盖。");
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var paint=new Material(Shader.Find("Universal Render Pipeline/Lit"));paint.SetColor("_BaseColor",new Color(.24f,.23f,.20f));paint.SetFloat("_Smoothness",.05f);
            AssetDatabase.CreateAsset(paint,Folder+"/BarkScars.mat");var result=new GameObject[3];
            for(int variant=0;variant<3;variant++){
                var original=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/WinterBirch/Birch"+variant+".prefab");
                var root=new GameObject("冬桦树皮"+variant);
                try{
                    var child=(GameObject)PrefabUtility.InstantiatePrefab(original);child.transform.SetParent(root.transform,false);
                    var marks=new AtlasMesh();
                    Vector3 Trunk(float y)=>new Vector3(Mathf.Sin(y*1.5f+2)*.035f,y-.07f,Mathf.Sin(y*.7f)*.04f);
                    for(int seg=0;seg<7;seg++){
                        var a=Trunk(seg*.49f);var b=Trunk((seg+1)*.49f);var axis=(b-a).normalized;
                        float radius=Mathf.Lerp(.085f,.025f,seg/8f);
                        var u=Vector3.Cross(axis,Vector3.right).normalized*radius;var v=Vector3.Cross(axis,u).normalized*radius;
                        int side=(seg*2+variant)%5;
                        for(int patch=0;patch<2;patch++){
                            int face=(side+patch*2)%5;float angle=face*Mathf.PI*2/5,next=(face+1)*Mathf.PI*2/5;
                            var left=u*Mathf.Cos(angle)+v*Mathf.Sin(angle);var right=u*Mathf.Cos(next)+v*Mathf.Sin(next);
                            var normal=(left+right).normalized*.0015f;
                            float height=.029f+.008f*((seg+variant)%3),t=.22f+patch*.39f;
                            var center=Vector3.Lerp(a,b,t)+normal;
                            var l=Vector3.Lerp(left,right,.06f);var rr=Vector3.Lerp(left,right,.87f);
                            marks.Quad(center+l-axis*height*.3f,center+rr-axis*height*.5f,center+rr+axis*height*.4f,center+l+axis*height*.5f);
                        }
                    }
                    var go=marks.Build("断续树皮横纹",root.transform,paint);var owner=go.GetComponent<AtlasGeneratedMeshOwner>();
                    AssetDatabase.CreateAsset(go.GetComponent<MeshFilter>().sharedMesh,Folder+"/Scars"+variant+".asset");owner.transient=false;Object.DestroyImmediate(owner);
                    result[variant]=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/Birch"+variant+".prefab");
                }finally{Object.DestroyImmediate(root);}
            }
            AssetDatabase.SaveAssets();return result;
        }
        public static GameObject[] Load(){var result=new GameObject[3];for(int i=0;i<3;i++){result[i]=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/Birch"+i+".prefab");if(!result[i])throw new InvalidDataException("缺少白桦树皮源模型。");}return result;}
    }
}
