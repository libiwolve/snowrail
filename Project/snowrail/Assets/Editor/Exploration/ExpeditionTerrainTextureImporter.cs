// =============================================================================
//  ExpeditionTerrainTextureImporter.cs —— Terrain 套图资产的导入设置守卫
//  归属：Assets/Editor/Exploration/
//
//  为什么需要它（踩过的坑）：
//    ① Ground_* 要在 CPU 侧 GetPixels32() 烘焙地形 → 必须 Read/Write = true；
//    ② Prop_* 是带 alpha 的 PNG → alphaIsTransparency 默认 0 会在透明边缘出黑边；
//    ③ 地面要平铺 → wrapMode = Repeat；道具要钳制 → Clamp；
//    ④ 纸面上的 2D 图不要 mipmap（缩到 25% 检查时 mip 会让细线发糊）。
//
//  它会在每次导入 Terrain*/*.png 时自动套用；也可以手动跑菜单修一遍已有资产。
// =============================================================================
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Snowrail.EditorTools
{
    public sealed class ExpeditionTerrainTextureImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/Textures/Exploration/";

        private void OnPreprocessTexture()
        {
            if (assetPath == null || !assetPath.StartsWith(Folder)) return;
            string fileName = Path.GetFileName(assetPath);
            // 地形/道具套图（Terrain_D / Terrain …）+ 纸底（要 CPU 采样烘进地形层，必须 Read/Write）
            bool isTerrain = assetPath.IndexOf("/Terrain", System.StringComparison.Ordinal) >= 0;
            bool isPaper = fileName.StartsWith("ParchmentBase", System.StringComparison.Ordinal);
            if (!isTerrain && !isPaper) return;
            Apply((TextureImporter)assetImporter, fileName);
        }

        private static void Apply(TextureImporter importer, string fileName)
        {
            bool isGround = fileName.StartsWith("Ground_");
            bool isPaper = fileName.StartsWith("ParchmentBase", System.StringComparison.Ordinal);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = isGround ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            // 纸底也要 CPU 采样（烘进地形层），否则 SamplePaper 只能退回纯色
            importer.isReadable = isGround || isPaper;
            importer.alphaIsTransparency = !isGround && !isPaper;
            importer.maxTextureSize = isPaper ? 4096 : 2048;
            importer.textureCompression = (isGround || isPaper)
                ? TextureImporterCompression.Uncompressed
                : TextureImporterCompression.CompressedHQ;
        }

        [MenuItem("Tools/Snowrail/探险/修复地形资产导入设置")]
        public static void FixAll()
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { Folder.TrimEnd('/') });
            int fixedCount = 0;

            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string fn = Path.GetFileName(path);
                if (path.IndexOf("/Terrain", System.StringComparison.Ordinal) < 0
                    && !fn.StartsWith("ParchmentBase", System.StringComparison.Ordinal)) continue;
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                bool isGround = Path.GetFileName(path).StartsWith("Ground_");
                bool dirty =
                    importer.isReadable != isGround ||
                    importer.alphaIsTransparency != !isGround ||
                    importer.mipmapEnabled ||
                    importer.wrapMode != (isGround ? TextureWrapMode.Repeat : TextureWrapMode.Clamp);

                if (!dirty) continue;
                Apply(importer, Path.GetFileName(path));
                importer.SaveAndReimport();
                fixedCount++;
            }

            AssetDatabase.Refresh();
            Debug.Log("[地形资产] 已修复 " + fixedCount + " 张贴图的导入设置"
                      + (fixedCount == 0 ? "（本来就正确）" : "。"));
        }
    }
}
