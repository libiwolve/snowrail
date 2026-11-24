using System.IO;
using UnityEditor;
using UnityEngine;

namespace Snowrail.TrainVisuals.EditorTools
{
    /// <summary>
    /// The CC0 packs ship in bright toy colours (orange wood, saturated blue), while design.md asks for a low-saturation
    /// grey-blue-violet cabin in which the kerosene lamp is the only warm thing. This makes a muted copy of a pack's
    /// colour atlas and material under <see cref="Folder"/> and hands it back; the pack's own files are not changed,
    /// so anything else using the pack keeps its colours. One muted material per pack, made on first use.
    /// Change the three numbers below and run menu ⑯ to repaint the existing copies in place.
    /// </summary>
    public static class TrainPropPalette
    {
        public const string Folder = "Assets/Art/TrainInterior/MutedProps";
        private const string PackRoot = "Assets/ThirdParty/";
        private const float Desaturate = 0.55f;                                   // 0 keeps the pack's colours, 1 is grey
        private const float Darken = 0.80f;                                       // overall brightness kept
        private static readonly Color Cast = new Color(0.92f, 0.94f, 1.00f);       // slight cold cast

        /// <summary>The muted stand-in for a third-party material; anything else comes back unchanged.</summary>
        public static Material Muted(Material source)
        {
            if (source == null) return source;
            string sourcePath = AssetDatabase.GetAssetPath(source);
            if (!sourcePath.StartsWith(PackRoot) || source.mainTexture == null) return source;

            string key = PackKey(sourcePath);
            string materialPath = Folder + "/" + key + "_Muted.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (existing != null) return existing;

            Texture2D texture = WriteTexture(AssetDatabase.GetAssetPath(source.mainTexture), Folder + "/" + key + "_Muted.png");
            if (texture == null) return source;
            var muted = new Material(source) { name = key + "_Muted", mainTexture = texture };
            if (muted.HasProperty("_Smoothness")) muted.SetFloat("_Smoothness", 0f);   // matte, per design.md
            AssetDatabase.CreateAsset(muted, materialPath);
            return muted;
        }

        [MenuItem("Snowrail/列车/⑯ 重新生成道具的低饱和贴图（改了 TrainPropPalette 的数值后跑）", false, 84)]
        public static void Repaint()
        {
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { PackRoot.TrimEnd('/') }))
            {
                string sourcePath = AssetDatabase.GUIDToAssetPath(guid);
                var source = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
                string key = PackKey(sourcePath);
                if (source == null || source.mainTexture == null) continue;
                if (AssetDatabase.LoadAssetAtPath<Material>(Folder + "/" + key + "_Muted.mat") == null) continue;   // not in use
                if (WriteTexture(AssetDatabase.GetAssetPath(source.mainTexture), Folder + "/" + key + "_Muted.png") != null) count++;
            }
            Debug.Log("[列车布置] 重新生成了 " + count + " 张低饱和道具贴图（" + Folder + "）。");
        }

        // Assets/ThirdParty/KayKit/DungeonRemastered/Models/Materials/texture.mat → KayKit_DungeonRemastered
        private static string PackKey(string materialPath)
        {
            string[] parts = materialPath.Substring(PackRoot.Length).Split('/');
            return parts.Length >= 2 ? parts[0] + "_" + parts[1] : Path.GetFileNameWithoutExtension(materialPath);
        }

        private static Texture2D WriteTexture(string sourcePath, string outPath)
        {
            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
            {
                Debug.LogError("[列车布置] 找不到道具贴图：" + sourcePath);
                return null;
            }
            var pixels = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            pixels.LoadImage(File.ReadAllBytes(sourcePath));
            Color[] colours = pixels.GetPixels();
            for (int i = 0; i < colours.Length; i++)
            {
                Color c = colours[i];
                float grey = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                c.r = Mathf.Lerp(c.r, grey, Desaturate) * Darken * Cast.r;
                c.g = Mathf.Lerp(c.g, grey, Desaturate) * Darken * Cast.g;
                c.b = Mathf.Lerp(c.b, grey, Desaturate) * Darken * Cast.b;
                colours[i] = c;
            }
            pixels.SetPixels(colours);
            pixels.Apply();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(outPath, pixels.EncodeToPNG());
            Object.DestroyImmediate(pixels);
            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);

            // Same sampling as the pack's atlas, or the palette cells bleed into each other.
            var from = AssetImporter.GetAtPath(sourcePath) as TextureImporter;
            var to = AssetImporter.GetAtPath(outPath) as TextureImporter;
            if (from != null && to != null)
            {
                to.filterMode = from.filterMode;
                to.wrapMode = from.wrapMode;
                to.mipmapEnabled = from.mipmapEnabled;
                to.textureCompression = from.textureCompression;
                to.maxTextureSize = from.maxTextureSize;
                to.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }
    }
}
