using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    public static class PcgBiomeWorldReview
    {
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_BANK_DRIVE");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent review required");
                EditorSceneManager.OpenScene(PcgBiomeWorld.ScenePath);
                var recipe=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgBiomeWorld.Folder+"/BiomeWorldPresentation.asset");
                PcgForestMaterialContract.Validate(recipe.vegetation,recipe.groundForestOverviewMaterial,true);
                foreach(string receipt in Directory.GetFiles(PcgBiomeWorld.Folder,"*-files.json"))PcgGenerationFingerprint.VerifyFiles(PcgGenerationFingerprint.Read(receipt));
                int unchangedVertices=0,changedFoliage=0;
                foreach(var entry in recipe.vegetation.palette.entries)
                for(int v=0;v<3;v++)
                {
                    var original=recipe.vegetation.variants[v];var coloured=entry.models[v];
                    if(!original.vertices.SequenceEqual(coloured.vertices)||!original.triangles.SequenceEqual(coloured.triangles))throw new Exception("Palette changed model geometry");
                    var a=original.colors;var b=coloured.colors;
                    for(int i=0;i<a.Length;i++)
                    {
                        bool green=a[i].g>a[i].r*1.2f&&a[i].g>a[i].b*1.04f;
                        if(!green){if(a[i]!=b[i])throw new Exception("Snow/bark colour changed");unchangedVertices++;}
                        else if(a[i]!=b[i])changedFoliage++;
                    }
                }
                var chunks=Object.FindObjectsOfType<MapStreamChunk>(true);
                if(chunks.Length!=1352||chunks.Count(c=>c.overview.sharedMaterial==recipe.groundForestOverviewMaterial)!=424)throw new Exception("Saved world references differ");
                File.WriteAllText(Path.Combine(output,"reopened.txt"),$"Fresh Editor reopened all 1352 chunks; saved recipe/material accepted, every block receipt rechecked. Model vertices/triangles identical; {unchangedVertices} non-green snow/bark vertex colours unchanged, {changedFoliage} foliage vertices recoloured. Actual dual-camera Play follows.");
                EditorApplication.EnterPlaymode();
            }
            catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"entry-failed.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
