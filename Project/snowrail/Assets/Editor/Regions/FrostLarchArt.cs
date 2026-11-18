using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // Region-only models: the original journey trees remain available to older scenes.
    public static class FrostLarchArt
    {
        public const string Folder=RegionAtlasScene.Art+"/Forest/FrostLarch";
        public static GameObject[] Create(RegionAtlasProfile profile)
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var bark=Paint("灰褐树皮",new Color(.27f,.25f,.22f));
            var ochre=Paint("残留暗金针叶",new Color(.43f,.33f,.16f));
            var pale=Paint("褪色针叶",new Color(.54f,.43f,.25f));
            var prefabs=new GameObject[3];
            for(int variant=0;variant<3;variant++){
                string name=new[]{"疏金落叶松","积雪落叶松","近裸落叶松"}[variant];
                var root=new GameObject(name);
                try{
                    var geometry=new FrostLarchGeometry(variant);geometry.Build();
                    Save(geometry.bark,"枝干",bark);Save(geometry.needles,"暗金针叶",ochre);
                    Save(geometry.tips,"浅色针叶",pale);Save(geometry.snow,"枝雪",profile.landscape.snow);
                    prefabs[variant]=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/"+name+".prefab");
                    void Save(AtlasMesh source,string part,Material material){
                        var go=source.Build(part,root.transform,material);if(!go)return;
                        var filter=go.GetComponent<MeshFilter>();var mesh=filter.sharedMesh;
                        string path=Folder+"/"+name+"-"+part+".asset";
                        var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                        if(existing){existing.Clear();existing.vertices=mesh.vertices;existing.triangles=mesh.triangles;existing.normals=mesh.normals;existing.RecalculateBounds();EditorUtility.SetDirty(existing);filter.sharedMesh=existing;Object.DestroyImmediate(mesh);}
                        else AssetDatabase.CreateAsset(mesh,path);
                        var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                    }
                }finally{Object.DestroyImmediate(root);}
            }
            return prefabs;
        }
        static Material Paint(string name,Color color){
            string path=Folder+"/"+name+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,path);}
            material.SetColor("_BaseColor",color);material.SetFloat("_Smoothness",.08f);EditorUtility.SetDirty(material);return material;
        }
    }

    internal sealed class FrostLarchGeometry
    {
        internal readonly AtlasMesh bark=new AtlasMesh(),needles=new AtlasMesh(),tips=new AtlasMesh(),snow=new AtlasMesh();
        readonly int variant;
        internal FrostLarchGeometry(int variant){this.variant=variant;}
        Vector3 Trunk(float y)=>new Vector3(.025f*Mathf.Sin(y*1.7f+variant),y,.014f*y*Mathf.Sin(variant+1));
        internal void Build(){
            for(int i=0;i<9;i++)Branch(Trunk(i*.43f),Trunk((i+1)*.43f),Mathf.Lerp(.085f,.012f,i/9f),Mathf.Lerp(.085f,.012f,(i+1)/9f));
            // Distinct, open tiers and pendulous fine twigs rather than closed foliage cones.
            for(int tier=0;tier<8;tier++)for(int arm=0;arm<4;arm++){
                int id=tier*4+arm;float angle=arm*Mathf.PI*.5f+tier*1.13f+variant*.47f;
                var dir=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));var side=Vector3.Cross(dir,Vector3.up);
                float length=(1.03f-tier*.105f)*(1-.08f*((id+variant)%3));
                var start=Trunk(.63f+tier*.39f+arm*.034f);
                var elbow=start+dir*length*.56f-Vector3.up*.085f;
                var end=start+dir*length+Vector3.up*(.07f-tier*.006f);
                Branch(start,elbow,.025f,.015f);Branch(elbow,end,.015f,.005f);
                for(int twig=0;twig<4;twig++){
                    var anchor=Vector3.Lerp(elbow,end,.12f+twig*.22f);
                    var tip=anchor+side*((twig%2==0?-1:1)*length*.20f)+dir*.06f-Vector3.up*(.14f+.025f*(twig%2));
                    Branch(anchor,tip,.008f,.003f);
                    bool retained=variant==0?(id+twig)%3!=0:variant==1?(id+twig)%4==0:(id+twig)%9==0;
                    if(retained)for(int tuft=0;tuft<3;tuft++){
                        var point=Vector3.Lerp(anchor,tip,.30f+tuft*.27f);
                        NeedleFan((id+twig+tuft)%3==0?tips:needles,point,dir,side,.075f+.01f*(id%3));
                    }
                }
                if((variant==1&&id%2==0)||(variant!=1&&id%5==0))SnowStrip(Vector3.Lerp(start,elbow,.18f),Vector3.Lerp(start,elbow,.94f),.027f);
            }
        }
        void Branch(Vector3 a,Vector3 b,float radius,float endRadius){
            var axis=(b-a).normalized;var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized;var v=Vector3.Cross(axis,u);
            for(int i=0;i<5;i++){
                Vector3 Rad(int k)=>u*Mathf.Cos(k*Mathf.PI*.4f)+v*Mathf.Sin(k*Mathf.PI*.4f);
                var r=Rad(i);var s=Rad(i+1);bark.Quad(a+r*radius,a+s*radius,b+s*endRadius,b+r*endRadius);
                bark.Triangle(b,b+r*endRadius,b+s*endRadius);
            }
        }
        static void NeedleFan(AtlasMesh mesh,Vector3 p,Vector3 dir,Vector3 side,float length){
            // Thin fans of individual needles; both sides are drawn, with no solid clumps.
            for(int i=0;i<5;i++){
                float spread=(i-2)*.43f;var axis=(dir*.45f+side*spread-Vector3.up*.55f).normalized;
                var tip=p+axis*length;var middle=Vector3.Lerp(p,tip,.45f);var width=Vector3.Cross(axis,dir).normalized*.012f;
                mesh.Triangle(p,middle-width,tip);mesh.Triangle(tip,middle+width,p);
                mesh.Triangle(tip,middle-width,p);mesh.Triangle(p,middle+width,tip);
            }
        }
        void SnowStrip(Vector3 a,Vector3 b,float width){
            var side=Vector3.Cross(b-a,Vector3.up).normalized*width;a+=Vector3.up*.025f;b+=Vector3.up*.019f;
            var ridge=Vector3.Lerp(a,b,.5f)+Vector3.up*.018f;
            snow.Triangle(a-side,ridge,b-side*.65f);snow.Triangle(a+side,b+side*.65f,ridge);
            snow.Triangle(a-side,a+side,ridge);snow.Triangle(b-side*.65f,ridge,b+side*.65f);
        }
    }
}
