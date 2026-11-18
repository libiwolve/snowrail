using System;
using System.IO;
using Snowrail.Exploration;
using UnityEditor;
using UnityEngine;

namespace Snowrail.EditorTools
{
    public static class ExpeditionSurfaceArtBuilder
    {
        public const string Path="Assets/Resources/Expedition/SurfaceArt.asset";
        public static readonly string[] Names={"Snow","PineForest","LarchForest","BirchForest","BroadleafForest","GravelSlope","WindRidge","Glacier","PeatBog","Tundra","Geothermal","Water","Settlement"};
        [MenuItem("Snowrail/探险/重建多地形地表素材表")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            var art=AssetDatabase.LoadAssetAtPath<ExpeditionSurfaceArt>(Path);
            bool fresh=art==null;
            if(fresh)art=ScriptableObject.CreateInstance<ExpeditionSurfaceArt>();
            var layers=new ExpeditionSurfaceArt.Layer[13];
            for(int i=0;i<13;i++)
            {
                ExpeditionSurfaceArt.Layer old=null;
                foreach(var existing in art.layers)if(existing!=null&&(int)existing.biome==i)old=existing;
                // Rebuild imports the currently selected art rather than resetting a newer set.
                string path=old!=null&&old.texture!=null?AssetDatabase.GetAssetPath(old.texture)
                    :"Assets/Textures/Exploration/Terrain_Context/Ground_"+Names[i]+".png";
                var importer=AssetImporter.GetAtPath(path) as TextureImporter;
                if(importer==null)throw new InvalidOperationException("缺少贴图："+path);
                importer.textureType=TextureImporterType.Default;importer.isReadable=true;
                importer.mipmapEnabled=false;importer.wrapMode=TextureWrapMode.Repeat;
                importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.maxTextureSize=512;importer.sRGBTexture=true;importer.SaveAndReimport();
                layers[i]=old??new ExpeditionSurfaceArt.Layer{biome=(ExpeditionBiome)i};
                layers[i].texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            art.layers=layers;
            if(fresh){Directory.CreateDirectory("Assets/Resources/Expedition");AssetDatabase.CreateAsset(art,Path);}
            art.RequireLayers();EditorUtility.SetDirty(art);AssetDatabase.SaveAssets();
            Debug.Log("[多地形] 13/13 地表素材已绑定："+Path);
        }
    }
}
