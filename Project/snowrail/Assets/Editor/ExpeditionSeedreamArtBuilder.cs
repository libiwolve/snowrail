using System;
using Snowrail.Exploration;
using UnityEditor;
using UnityEngine;

namespace Snowrail.EditorTools
{
    /// <summary>Import an actual complete AI texture set, retaining a selectable v1 backup.</summary>
    public static class ExpeditionSeedreamArtBuilder
    {
        public const string VariantPath="Assets/Resources/Expedition/SurfaceArt-SeedreamV2.asset";
        public const string BackupPath="Assets/Resources/Expedition/SurfaceArt-ProceduralV1.asset";
        public const string TextureFolder="Assets/Textures/Exploration/Terrain_SeedreamV2";
        static readonly float[] Opacity={.80f,.56f,.64f,.64f,.62f,.62f,.78f,.80f,.48f,.65f,.65f,.65f,.65f};

        public static ExpeditionSurfaceArt BuildVariant()
        {
            AssetDatabase.Refresh();
            var baseline=AssetDatabase.LoadAssetAtPath<ExpeditionSurfaceArt>(ExpeditionSurfaceArtBuilder.Path);
            if(!baseline)throw new InvalidOperationException("缺少现有地表素材表。");
            var art=AssetDatabase.LoadAssetAtPath<ExpeditionSurfaceArt>(VariantPath);
            bool fresh=!art;
            if(fresh){art=UnityEngine.Object.Instantiate(baseline);art.varyTileDetails=true;}
            var previous=art.RequireLayers();
            var layers=new ExpeditionSurfaceArt.Layer[13];
            for(int i=0;i<layers.Length;i++)
            {
                string path=TextureFolder+"/Ground_"+ExpeditionSurfaceArtBuilder.Names[i]+".png";
                var importer=AssetImporter.GetAtPath(path) as TextureImporter;
                if(!importer)throw new InvalidOperationException("缺少实际 Seedream 贴图："+path);
                importer.textureType=TextureImporterType.Default;importer.isReadable=true;
                importer.mipmapEnabled=false;importer.wrapMode=TextureWrapMode.Repeat;
                importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.maxTextureSize=512;importer.sRGBTexture=true;importer.SaveAndReimport();
                layers[i]=new ExpeditionSurfaceArt.Layer {
                    biome=(ExpeditionBiome)i,texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path),
                    tileSize=fresh?(i==7?6.4f:4.0f):previous[i].tileSize,
                    opacity=fresh?Opacity[i]:previous[i].opacity,tint=previous[i].tint
                };
            }
            art.layers=layers;art.name="SurfaceArt-SeedreamV2";
            art.RequireLayers();
            if(fresh)AssetDatabase.CreateAsset(art,VariantPath);
            EditorUtility.SetDirty(art);AssetDatabase.SaveAssets();
            return art;
        }

        [MenuItem("Snowrail/探险/地表美术/应用 Seedream 第二版")]
        public static void Apply()
        {
            var art=BuildVariant();
            if(!AssetDatabase.LoadAssetAtPath<ExpeditionSurfaceArt>(BackupPath))
            {
                if(!AssetDatabase.CopyAsset(ExpeditionSurfaceArtBuilder.Path,BackupPath))
                    throw new InvalidOperationException("保存原地表素材表失败，停止替换。");
            }
            CopyIntoDefault(art);
            Debug.Log("[Seedream 地表] 十三类已作为默认地表启用；旧素材表保留。");
        }

        [MenuItem("Snowrail/探险/地表美术/还原程序材质第一版")]
        public static void Restore()
        {
            var art=AssetDatabase.LoadAssetAtPath<ExpeditionSurfaceArt>(BackupPath);
            if(!art)throw new InvalidOperationException("没有第一版素材表备份。");
            CopyIntoDefault(art);
        }

        static void CopyIntoDefault(ExpeditionSurfaceArt source)
        {
            source.RequireLayers();
            var target=AssetDatabase.LoadAssetAtPath<ExpeditionSurfaceArt>(ExpeditionSurfaceArtBuilder.Path);
            if(!target)throw new InvalidOperationException("缺少默认素材表。");
            EditorUtility.CopySerialized(source,target);target.name="SurfaceArt";
            EditorUtility.SetDirty(target);AssetDatabase.SaveAssets();
        }
    }
}
