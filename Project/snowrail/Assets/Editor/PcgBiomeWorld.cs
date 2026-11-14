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
    // Reuse the saved terrain geometry and ecological positions; only changed colour payloads are written.
    public static class PcgBiomeWorld
    {
        public const string Folder="Assets/LocalSandboxCache/BiomeWorld";
        public const string ScenePath=Folder+"/BiomeJourney.unity";
        const string PaletteFolder="Assets/LocalSandboxCache/BiomePaletteReview";
        const string Relative="P1BiomeWorld/";
        [Serializable] sealed class Part {public string original,relative,overview;public long bytes;}
        [Serializable] sealed class Report {public int terrain,forest,reused,trees,coloured;public long rgbBytes,depthBytes;public string sourceSha;}
        public static void Build()
        {
            string output=Environment.GetEnvironmentVariable("P1_BIOME_WORLD");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent evidence required");
                if(File.Exists(ScenePath))throw new Exception("Saved scene exists: reopen instead of rebuilding");
                var scene=EditorSceneManager.OpenScene(PcgAngleForestDrive.ScenePath);
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PaletteFolder+"/BiomePresentation.asset");
                var forest=p.vegetation;
                var mat=AssetDatabase.LoadAssetAtPath<Material>(PaletteFolder+"/ForestAngles.mat");
                // Repair the preview recipe's unsaved late binding; use the already baked atlas.
                p.groundForestOverviewMaterial=mat;forest.overviewMaterial=mat;
                EditorUtility.SetDirty(p);EditorUtility.SetDirty(forest);AssetDatabase.SaveAssets();
                PcgForestMaterialContract.Validate(forest,mat,true);
                // Prove an old 168-layer atlas cannot silently consume coloured trees.
                bool rejected=false;
                try{PcgForestMaterialContract.Validate(forest,AssetDatabase.LoadAssetAtPath<Material>(PcgForestViewAtlas.MaterialPath),true);}
                catch(InvalidOperationException){rejected=true;}
                if(!rejected)throw new Exception("Old atlas was accepted for a coloured palette");
                var report=new Report{sourceSha=PcgGenerationFingerprint.HashFile(PcgAngleForestDrive.ScenePath),
                    rgbBytes=PcgForestMaterialContract.TextureBytes((Texture2DArray)mat.GetTexture("_Views"),4),
                    depthBytes=PcgForestMaterialContract.TextureBytes((Texture2DArray)mat.GetTexture("_Depths"),1)};
                var map=p.world.LoadMapData();p.world.LoadFinalRail(map);
                var sp=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>(PcgNaturalWaterWorld.Folder+"/NaturalWaterSurface.asset");
                var surface=new MapProtectedSurface(map,sp);
                Directory.CreateDirectory(Folder);Directory.CreateDirectory(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",Relative));AssetDatabase.Refresh();
                var inputs=PcgGenerationFingerprint.FromFiles(AssetDatabase.GetDependencies(new[]{PaletteFolder+"/BiomePresentation.asset",PcgAngleForestDrive.ScenePath},true)
                    .Where(File.Exists).Concat(new[]{"Assets/Editor/PcgBiomeWorld.cs","Assets/Editor/PcgForestMaterialContract.cs"}));
                string inputPath=Folder+"/inputs.json";
                if(File.Exists(inputPath))PcgGenerationFingerprint.RequireSame(PcgGenerationFingerprint.Read(inputPath),inputs);else PcgGenerationFingerprint.SaveNew(inputPath,inputs);
                var chunks=Object.FindObjectsOfType<MapStreamChunk>(true).OrderBy(c=>c.relativeFile).ToArray();
                int cols=Mathf.CeilToInt(map.Cols/(float)p.chunkCells),done=0;
                foreach(var c in chunks)
                {
                    string name=Path.GetFileNameWithoutExtension(c.relativeFile);
                    bool isForest=name.StartsWith("Forest",StringComparison.Ordinal),isTerrain=name.StartsWith("Terrain",StringComparison.Ordinal);
                    if(!isForest&&!isTerrain){report.reused++;continue;}
                    string receipt=Folder+"/"+name+".json",hashes=Folder+"/"+name+"-files.json";
                    Part part;
                    if(File.Exists(receipt))
                    {
                        PcgGenerationFingerprint.VerifyFiles(PcgGenerationFingerprint.Read(hashes));
                        part=JsonUtility.FromJson<Part>(File.ReadAllText(receipt));
                    }
                    else
                    {
                        string sourcePath=Path.Combine(Application.streamingAssetsPath,"WildernessChunks",c.relativeFile);
                        var data=MapMeshFile.Read(sourcePath);Mesh near=null,far=null;
                        var oldFar=c.overview.GetComponent<MeshFilter>().sharedMesh;
                        if(isTerrain)
                        {
                            near=MeshOf(data,name);far=Object.Instantiate(oldFar);far.name=name+"Overview";
                            Recolour(near);Recolour(far);
                        }
                        else
                        {
                            int id=int.Parse(name.Substring(6)),x=id%cols*p.chunkCells,z=id/cols*p.chunkCells;
                            var trees=PcgForestScatter.Filter(map,PcgForestScatter.Candidates(map,p.world.settings.biome,forest,x,z,p.chunkCells,p.chunkCells),forest);
                            trees=PcgForestScatter.Ground(map,trees,forest,surface);
                            report.trees+=trees.Count;report.coloured+=trees.Count(t=>t.palette>0);
                            if(trees.Any(t=>t.palette>0))
                            {
                                near=PcgWorldForest.Detail(trees,forest,name);
                                if(!data.vertices.SequenceEqual(near.vertices)||!data.triangles.SequenceEqual(near.triangles)||!data.normals.SequenceEqual(near.normals)||!data.uv.SequenceEqual(near.uv))throw new Exception("Palette changed existing forest geometry: "+name);
                                far=PcgWorldForest.Overview(trees,name+"Overview",surface);
                                if(!oldFar.vertices.SequenceEqual(far.vertices)||!oldFar.triangles.SequenceEqual(far.triangles)||!oldFar.uv.SequenceEqual(far.uv))throw new Exception("Palette changed forest proxy: "+name);
                            }
                        }
                        bool changed=near && (!data.colors.SequenceEqual(near.colors32)||!oldFar.colors32.SequenceEqual(far.colors32));
                        part=new Part{original=c.relativeFile,relative=c.relativeFile,bytes=c.meshBytes,overview=AssetDatabase.GetAssetPath(oldFar)};
                        if(changed)
                        {
                            part.relative=Relative+name+".bytes";part.overview=Folder+"/"+name+"Overview.asset";
                            part.bytes=MapMeshWriter.Write(near,Path.Combine(Application.streamingAssetsPath,"WildernessChunks",part.relative));
                            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(part.overview);
                            if(existing){EditorUtility.CopySerialized(far,existing);Object.DestroyImmediate(far);}else AssetDatabase.CreateAsset(far,part.overview);
                            far=null;
                        }
                        if(near)Object.DestroyImmediate(near);if(far)Object.DestroyImmediate(far);
                        AssetDatabase.SaveAssets();File.WriteAllText(receipt,JsonUtility.ToJson(part,true));
                        PcgGenerationFingerprint.SaveNew(hashes,PcgGenerationFingerprint.FromFiles(new[]{receipt,sourcePath,Path.Combine(Application.streamingAssetsPath,"WildernessChunks",part.relative),part.overview,part.overview+".meta"}.Distinct()));
                    }
                    if(part.original!=c.relativeFile)throw new Exception("Source chunk changed");
                    if(part.relative!=part.original){if(isForest)report.forest++;else report.terrain++;}else report.reused++;
                    if(part.bytes!=c.meshBytes)throw new Exception("Colour-only update changed near mesh budget");
                    c.relativeFile=part.relative;c.overview.GetComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(part.overview);
                    if(isForest)c.overview.sharedMaterial=mat;
                    done++;if(done%40==0){Debug.Log("Biome colour blocks "+done+"/1260");File.WriteAllText(Path.Combine(output,"progress.txt"),done+"/1260");}
                }
                var recipe=Object.Instantiate(p);recipe.name="BiomeWorldPresentation";recipe.sharedSurface=sp;AssetDatabase.CreateAsset(recipe,Folder+"/BiomeWorldPresentation.asset");
                AssetDatabase.SaveAssets();
                if(report.sourceSha!=PcgGenerationFingerprint.HashFile(PcgAngleForestDrive.ScenePath))throw new Exception("Original scene changed");
                if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException("Cannot save world");
                EditorSceneManager.OpenScene(ScenePath);
                var saved=Object.FindObjectsOfType<MapStreamChunk>(true);
                if(saved.Length!=1352||saved.Count(c=>c.overview.sharedMaterial==mat)!=424)throw new Exception("Saved world incomplete");
                File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(report,true));
                File.WriteAllText(Path.Combine(output,"completed.txt"),"Saved and reopened "+ScenePath+"; 1352 chunk references, all 424 forest materials bound; same geometry, same near mesh budgets. Old atlas correctly rejected. Runtime acceptance remains separate.");
                EditorApplication.Exit(0);
                void Recolour(Mesh mesh){var vertices=mesh.vertices;var colors=new Color32[vertices.Length];for(int i=0;i<vertices.Length;i++){var v=vertices[i];colors[i]=PcgWorldTerrainGeometry.Tint(map,p,PcgWorldTerrainGeometry.SampleCell(map,v.x,v.z));}mesh.colors32=colors;}
            }
            catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static Mesh MeshOf(MapMeshFile data,string name){var m=new Mesh{name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};m.vertices=data.vertices;m.normals=data.normals;m.uv=data.uv;m.colors32=data.colors;m.triangles=data.triangles;m.RecalculateBounds();return m;}
    }
}
