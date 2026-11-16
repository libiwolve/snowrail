using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class SanctuaryAssets
    {
        public const string Folder=RegionAtlasScene.Art+"/Sanctuary";
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var config=AssetDatabase.LoadAssetAtPath<AtlasSanctuaryProfile>(Folder+"/Settings.asset");
            if(!config){
                config=ScriptableObject.CreateInstance<AtlasSanctuaryProfile>();
                var farm=ScriptableObject.CreateInstance<CompactSiteProfile>();farm.identity="桃花源粮谷";farm.radius=10;
                const string crops="Assets/Art/WinterFoodSanctuaryV01/Modules/";
                farm.modules=new[]{
                    Module(crops+"小麦暖棚.prefab",new Vector3(-4.4f,0,-3),3.8f),Module(crops+"土豆暖棚.prefab",new Vector3(-.1f,0,-3),3.8f),
                    Module(crops+"土豆暖棚.prefab",new Vector3(-4.4f,0,3),3.8f),Module(crops+"小麦暖棚.prefab",new Vector3(-.1f,0,3),3.8f),
                    Module("Assets/Art/WinterFarmStoresIdentity/麦粮装袋仓.prefab",new Vector3(5.1f,0,3),3.5f),
                    Module("Assets/Art/TerraceTown9445/Modules/dwelling2.prefab",new Vector3(5.1f,0,-3),3.3f)
                };
                AssetDatabase.CreateAsset(farm,Folder+"/Farm.asset");config.farm=farm;
                config.soil=AssetDatabase.LoadAssetAtPath<Material>(crops+"暖土.mat");
                var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.SetColor("_BaseColor",new Color(.57f,.59f,.56f));
                AssetDatabase.CreateAsset(mat,Folder+"/OldPath.mat");config.path=mat;
                AssetDatabase.CreateAsset(config,Folder+"/Settings.asset");
            }
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);p.sanctuary=config;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            SanctuarySceneCapture.Build();
        }
        static CompactSiteModule Module(string path,Vector3 location,float width){
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!prefab)throw new InvalidOperationException("缺少粮谷模型："+path);
            var rs=prefab.GetComponentsInChildren<Renderer>();var bounds=rs[0].bounds;foreach(var r in rs.Skip(1))bounds.Encapsulate(r.bounds);
            float scale=width/Mathf.Max(bounds.size.x,bounds.size.z);
            return new CompactSiteModule{prefab=prefab,scale=scale,offset=location-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)*scale};
        }
    }
}
