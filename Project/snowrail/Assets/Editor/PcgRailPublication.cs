using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    /// <summary>Calls the authoritative publisher on explicit staged copies; never promotes files or saves scenes.</summary>
    public static class PcgRailPublication
    {
        public static void Run()
        {
            string output=null;
            PcgWorldRecipe candidateWorld=null;
            PcgArchiveMapSource candidateMapSource=null;
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))
                    throw new Exception("Independent batch project required.");
                var args=Environment.GetCommandLineArgs();
                string candidate=Argument(args,"-railPublishCandidate");
                output=Argument(args,"-publicationOutput");
                if(Directory.Exists(output))throw new Exception("Publication output already exists; keep prior evidence.");
                if(!File.Exists(candidate))throw new FileNotFoundException("Candidate input missing.",candidate);
                var presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                if(!presentation||!presentation.world)throw new Exception("Verified local world recipe missing.");
                var world=presentation.world;var map=world.LoadMapData();var rail=world.LoadFinalRail(map);
                world.LoadStations(map,rail);
                var layout=world.settings.layoutSource as PcgJsonLayoutSource;
                if(!layout)throw new Exception("Explicit JSON layout required.");
                string terrainRevision=world.mapSource.Revision;
                string[] mapInputs=Array.Empty<string>();
                if(Array.IndexOf(args,"-publicationMapArchive")>=0)
                {
                    string manifest=Argument(args,"-publicationMapArchive");
                    string root=Path.GetFullPath(Application.streamingAssetsPath)+Path.DirectorySeparatorChar;
                    if(!manifest.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new Exception("Candidate archive must be inside this independent project's StreamingAssets.");
                    var metadata=PcgMapArchive.ReadManifest(manifest);
                    candidateMapSource=ScriptableObject.CreateInstance<PcgArchiveMapSource>();
                    candidateMapSource.manifestFile=manifest.Substring(root.Length).Replace('\\','/');
                    candidateMapSource.expectedRevision=metadata.mapRevision;
                    candidateWorld=UnityEngine.Object.Instantiate(world);candidateWorld.mapSource=candidateMapSource;
                    // Use the real recipe preparation, including layout and settlement information.
                    var candidateMap=candidateWorld.LoadMapData();
                    if(candidateMap.Cols!=map.Cols||candidateMap.Rows!=map.Rows||candidateMap.CellW!=map.CellW||
                        Vector3.Distance(candidateMapSource.RootOffset,rail.RootOffset)>.001f)throw new Exception("Candidate archive changes the frozen coordinate system.");
                    for(int i=0;i<map.Cells.Length;i++)
                        if(map.Cells[i].Index!=candidateMap.Cells[i].Index||map.Cells[i].X!=candidateMap.Cells[i].X||map.Cells[i].Z!=candidateMap.Cells[i].Z||
                            !map.Cells[i].Neighbours.SequenceEqual(candidateMap.Cells[i].Neighbours))throw new Exception("Candidate archive changes the frozen grid: "+i);
                    map=candidateMap;terrainRevision=metadata.mapRevision;
                    mapInputs=new[]{manifest}.Concat(metadata.chunks.Select(c=>Path.Combine(Path.GetDirectoryName(manifest),c.file))).ToArray();
                }
                string curveSource=Path.Combine(Application.streamingAssetsPath,world.curveFile);
                string stationSource=Path.Combine(Application.streamingAssetsPath,world.stationFile);
                string railSource=Path.Combine(Application.streamingAssetsPath,layout.railwayFile);
                var sources=new[]{curveSource,stationSource,railSource,candidate,PcgLandmarkScene.ScenePath}.Concat(mapInputs).ToArray();
                var hashes=sources.Select(PcgEngineeringStreamWriter.Hash).ToArray();
                Directory.CreateDirectory(output);
                string stagedCurve=Path.Combine(output,Path.GetFileName(curveSource));
                string stagedStations=Path.Combine(output,Path.GetFileName(stationSource));
                string stagedRail=Path.Combine(output,Path.GetFileName(railSource));
                File.Copy(curveSource,stagedCurve);File.Copy(stationSource,stagedStations);File.Copy(candidate,stagedRail);
                var staged=new[]{stagedCurve,stagedStations,stagedRail};
                var before=staged.Select(PcgEngineeringStreamWriter.Hash).ToArray();
                bool ok=RailCurvePublisher.Publish(map,new RailCurvePublishInput{
                    inputPath=stagedCurve,outputPath=stagedCurve,mapName=rail.File.map,rootOffset=rail.RootOffset,
                    terrainRevision=terrainRevision,algorithm=rail.File.algorithm,
                    stationsPath=stagedStations,railPath=stagedRail},out var published,out string message);
                for(int i=0;i<sources.Length;i++)
                    if(PcgEngineeringStreamWriter.Hash(sources[i])!=hashes[i])throw new Exception("Source changed during staging: "+sources[i]);
                File.WriteAllText(Path.Combine(output,"publisher.txt"),message);
                if(!ok)
                {
                    for(int i=0;i<staged.Length;i++)
                        if(PcgEngineeringStreamWriter.Hash(staged[i])!=before[i])throw new Exception("Rejected publication changed staged inputs.");
                    File.WriteAllText(Path.Combine(output,"verified.txt"),"REJECTED: publisher refused candidate; staged inputs and authoritative sources unchanged.\n"+message);
                    EditorApplication.Exit(2);return;
                }
                string rejection=RailCurveContract.Verify(published,map,rail.RootOffset);
                if(rejection!=null||published.pHash!=rail.File.pHash||published.curves.Length!=rail.Curves.Length)
                    throw new Exception("Published curve verification failed: "+rejection);
                for(int i=0;i<rail.Curves.Length;i++)
                    if(published.curves[i].pathId!=rail.Curves[i].pathId||!published.curves[i].p.SequenceEqual(rail.Curves[i].p))
                        throw new Exception("Publisher changed frozen points or path identity.");
                var declaration=JsonUtility.FromJson<PcgBridgeInput.FileData>(File.ReadAllText(stagedRail));
                if(declaration.publish==null||declaration.crossings==null||declaration.publish.pHash!=published.pHash||
                    declaration.publish.mapRevision!=terrainRevision||declaration.publish.curveFile!=world.curveFile||
                    declaration.publish.crossings!=declaration.crossings.Length)throw new Exception("Published crossing identity mismatch.");
                var consumed=RailCurveSource.Load(map,stagedCurve);
                if(!consumed.IsValid)throw new Exception("Published curve consumer rejected output: "+consumed.Reject);
                PcgStationTable.Load(stagedStations,map,consumed,terrainRevision);
                bool rejectedOldStations=false;
                if(terrainRevision!=world.mapSource.Revision)
                {
                    try{PcgStationTable.Load(stationSource,map,consumed,terrainRevision);}
                    catch(InvalidDataException){rejectedOldStations=true;}
                    if(!rejectedOldStations)throw new Exception("Old station revision was accepted against the candidate map.");
                }
                File.WriteAllLines(Path.Combine(output,"sha256.txt"),staged.Select(p=>Path.GetFileName(p)+" "+PcgEngineeringStreamWriter.Hash(p)));
                File.WriteAllText(Path.Combine(output,"verified.txt"),"PASS: authoritative Publisher called on staged copies; frozen points/path IDs unchanged; published curve verifies against prepared world; crossing identity matches; actual curve/station consumers accept published outputs. Source files, archive chunks and daily scene unchanged. Staged publication only: engineering geometry and promotion remain separate checks.\n"+
                    "TerrainRevision="+terrainRevision+"\nCandidateArchive="+(mapInputs.Length>0?mapInputs[0]:"none")+"\nOldStationRevisionRejected="+rejectedOldStations+"\n");
                EditorApplication.Exit(0);
            }
            catch(Exception error)
            {
                Debug.LogException(error);
                // Do not overwrite evidence in a pre-existing output directory.
                EditorApplication.Exit(1);
            }
            finally
            {
                if(candidateWorld)UnityEngine.Object.DestroyImmediate(candidateWorld);
                if(candidateMapSource)UnityEngine.Object.DestroyImmediate(candidateMapSource);
            }
        }
        static string Argument(string[] args,string key)
        {
            int index=Array.IndexOf(args,key);
            if(index<0||index+1>=args.Length)throw new Exception("Explicit "+key+" required.");
            return Path.GetFullPath(args[index+1]);
        }
    }
}
