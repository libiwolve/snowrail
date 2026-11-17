using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class WinterRailRemnantSignModels
    {
        const string Folder="Assets/Art/WinterRailRemnantSigns";
        static Material Mat(string name,Color color)
        {
            string path=Folder+"/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(mat)return mat;
            mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};mat.SetColor("_BaseColor",color);mat.SetFloat("_Smoothness",.03f);AssetDatabase.CreateAsset(mat,path);return mat;
        }
        internal static GameObject Model(bool military)
        {
            string name=military?"破损旧军用禁入牌":"褪色煤运标识",path=Folder+"/"+name+".prefab";
            var saved=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(saved)return saved;
            var root=new GameObject(name);var wood=Mat("风化牌柱",new Color(.30f,.28f,.24f));
            var rust=Mat("暗褐铁锈",new Color(.31f,.22f,.18f));var paint=Mat("褪色象牙漆",new Color(.60f,.59f,.48f));
            var dark=Mat("暗色旧标记",new Color(.12f,.15f,.15f));var red=Mat("暗红残漆",new Color(.40f,.20f,.18f));
            var snow=Mat("牌顶薄雪",new Color(.84f,.89f,.91f));
            try
            {
                GameObject Box(string label,Vector3 position,Vector3 scale,Material mat,Quaternion? rotation=null)
                {
                    var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=label;go.transform.SetParent(root.transform,false);
                    go.transform.localPosition=position;go.transform.localScale=scale;go.transform.localRotation=rotation??Quaternion.identity;
                    Object.DestroyImmediate(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=mat;return go;
                }
                Box("半埋牌柱",new Vector3(0,.65f,.035f),new Vector3(.085f,1.5f,.085f),wood);
                Box("下沿锈蚀横撑",new Vector3(0,1.05f,.025f),new Vector3(.48f,.06f,.07f),rust);
                if(military)
                {
                    Box("缺口主牌",new Vector3(-.055f,1.27f,0),new Vector3(.43f,.43f,.045f),paint);
                    Box("松脱右半板",new Vector3(.19f,1.28f,0),new Vector3(.12f,.35f,.045f),paint,Quaternion.Euler(0,0,-12));
                    Box("暗红禁入横杠",new Vector3(-.045f,1.27f,-.028f),new Vector3(.34f,.067f,.009f),red);
                    Box("缺角底锈",new Vector3(-.10f,1.10f,-.029f),new Vector3(.17f,.05f,.009f),rust);
                    Box("剥落上缘",new Vector3(.07f,1.45f,-.029f),new Vector3(.09f,.035f,.009f),rust);
                    Box("上沿薄雪",new Vector3(-.07f,1.5f,0),new Vector3(.39f,.025f,.065f),snow);
                }
                else
                {
                    Box("矿运旧牌",new Vector3(0,1.27f,0),new Vector3(.55f,.47f,.045f),paint);
                    // A small mining tub with angular coal, legible without a modern UI label.
                    Box("矿斗图案",new Vector3(0,1.26f,-.028f),new Vector3(.30f,.105f,.009f),dark);
                    Box("矿斗底框",new Vector3(0,1.19f,-.028f),new Vector3(.22f,.02f,.009f),dark);
                    foreach(float x in new[]{-.085f,.085f})Box("矿斗轮",new Vector3(x,1.155f,-.028f),new Vector3(.045f,.045f,.009f),dark);
                    var geometry=new JourneyArtGeometry.Builder();
                    foreach(float x in new[]{-.10f,.015f,.105f})
                    {
                        var a=new Vector3(x-.07f,1.31f,-.031f);var b=new Vector3(x,1.405f,-.031f);var c=new Vector3(x+.06f,1.31f,-.031f);
                        geometry.Triangle(a,b,c,Color.white);geometry.Triangle(a,c,b,Color.white);
                    }
                    var mesh=geometry.Mesh("煤块旧图案");AssetDatabase.CreateAsset(mesh,Folder+"/CoalMark.asset");
                    var emblem=new GameObject("煤块图案");emblem.transform.SetParent(root.transform,false);emblem.AddComponent<MeshFilter>().sharedMesh=mesh;emblem.AddComponent<MeshRenderer>().sharedMaterial=dark;
                    Box("锈蚀边角",new Vector3(.21f,1.08f,-.029f),new Vector3(.08f,.06f,.009f),rust);
                    Box("上沿薄雪",new Vector3(-.045f,1.52f,0),new Vector3(.43f,.03f,.067f),snow);
                }
                saved=PrefabUtility.SaveAsPrefabAsset(root,path);if(!saved)throw new IOException(path);return saved;
            }
            finally{Object.DestroyImmediate(root);}
        }
    }
}
