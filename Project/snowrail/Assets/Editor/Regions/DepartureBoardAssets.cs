using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class DepartureBoardAssets
    {
        const string Folder=RegionAtlasScene.Art+"/RouteReports";
        public static void InstallAndBuild(){
            var atlas=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var cfg=atlas.reports;
            string path=Folder+"/DepartureLedger.prefab";
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!prefab){
                var root=new GameObject("巡道交接牌");
                try{
                    var wood=atlas.landscape.timber;var iron=atlas.landscape.railSteel;
                    var paper=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/OldPaper.mat");
                    if(!paper)throw new InvalidDataException("缺少交接簿纸张材质。");
                    foreach(float x in new[]{-.45f,.45f})Box("支柱",x,.74f,-.1f,.12f,1.48f,.13f,wood);
                    Box("木背板",0,1.05f,-.1f,1.13f,.76f,.12f,wood);
                    Box("雪檐",0,1.55f,-.04f,1.28f,.1f,.60f,iron,-7);
                    Box("残雪",-.05f,1.62f,-.06f,1.09f,.055f,.49f,atlas.landscape.snow,-7);
                    Box("巡线简图",-.13f,1.13f,-.024f,.75f,.40f,.022f,paper);
                    Box("上行线",-.22f,1.07f,.002f,.022f,.20f,.018f,iron);
                    foreach(float s in new[]{-1f,1f})Box("分道",-.22f+s*.058f,1.22f,.002f,.022f,.19f,.018f,iron,0,-s*37);
                    Box("交接簿托台",0,.74f,.12f,1.18f,.065f,.47f,wood);
                    Box("敞开的左页",-.18f,.79f,.13f,.33f,.032f,.34f,paper,0,5);
                    Box("敞开的右页",.15f,.79f,.13f,.33f,.032f,.34f,paper,0,-5);
                    prefab=PrefabUtility.SaveAsPrefabAsset(root,path);
                    void Box(string n,float x,float y,float z,float w,float h,float d,Material mat,float pitch=0,float roll=0){
                        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=n;
                        Object.DestroyImmediate(go.GetComponent<BoxCollider>());go.transform.SetParent(root.transform,false);
                        go.transform.localPosition=new Vector3(x,y,z);go.transform.localScale=new Vector3(w,h,d);
                        go.transform.localRotation=Quaternion.Euler(pitch,0,roll);go.GetComponent<MeshRenderer>().sharedMaterial=mat;
                    }
                }finally{Object.DestroyImmediate(root);}
            }
            cfg.departureBoard=prefab;cfg.departureBoardEnabled=true;EditorUtility.SetDirty(cfg);AssetDatabase.SaveAssets();
            ReportSceneCapture.InstallAndBuild();
        }
    }
}
