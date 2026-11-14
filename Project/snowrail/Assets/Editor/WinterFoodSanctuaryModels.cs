using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Sandbox crop and shelter surfaces only; no navigable interiors or simulated yields.</summary>
    internal sealed class WinterFoodSanctuaryModels
    {
        readonly string folder;
        readonly Material earth,frame,glass,snow,leaf,grain;
        public WinterFoodSanctuaryModels(string folder)
        {
            this.folder=folder;Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            earth=Mat("暖土",new Color(.24f,.20f,.16f));frame=Mat("保温框架",new Color(.25f,.32f,.30f));
            snow=Mat("雪檐",new Color(.85f,.9f,.91f));leaf=Mat("土豆叶",new Color(.30f,.43f,.23f));
            grain=Mat("麦穗",new Color(.60f,.51f,.29f));glass=Mat("保温玻璃",new Color(.62f,.79f,.70f,.23f));
            glass.SetFloat("_Surface",1);glass.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);glass.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite",0);glass.SetFloat("_Cull",0);glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");glass.renderQueue=3000;
            glass.SetOverrideTag("RenderType","Transparent");glass.SetShaderPassEnabled("ShadowCaster",false);
        }
        Material Mat(string name,Color color)
        {
            var existing=AssetDatabase.LoadAssetAtPath<Material>(folder+"/"+name+".mat");if(existing)return existing;
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.1f);
            AssetDatabase.CreateAsset(m,folder+"/"+name+".mat");return m;
        }
        void Mesh(Transform root,string name,JourneyArtGeometry.Builder builder,Material material)
        {
            var mesh=builder.Mesh(name);AssetDatabase.CreateAsset(mesh,folder+"/"+root.name+"-"+name+".asset");
            var g=new GameObject(name);g.transform.SetParent(root,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
        static void Quad(JourneyArtGeometry.Builder b,Vector3 a,Vector3 c,Vector3 d,Vector3 e)
        {b.Triangle(a,c,d,Color.white);b.Triangle(a,d,e,Color.white);}
        public GameObject Crop(string name,bool wheat)
        {
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/"+name+".prefab");if(existing)return existing;
            var root=new GameObject(name).transform;
            var bed=new JourneyArtGeometry.Builder();var structure=new JourneyArtGeometry.Builder();var glazing=new JourneyArtGeometry.Builder();
            var crop=WinterCropGeometry.Build(wheat);var frost=WinterGreenhouseSnow.Build(wheat);
            float radius=5.8f,eaves=2.5f,peak=4;
            var corners=new Vector3[6];
            for(int k=0;k<6;k++)corners[k]=new Vector3(Mathf.Cos(k*Mathf.PI/3)*radius,.12f,Mathf.Sin(k*Mathf.PI/3)*radius);
            for(int k=0;k<6;k++)
            {
                var a=corners[k];var b=corners[(k+1)%6];
                bed.Triangle(Vector3.up*.12f,b,a,Color.white);
                Quad(bed,a,b,new Vector3(b.x,-.1f,b.z),new Vector3(a.x,-.1f,a.z));
                structure.Beam(a,b,.12f,Color.white);
                structure.Beam(a,a+Vector3.up*eaves,.07f,Color.white);
                structure.Beam(a+Vector3.up*eaves,b+Vector3.up*eaves,.07f,Color.white);
                structure.Beam(a+Vector3.up*eaves,Vector3.up*peak,.07f,Color.white);
                glazing.Triangle(a+Vector3.up*eaves,Vector3.up*peak,b+Vector3.up*eaves,Color.white);
                Quad(glazing,a,a+Vector3.up*eaves,b+Vector3.up*eaves,b);
            }
            Mesh(root,"六边种植床",bed,earth);Mesh(root,"种植",crop,wheat?grain:leaf);Mesh(root,"暖棚框架",structure,frame);Mesh(root,"薄雪檐",frost,snow);Mesh(root,"保温棚面",glazing,glass);
            WinterCropFooting.Bind(root.gameObject,folder);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,folder+"/"+name+".prefab");Object.DestroyImmediate(root.gameObject);return prefab;
        }
    }
}
