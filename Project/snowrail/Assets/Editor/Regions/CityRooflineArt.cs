using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // Source prefab authoring only; runtime uses the existing compact settlement composition.
    public static class CityRooflineArt
    {
        public const string Folder=SettlementArtAssets.Folder+"/CityRooflines";
        public static GameObject Make(RegionAtlasProfile profile,GameObject original,int style){
            string path=Folder+"/Housing-"+style+".prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing;
            var root=new GameObject(new[]{"坡顶街楼","阶梯公寓","六角塔楼"}[style]);
            var walls=new AtlasMesh();var dark=new AtlasMesh();var roof=new AtlasMesh();var snow=new AtlasMesh();var warm=new AtlasMesh();
            try{
                Box(walls,0,.10f,0,3.4f,.20f,2.8f);
                if(style==0){
                    Box(walls,0,1.95f,0,3.05f,3.7f,2.45f);
                    // Long steep roof, with two small dormers and a single surviving flue.
                    foreach(float side in new[]{-1f,1f}){
                        roof.Box(new Vector3(0,4.15f,side*.7f),new Vector3(3.35f,.12f,1.68f),Quaternion.Euler(side*31,0,0));
                        snow.Box(new Vector3(-.10f,4.23f,side*.68f),new Vector3(3.04f,.065f,1.47f),Quaternion.Euler(side*31,0,0));
                    }
                    foreach(float x in new[]{-.85f,.85f}){
                        Box(walls,x,4.02f,-.85f,.48f,.58f,.55f);Box(snow,x,4.35f,-.85f,.59f,.09f,.64f);
                        Box(dark,x,4.04f,-1.14f,.25f,.25f,.035f);
                    }
                    Box(walls,1.1f,4.65f,.4f,.25f,1.05f,.28f);Box(dark,1.1f,5.19f,.4f,.30f,.08f,.32f);
                    Windows(-1.525f,1.525f,-1.225f,1.225f,4,.8f);
                }else if(style==1){
                    // Three receding heights. Roof snow follows the terraces rather than one flat slab.
                    for(int wing=0;wing<3;wing++){
                        float x=-1.02f+wing*1.02f,h=5.6f-wing*1.3f;
                        Box(walls,x,.2f+h*.5f,0,.99f,h,2.45f);
                        Box(snow,x,h+.25f,0,1.06f,.12f,2.57f);
                        Box(dark,x,h+.38f,.92f,.65f,.24f,.10f);
                        for(int row=0;row<6-wing;row++)foreach(float z in new[]{-1.24f,1.24f})
                            Box(row==0&&wing==2?warm:dark,x,.70f+row*.79f,z,.46f,.39f,.045f);
                    }
                    for(int row=0;row<6;row++)foreach(float z in new[]{-.72f,.14f,.85f})
                        Box(dark,-1.53f,.70f+row*.79f,z,.045f,.39f,.40f);
                    // A few old braces make the tall end read as an occupied remnant, not a pristine block.
                    Box(roof,1.02f,1.72f,-1.28f,.64f,.12f,.08f);
                }else{
                    Hex(walls,Vector3.up*.2f,1.45f,6.7f);
                    Hex(dark,Vector3.up*6.85f,1.50f,.22f);
                    Hex(snow,Vector3.up*7.07f,1.56f,.15f);
                    for(int face=0;face<6;face++){
                        float a=(face*60+30)*Mathf.Deg2Rad;
                        var outward=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));var rotation=Quaternion.LookRotation(outward);
                        for(int row=0;row<7;row++){
                            var m=row==1&&face==4?warm:dark;
                            m.Box(outward*1.267f+Vector3.up*(.75f+row*.86f),new Vector3(.53f,.42f,.045f),rotation);
                        }
                    }
                    Box(walls,0,.66f,-1.15f,1.15f,.92f,.78f);Box(snow,0,1.17f,-1.15f,1.26f,.11f,.91f);
                    Box(roof,0,7.35f,0,.12f,.46f,.12f);
                }
                Box(dark,0,.56f,-1.43f,.46f,.80f,.06f);
                Box(snow,0,1.05f,-1.50f,.76f,.10f,.45f);
                string mats="Assets/Art/WinterCityVariedV03/Modules/";
                Build(walls,"主体",Load(style==0?"旧赭砖":style==1?"灰蓝保温板":"旧混凝土"));
                Build(dark,"暗窗与铁件",Load("暗铁"));Build(roof,"旧屋面",profile.landscape.timber);
                Build(snow,"积雪",profile.landscape.snow);Build(warm,"少量暖窗",Load("保温窗暖色"));
                var from=SettlementArtAssets.Bounds(root);var to=SettlementArtAssets.Bounds(original);
                foreach(var filter in root.GetComponentsInChildren<MeshFilter>()){
                    var mesh=filter.sharedMesh;
                    mesh.vertices=mesh.vertices.Select(v=>new Vector3(
                        to.min.x+(v.x-from.min.x)*to.size.x/from.size.x,
                        to.min.y+(v.y-from.min.y)*to.size.y/from.size.y,
                        to.min.z+(v.z-from.min.z)*to.size.z/from.size.z)).ToArray();
                    mesh.RecalculateNormals();mesh.RecalculateBounds();
                    AssetDatabase.CreateAsset(mesh,Folder+"/Housing-"+style+"-"+filter.name+".asset");
                    var owner=filter.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
                return PrefabUtility.SaveAsPrefabAsset(root,path);
                Material Load(string name){var m=AssetDatabase.LoadAssetAtPath<Material>(mats+name+".mat");if(!m)throw new InvalidDataException("城市轮廓材质缺失："+name);return m;}
                void Build(AtlasMesh mesh,string name,Material material)=>mesh.Build(name,root.transform,material);
                void Windows(float left,float right,float front,float back,int rows,float step){
                    for(int row=0;row<rows;row++)foreach(float x in new[]{-.98f,0,.98f})foreach(float z in new[]{front-.02f,back+.02f})
                        Box(row==0&&x==0?warm:dark,x,.68f+row*step,z,.40f,.40f,.04f);
                    for(int row=0;row<rows;row++)foreach(float x in new[]{left-.02f,right+.02f})foreach(float z in new[]{-.65f,.65f})
                        Box(dark,x,.68f+row*step,z,.04f,.40f,.40f);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        static void Box(AtlasMesh m,float x,float y,float z,float w,float h,float d)=>m.Box(new Vector3(x,y,z),new Vector3(w,h,d),Quaternion.identity);
        static void Hex(AtlasMesh m,Vector3 p,float radius,float height){
            for(int i=0;i<6;i++){
                float a=i*Mathf.PI/3,b=(i+1)*Mathf.PI/3;
                var u=p+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*radius;var v=p+new Vector3(Mathf.Cos(b),0,Mathf.Sin(b))*radius;
                m.Quad(u,v,v+Vector3.up*height,u+Vector3.up*height);
                m.Triangle(p+Vector3.up*height,v+Vector3.up*height,u+Vector3.up*height);
            }
        }
    }
}
