using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class TimberTradeArt
    {
        public const string Folder=RegionAtlasScene.Art+"/TimberTrade";
        public static bool Capturing{get;private set;}
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasCommodityTradeProfile>(Folder+"/Settings.asset");
            if(!cfg){cfg=ScriptableObject.CreateInstance<AtlasCommodityTradeProfile>();cfg.collectionYard=Make(p);AssetDatabase.CreateAsset(cfg,Folder+"/Settings.asset");}
            p.commodityTrade=cfg;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();p.Validate();
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        static GameObject Make(RegionAtlasProfile p){
            var root=new GameObject("木材收购与量材台");var wood=new AtlasMesh();var cut=new AtlasMesh();var iron=new AtlasMesh();var snow=new AtlasMesh();
            var paint=new AtlasMesh();
            try{
                // Compact measuring deck: representative timber, never an inventory count.
                wood.Box(new Vector3(-.35f,.13f,0),new Vector3(1.65f,.26f,1.35f),Quaternion.identity);
                foreach(float z in new[]{-.49f,.49f})wood.Box(new Vector3(-.35f,.29f,z),new Vector3(1.7f,.10f,.12f),Quaternion.identity);
                for(int j=0;j<3;j++){
                    float z=-.36f+j*.36f;float radius=.17f;var c=new Vector3(-.35f,.49f,z);
                    for(int i=0;i<6;i++){
                        float a=i*Mathf.PI/3,b=(i+1)*Mathf.PI/3;
                        var v=new Vector3(0,Mathf.Cos(a),Mathf.Sin(a))*radius;var w=new Vector3(0,Mathf.Cos(b),Mathf.Sin(b))*radius;
                        wood.Quad(c+v+Vector3.left*.83f,c+w+Vector3.left*.83f,c+w+Vector3.right*.83f,c+v+Vector3.right*.83f);
                        cut.Triangle(c+Vector3.left*.835f,c+w+Vector3.left*.835f,c+v+Vector3.left*.835f);
                        cut.Triangle(c+Vector3.right*.835f,c+v+Vector3.right*.835f,c+w+Vector3.right*.835f);
                    }
                }
                // Measuring upright and sliding crossbar make this distinct from a saw bench.
                iron.Box(new Vector3(-.42f,.79f,-.68f),new Vector3(1.5f,.075f,.09f),Quaternion.identity);
                iron.Box(new Vector3(-1.12f,.66f,-.68f),new Vector3(.08f,.50f,.09f),Quaternion.identity);
                iron.Box(new Vector3(.24f,.70f,-.68f),new Vector3(.07f,.36f,.11f),Quaternion.identity);
                for(int i=0;i<6;i++)cut.Box(new Vector3(-.95f+i*.20f,.84f,-.69f),new Vector3(.035f,.035f,.07f),Quaternion.identity);
                foreach(float z in new[]{-.50f,.50f})wood.Box(new Vector3(.94f,.79f,z),new Vector3(.10f,1.58f,.11f),Quaternion.identity);
                paint.Box(new Vector3(.94f,1.08f,.04f),new Vector3(.10f,.62f,.86f),Quaternion.identity);
                for(int i=0;i<3;i++)cut.Box(new Vector3(.875f,1.20f-i*.14f,-.04f),new Vector3(.025f,.045f,.48f-i*.08f),Quaternion.identity);
                wood.Box(new Vector3(.87f,.67f,0),new Vector3(.54f,.08f,1.15f),Quaternion.identity);
                paint.Box(new Vector3(.9f,1.63f,0),new Vector3(.72f,.08f,1.36f),Quaternion.Euler(0,0,-8));
                snow.Box(new Vector3(.93f,1.70f,.18f),new Vector3(.56f,.04f,.82f),Quaternion.Euler(0,0,-8));
                snow.Box(new Vector3(-.55f,.665f,.35f),new Vector3(.65f,.035f,.16f),Quaternion.identity);
                Save(wood,"量材台与木料",p.landscape.timber);Save(iron,"量材尺",p.bridges.steel);Save(snow,"收购台残雪",p.landscape.snow);
                Save(cut,"木端与刻线",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/RoadsideWork/CutWood.mat"));
                Save(paint,"旧收料记录板",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/FadedCanvas.mat"));
                return PrefabUtility.SaveAsPrefabAsset(root,Folder+"/CollectionYard.prefab");
                void Save(AtlasMesh m,string name,Material mat){
                    if(!mat)throw new InvalidDataException("木材收购台缺少材质："+name);
                    var go=m.Build(name,root.transform,mat);var mesh=go.GetComponent<MeshFilter>().sharedMesh;
                    AssetDatabase.CreateAsset(mesh,Folder+"/"+name+".asset");var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
            }finally{Object.DestroyImmediate(root);}
        }
    }
}
