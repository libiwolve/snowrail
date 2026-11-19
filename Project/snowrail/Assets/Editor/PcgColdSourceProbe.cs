using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgColdSourceProbe
    {
        // Unity's unused-asset pass scans static references, but not a generator's execution stack.
        static PcgWorldPresentation retained;
        public static void Run(){
            string output=Environment.GetEnvironmentVariable("P1_COLD_SOURCE_PROBE");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent source probe required");
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWinterSourceLibrary.ProfilePath);
                var map=p.world.LoadMapData();p.world.LoadFinalRail(map);
                var surface=new MapProtectedSurface(map,p.sharedSurface);
                var before=PcgProtectedTerrainOverview.Build(surface,p.sharedSurface,0,0,32,map.MinHeight-2,"Before scene refresh",out _);
                int beforeVertices=before.vertexCount;Object.DestroyImmediate(before);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                string temp="Assets/LocalColdSourceProbe";
                if(Directory.Exists(temp))throw new Exception("Preserve existing probe");
                Directory.CreateDirectory(temp);AssetDatabase.Refresh();
                bool recipeAlive=p,profileAlive=p&&p.sharedSurface;
                string failure="none";
                try{
                    var unpinned=PcgProtectedTerrainOverview.Build(surface,p.sharedSurface,0,0,32,map.MinHeight-2,"After scene refresh",out _);
                    Object.DestroyImmediate(unpinned);
                }catch(Exception e){failure=e.GetType().Name+": "+e.Message;}
                File.WriteAllText(Path.Combine(output,"unpinned.txt"),$"Before refresh vertices={beforeVertices}; recipeAlive={recipeAlive}; profileAlive={profileAlive}; after refresh outcome={failure}");
                retained=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWinterSourceLibrary.ProfilePath);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                AssetDatabase.Refresh();
                var reloaded=PcgProtectedTerrainOverview.Build(surface,retained.sharedSurface,0,0,32,map.MinHeight-2,"Retained source",out _);
                if(reloaded.vertexCount!=beforeVertices)throw new Exception("Retaining source changed geometry");
                File.WriteAllText(Path.Combine(output,"retained.txt"),$"Retained recipe alive={!!retained}; profile alive={!!retained.sharedSurface}; vertices={reloaded.vertexCount}; same first-chunk geometry count before and after refresh.");
                Object.DestroyImmediate(reloaded);retained=null;
                EditorApplication.Exit(0);
            }catch(Exception e){retained=null;Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
