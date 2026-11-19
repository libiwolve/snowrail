using System;
using System.Collections.Generic;
using System.IO;
using Snowrail.Exploration;
using UnityEditor;
using UnityEngine;

namespace Snowrail.EditorTools
{
    public static class ExpeditionEnvironmentArtBuilder
    {
        public const string AssetPath="Assets/Resources/Expedition/EnvironmentArt.asset";
        public const string TextureFolder="Assets/Textures/Exploration/Environment_SeedreamV1";
        [Serializable] sealed class Brief { public string asset,biome,label,habitat; public float height; }
        [MenuItem("Snowrail/探险/环境地物/导入豆包地物素材")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            string root=Path.GetFullPath(Path.Combine(Application.dataPath,"../../.."));
            string manifest=Path.Combine(root,"Art/Generated/ExpeditionEnvironment/Seedream-v1/prompts.jsonl");
            var art=AssetDatabase.LoadAssetAtPath<ExpeditionEnvironmentArt>(AssetPath);
            bool fresh=!art;
            if(fresh) art=ScriptableObject.CreateInstance<ExpeditionEnvironmentArt>();
            var previous=new Dictionary<string,ExpeditionEnvironmentArt.Entry>();
            foreach(var entry in art.entries) if(entry!=null) previous[entry.id]=entry;
            var entries=new List<ExpeditionEnvironmentArt.Entry>();
            foreach(string line in File.ReadAllLines(manifest))
            {
                if(string.IsNullOrWhiteSpace(line))continue;
                var brief=JsonUtility.FromJson<Brief>(line);
                string path=TextureFolder+"/"+brief.asset+".png";
                var importer=AssetImporter.GetAtPath(path) as TextureImporter;
                if(!importer)throw new InvalidOperationException("缺少已生成地物："+path);
                importer.textureType=TextureImporterType.Sprite;
                importer.spriteImportMode=SpriteImportMode.Single;
                importer.alphaSource=TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency=true;importer.mipmapEnabled=true;importer.anisoLevel=2;
                importer.isReadable=false;importer.wrapMode=TextureWrapMode.Clamp;
                importer.filterMode=FilterMode.Bilinear;importer.maxTextureSize=1024;
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);
                settings.spriteAlignment=(int)SpriteAlignment.BottomCenter;
                importer.SetTextureSettings(settings);importer.SaveAndReimport();
                bool reserve=brief.habitat=="reserve";
                var biome=reserve?ExpeditionBiome.Unknown:(ExpeditionBiome)Enum.Parse(typeof(ExpeditionBiome),brief.biome);
                var habitat=reserve?ExpeditionEnvironmentHabitat.Reserve:brief.habitat=="shore"?ExpeditionEnvironmentHabitat.Shore:
                    brief.habitat=="glacier-water"?ExpeditionEnvironmentHabitat.GlacierWater:ExpeditionEnvironmentHabitat.Dry;
                if(!previous.TryGetValue(brief.asset,out var entry))
                {
                    float density=ExpeditionBiomeCatalog.IsForest(biome)?.30f:
                        biome==ExpeditionBiome.Snow?.065f:biome==ExpeditionBiome.Glacier?.09f:
                        biome==ExpeditionBiome.WindRidge?.09f:biome==ExpeditionBiome.Water?.08f:.15f;
                    entry=new ExpeditionEnvironmentArt.Entry { id=brief.asset,displayName=brief.label,biome=biome,
                        habitat=habitat,height=brief.height,weight=brief.asset.Contains("_Tree_")?3:1,
                        density=density,enabled=!reserve };
                }
                entry.texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                entries.Add(entry);
            }
            art.entries=entries.ToArray();art.Rules();
            if(fresh)AssetDatabase.CreateAsset(art,AssetPath);
            EditorUtility.SetDirty(art);AssetDatabase.SaveAssets();
            Debug.Log("[环境地物] "+entries.Count+" 件实际素材已连接；保留现有尺寸/权重调节。");
        }
    }
}
