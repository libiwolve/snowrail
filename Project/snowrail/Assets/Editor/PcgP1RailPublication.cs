using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    /// <summary>Publishes the explicit P1 snapshot through the shared train publisher, then verifies actual world consumers.</summary>
    public static class PcgP1RailPublication
    {
        const string Folder = "Library/P1RailPublication";
        public static void Run()
        {
            Directory.CreateDirectory(Folder);
            try
            {
                if (!Application.isBatchMode || !Environment.GetCommandLineArgs().Contains("-publishP1Snapshot"))
                    throw new InvalidOperationException("Use -publishP1Snapshot in the independent validation project with copied inputs.");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var world = AssetDatabase.LoadAssetAtPath<PcgWorldRecipe>(PcgP1WorldAssets.Folder + "/P1World.asset");
                if (!world || !world.mapSource || world.curveFile != "long_rail_curve_p1.json" || world.stationFile != "long_stations_p1.json")
                    throw new InvalidOperationException("Expected explicit P1 recipe and filenames; never publish default current-map files.");
                string curvePath = Path.Combine(Application.streamingAssetsPath, world.curveFile);
                string stationsPath = Path.Combine(Application.streamingAssetsPath, world.stationFile);
                byte[] before = File.ReadAllBytes(curvePath), stationsBefore = File.ReadAllBytes(stationsPath);
                var source = JsonUtility.FromJson<RailCurveFile>(Encoding.UTF8.GetString(before));
                var args = Environment.GetCommandLineArgs(); int approval = Array.IndexOf(args,"-approvedCurve");
                if (approval < 0 || approval+1 >= args.Length) throw new InvalidOperationException("Supply -approvedCurve with the independently audited geometry snapshot.");
                var approved = JsonUtility.FromJson<RailCurveFile>(File.ReadAllText(args[approval+1]));
                if (approved == null || approved.curves == null || source.curves == null || approved.curves.Length != source.curves.Length ||
                    approved.curves.Where((curve,i) => curve.pathId != source.curves[i].pathId || !curve.p.SequenceEqual(source.curves[i].p)).Any())
                    throw new InvalidOperationException("Current point arrays differ from the independently audited geometry; re-audit before publication, never silently regress to an older route.");
                if (source.cols != 1200 || source.rows != 700 || source.map != "p1" || source.alignment != "continuous" ||
                    string.IsNullOrWhiteSpace(source.algorithm) || source.rootOffset == null || source.rootOffset.Length != 3 ||
                    Vector3.Distance(new Vector3(source.rootOffset[0],source.rootOffset[1],source.rootOffset[2]),world.mapSource.RootOffset) > .0001f)
                    throw new InvalidOperationException("P1 source identity, actual algorithm metadata or root offset is incomplete.");
                // Preserve the exact unsigned/current inputs for audit; this does not synthesize geometry or signatures.
                File.WriteAllBytes(Folder + "/input-curve.json", before);
                File.WriteAllBytes(Folder + "/input-stations.json", stationsBefore);
                var data = world.LoadMapData();
                var input = new RailCurvePublishInput { inputPath = curvePath, outputPath = curvePath,
                    mapName = source.map, rootOffset = world.mapSource.RootOffset,
                    terrainRevision = world.mapSource.Revision, stationsPath = stationsPath };
                if (!RailCurvePublisher.Publish(data,input,out var published,out string message)) throw new InvalidDataException(message);
                if (published.curves.Length != source.curves.Length) throw new Exception("Publisher changed the route count");
                for (int i=0;i<source.curves.Length;i++)
                {
                    var a=source.curves[i]; var b=published.curves[i];
                    if (a.pathId!=b.pathId || !a.p.SequenceEqual(b.p) || a.length!=b.length || a.step!=b.step)
                        throw new Exception("Publisher changed final geometry or arc metrics");
                }
                var rail = world.LoadFinalRail(data);
                for (int i=0;i<source.curves.Length;i++)
                    if (!source.curves[i].p.SequenceEqual(rail.Curves[i].p))
                        throw new Exception("Serialized published point arrays changed after actual reader roundtrip");
                var stations = world.LoadStations(data,rail);
                if (stations.Stations.Count!=2 || stations.Stations.Single(s=>s.CenterCell==76851).Terminal ||
                    !stations.Stations.Single(s=>s.CenterCell==460694).Terminal)
                    throw new Exception("Published P1 station identity or terminal semantics invalid");
                var presentation = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
                if (!presentation || !presentation.stationPlatform) throw new InvalidOperationException("Missing actual P1 platform configuration.");
                presentation.stationPlatform.Validate();
                if (stations.Stations.Any(s => Mathf.Abs(s.PlatformSurfaceAboveRail-presentation.stationPlatform.FloorAboveRail) > .001f))
                    throw new InvalidDataException("Published station platform heights differ from actual P1 platform/train configuration; check per-station fields, not a root-level default.");
                File.Copy(curvePath,Folder+"/published-curve.json",true);
                File.Copy(stationsPath,Folder+"/published-stations.json",true);
                File.WriteAllText(Folder+"/verified.txt","PASS: real P1 prepared map, shared DS publisher, unchanged final point arrays and arc metrics, actual world rail + station readers accepted.\n"+
                    "Not yet a train traversal or whole-world acceptance.\nInputCurveSHA256="+Hash(before)+"\nInputStationsSHA256="+Hash(stationsBefore)+
                    "\nPublishedCurveSHA256="+Hash(File.ReadAllBytes(curvePath))+"\nPublishedStationsSHA256="+Hash(File.ReadAllBytes(stationsPath))+
                    "\nStations="+stations.Stations.Count+"\n"+message);
                EditorApplication.Exit(0);
            }
            catch (Exception error) { File.WriteAllText(Folder+"/verified.txt","FAIL\n"+error); EditorApplication.Exit(1); }
        }
        static string Hash(byte[] data) { using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant(); }
    }
}
