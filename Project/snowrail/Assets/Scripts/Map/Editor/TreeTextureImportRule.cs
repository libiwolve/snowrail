// =============================================================================
//  TreeTextureImportRule.cs —— 装饰树贴图的导入规则
//
//  为什么需要它：树是「alpha 裁掉的十字面片」，默认导入会开 DXT5 压缩 + 生成 mipmap，
//  细描边在压缩后会出现锯齿和脏边，远看一片麻。这里把这几张贴图钉成：
//    不带压缩、不生成 mipmap、alpha 当透明通道（alphaIsTransparency）、sRGB。
//
//  只管 Assets/Art/Decor/Trees/ 下的图，别的贴图一律不碰。
// =============================================================================
using UnityEditor;
using UnityEngine;

public class TreeTextureImportRule : AssetPostprocessor
{
    private const string Folder = "Assets/Art/Decor/Trees/";

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Folder)) return;

        TextureImporter importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Default;
        importer.alphaIsTransparency = true;
        importer.sRGBTexture = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 1024;
    }
}
