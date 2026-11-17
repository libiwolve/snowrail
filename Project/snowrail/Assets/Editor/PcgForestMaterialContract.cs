using System;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgForestMaterialContract
    {
        public const string AngleShader = "Snowrail/Journey Forest Angle Atlas";
        public static void Validate(PcgForestProfile forest, Material material, bool grounded)
        {
            if (!material || !material.shader) throw new InvalidOperationException("森林远景材质缺失。");
            bool coloured = forest.palette && forest.palette.entries.Length > 0;
            bool shaped=forest.palette&&forest.palette.useBiomeShapes;
            bool varied=forest.colorVariation!=Vector2.zero;
            if (material.shader.name != AngleShader)
            {
                if (coloured||varied) throw new InvalidOperationException("群落配色与每树色差需要配套森林角度图集。");
                if (grounded && material.shader.name != "Snowrail/Journey Forest Ground Proxy")
                    throw new InvalidOperationException("贴地植被需要配套远景材质。");
                return;
            }
            var rgb = material.GetTexture("_Views") as Texture2DArray;
            var depth = material.GetTexture("_Depths") as Texture2DArray;
            bool relight=material.GetFloat("_Relight")>.5f;
            var normals=material.GetTexture("_Normals") as Texture2DArray;
            int palettes = coloured ? forest.palette.entries.Length + 1 : 1;
            if(relight!=forest.relightOverview || (relight&&(!normals||normals.depth!=168*palettes||normals.width!=96||normals.height!=96||normals.format!=TextureFormat.RGBA32||normals.mipmapCount!=7)))
                throw new InvalidOperationException("森林远景光照配置与法线图集不匹配，请从同一配方重烘。");
            if (!rgb || !depth || rgb.depth != 168 * palettes || depth.depth != 168*(shaped?palettes:1) ||
                (material.GetFloat("_PaletteDepths")>.5f)!=shaped || (material.GetFloat("_TreeTintEnabled")>.5f)!=varied ||
                rgb.width != 96 || rgb.height != 96 || depth.width != 96 || depth.height != 96 ||
                rgb.format != TextureFormat.RGBA32 || depth.format != TextureFormat.R8 ||
                rgb.mipmapCount != 7 || depth.mipmapCount != 7 || ShaderUtil.ShaderHasError(material.shader))
                throw new InvalidOperationException("森林角度图集不完整或与配色数量不匹配，请使用同配方烘焙的材质。");
            for (int p = 1; p < palettes; p++)
                for (int v = 0; v < 3; v++) forest.palette.Model(p, v, forest.variants);
        }

        public static long TextureBytes(Texture2DArray texture, int bytesPerPixel)
        {
            long pixels = 0;
            for (int mip = 0; mip < texture.mipmapCount; mip++)
                pixels += Math.Max(1, texture.width >> mip) * Math.Max(1, texture.height >> mip);
            return pixels * texture.depth * bytesPerPixel;
        }
    }
}
