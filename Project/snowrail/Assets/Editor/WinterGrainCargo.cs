using System.IO;
using UnityEditor;
using UnityEngine;

namespace Snowrail.ArtTools
{
    // One static exterior mesh; keep the platform floor, weighing table and railway-side aisle free.
    internal static class WinterGrainCargo
    {
        public const string Label="外运粮食 · 木筐与麦穗牌";
        public static void Add(GameObject platform,string folder)
        {
            if(platform.transform.Find(Label))return;
            string meshPath=folder+"/FreightCratesAndSign.asset",matPath=folder+"/FreightPaint.mat";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(!mesh){mesh=Build();AssetDatabase.CreateAsset(mesh,meshPath);}
            if(!mat){var shader=Shader.Find("Snowrail/Journey Art");
                if(!shader)throw new InvalidDataException("缺少沙盘顶点色材质。");
                mat=new Material(shader){name="粮运木作与旧漆"};AssetDatabase.CreateAsset(mat,matPath);}
            var go=new GameObject(Label);go.transform.SetParent(platform.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;
        }
        static Mesh Build()
        {
            var b=new JourneyArtGeometry.Builder();
            Color pine=new Color32(137,102,68,255),light=new Color32(172,141,98,255),iron=new Color32(54,66,66,255),
                slate=new Color32(38,74,73,255),ochre=new Color32(220,179,93,255);
            void Quad(Vector3 a,Vector3 d,Vector3 c,Vector3 e,Color tint){
                b.Triangle(a,d,c,tint);b.Triangle(a,c,e,tint);}
            void Box(Vector3 p,Vector3 size,Color tint){
                var h=size*.5f;
                foreach(var basis in new[]{(Vector3.right,Vector3.up,Vector3.forward),(Vector3.up,Vector3.forward,Vector3.right),(Vector3.forward,Vector3.right,Vector3.up)})
                {
                    var u=Vector3.Scale(basis.Item2,h);var v=Vector3.Scale(basis.Item3,h);var n=Vector3.Scale(basis.Item1,h);
                    Quad(p+n-u-v,p+n+u-v,p+n+u+v,p+n-u+v,tint);
                    Quad(p-n-u-v,p-n-u+v,p-n+u+v,p-n+u-v,tint);
                }
            }
            void Tuber(Vector3 center,float rx,float ry,float rz,int seed){
                var c=Color.Lerp(new Color32(158,123,76,255),new Color32(190,152,100,255),(seed%5)/4f);
                Vector3 Ring(int j,float y,float s){float a=j*Mathf.PI/3+seed*.71f;
                    return center+new Vector3(Mathf.Cos(a)*rx*s,y*ry,Mathf.Sin(a)*rz*s);}
                for(int j=0;j<6;j++){
                    var a=Ring(j,-.43f,.91f);var d=Ring(j+1,-.43f,.91f);var f=Ring(j,.42f,.85f);var e=Ring(j+1,.42f,.85f);
                    Quad(a,f,e,d,c);
                    b.Triangle(f,center+new Vector3(rx*.13f,ry,0),e,c);
                    b.Triangle(a,d,center-Vector3.up*ry,c);
                }
            }
            void Crate(Vector3 p,bool full){
                Box(p+Vector3.up*.045f,new Vector3(.90f,.09f,.74f),pine);
                foreach(float side in new[]{-1f,1f}){
                    foreach(float end in new[]{-1f,1f})Box(p+new Vector3(side*.427f,.25f,end*.351f),new Vector3(.078f,.50f,.078f),pine);
                    for(int k=0;k<3;k++){
                        float y=.135f+k*.148f;
                        Box(p+new Vector3(side*.44f,y,0),new Vector3(.055f,.106f,.76f),k==2?light:pine);
                        Box(p+new Vector3(0,y,side*.363f),new Vector3(.84f,.106f,.052f),k==2?light:pine);
                    }
                }
                if(!full)return;
                // The hollow crate is filled up to the lip; the top layer has distinct faceted tubers.
                Box(p+Vector3.up*.20f,new Vector3(.80f,.27f,.65f),new Color32(106,83,53,255));
                for(int row=0;row<3;row++)for(int col=0;col<3;col++){
                    int k=row*3+col;Tuber(p+new Vector3((col-1)*.248f+.015f*(row%2),.408f+.018f*(k%3),(row-1)*.205f),
                        .126f+.008f*(k%2),.099f,.106f,k);}
                Tuber(p+new Vector3(.06f,.50f,-.015f),.14f,.088f,.108f,11);
            }
            Crate(new Vector3(.40f,.825f,4.76f),true); // On the existing mechanical scale.
            Crate(new Vector3(.50f,.44f,3.19f),true);
            // Two-sided painted emblem below the eaves, legible from either side of the platform.
            Box(new Vector3(.11f,2.51f,-4.5f),new Vector3(1.42f,.89f,.09f),slate);
            foreach(float x in new[]{-.40f,.62f})Box(new Vector3(x,2.99f,-4.5f),new Vector3(.055f,.30f,.055f),iron);
            foreach(float face in new[]{-1f,1f}){
                float z=-4.5f+face*.052f;Box(new Vector3(.11f,2.5f,z),new Vector3(.037f,.66f,.017f),ochre);
                for(int k=0;k<3;k++)foreach(int side in new[]{-1,1}){
                    float y=2.24f+k*.15f;
                    var a=new Vector3(.11f,y,z);var tip=a+new Vector3(side*(.31f-k*.05f),.22f,0);
                    var c=a+new Vector3(side*.075f,.14f,0);var d=a+new Vector3(side*.20f,.07f,0);
                    if(side*face>0)Quad(a,d,tip,c,ochre);else Quad(a,c,tip,d,ochre);
                }
            }
            return b.Mesh("粮运站木条筐、土豆与双面麦穗牌");
        }
    }
}
