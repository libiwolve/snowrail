using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Temporary full-route composition from explicit candidate/audit inputs; no publication or scene save.</summary>
    public static class PcgEngineeringSeamValidation
    {
        const string Output="Library/P1EngineeringSeams";
        sealed class Section {public float start,end;public MeshCollider collider;}
        [Serializable] sealed class Failure {public float s,lateral,error;public bool hit;}
        [Serializable] sealed class Report
        {
            public string pHash,terrainRevision,candidateHash,status;
            public int roadbedChunks,roadbedSegments,skippedWater,skippedCrossings,bridges,culverts,rayChecks,seamChecks;
            public float mergeGap;public PcgBridgeInput.Entry[] diagnosticSpans;public Failure[] failures;
            public PcgEngineeringForestClearance.Conflict[] treeConflicts;
        }
        public static void Run()
        {
            Directory.CreateDirectory(Output);var meshes=new List<Mesh>();GameObject root=null;
            try
            {
                if(!Application.isBatchMode || !Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Use the independent validation project.");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var args=Environment.GetCommandLineArgs();int inputAt=Array.IndexOf(args,"-crossingCandidate"),auditAt=Array.IndexOf(args,"-crossingAudit");
                if(inputAt<0||auditAt<0)throw new Exception("Explicit candidate and audit paths required.");
                var bytes=File.ReadAllBytes(args[inputAt+1]);string hash;
                using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
                var candidate=JsonUtility.FromJson<PcgCrossingCandidateValidation.Candidate>(System.Text.Encoding.UTF8.GetString(bytes));
                var audit=JsonUtility.FromJson<PcgCrossingCandidateValidation.Report>(File.ReadAllText(args[auditAt+1]));
                var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var profile=AssetDatabase.LoadAssetAtPath<PcgRailEngineeringProfile>(PcgBridgePreview.ProfilePath);profile.Validate();
                var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);
                if(audit.candidateSha256!=hash||audit.pHash!=rail.File.pHash||audit.terrainRevision!=world.world.mapSource.Revision)throw new Exception("Audit identity mismatch.");
                var curve=rail.Curves.Single();var points=new Vector3[curve.p.Length/3];
                for(int i=0;i<points.Length;i++)points[i]=new Vector3(curve.p[i*3],curve.p[i*3+1],curve.p[i*3+2])-rail.RootOffset;
                var spline=new TrainRailSpline(points,curve.step,1,0,0,0);
                var report=new Report{pHash=rail.File.pHash,terrainRevision=world.world.mapSource.Revision,candidateHash=hash,mergeGap=2};
                var spans=new List<PcgBridgeInput.Entry>();
                for(int i=0;i<candidate.crossings.Length;i++)
                {
                    var entry=candidate.crossings[i];
                    float start=audit.banks.Single(b=>b.crossing==i&&b.end=="start").nearestDryS,end=audit.banks.Single(b=>b.crossing==i&&b.end=="end").nearestDryS;
                    if(start<0||end<=start)throw new Exception("Missing dry banks.");
                    if(spans.Count>0&&start<spans.Last().sStart)throw new Exception("Unsorted candidate spans.");
                    if(spans.Count>0&&start-spans.Last().sEnd<=report.mergeGap)
                    {
                        var previous=spans.Last();previous.sEnd=Mathf.Max(previous.sEnd,end);
                        if(entry.kind=="bridge")previous.kind="bridge";
                    }
                    else spans.Add(new PcgBridgeInput.Entry{kind=entry.kind,sStart=start,sEnd=end});
                }
                foreach(var entry in spans)
                {
                    if(entry.kind=="culvert"&&entry.sEnd-entry.sStart>profile.culvertMaximumSpan)entry.kind="bridge";
                    if(entry.kind!="bridge"&&entry.kind!="culvert")throw new Exception("Unsupported crossing kind.");
                    entry.railTopStart=spline.PositionAt(entry.sStart).y+rail.RootOffset.y+rail.RailTopOffset;
                    entry.railTopEnd=spline.PositionAt(entry.sEnd).y+rail.RootOffset.y+rail.RailTopOffset;
                    foreach(float s in new[]{entry.sStart,entry.sEnd})
                        if(PcgRailFootprint.Cells(map,spline.PositionAt(s),PcgBridgeGeometry.Side(spline,s),profile.deckHalfWidth,profile.pierDepth*.5f).Any(id=>map.Cells[id].HasWater))
                            throw new Exception("Suggested abutment still overlaps water.");
                }
                report.diagnosticSpans=spans.ToArray();
                root=new GameObject("Temporary full-route engineering diagnostic");var sections=new List<Section>();
                for(int i=0;i<spans.Count;i++)
                {
                    var entry=spans[i];Mesh mesh;
                    if(entry.kind=="culvert")using(var part=PcgCulvertGeometry.Build(spline,map,rail.RailTopOffset,entry.sStart,entry.sEnd,profile))
                    {mesh=Object.Instantiate(part.mesh);report.culverts++;}
                    else{mesh=PcgBridgeGeometry.Build(i,entry.sStart,entry.sEnd,spline,map,rail.RailTopOffset,profile).mesh;report.bridges++;}
                    meshes.Add(mesh);AddSection(root,sections,mesh,entry.sStart,entry.sEnd,profile.railSurface.material);
                }
                report.treeConflicts=PcgEngineeringForestClearance.Find(map,world,meshes);
                foreach(var part in PcgRoadbedGeometry.Build(spline,map,rail.RailTopOffset,profile,report.diagnosticSpans))using(part)
                {
                    report.skippedWater+=part.skippedWater;report.skippedCrossings+=part.skippedCrossings;report.roadbedSegments+=part.segments.Length;
                    if(!part.near)continue;
                    var mesh=Object.Instantiate(part.near);meshes.Add(mesh);report.roadbedChunks++;
                    AddSection(root,sections,mesh,part.segments.First().start,part.segments.Last().end,profile.railSurface.material);
                }
                var failures=new List<Failure>();
                for(int i=0;i<=Mathf.CeilToInt(spline.Length/.125f);i++)
                    Check(Mathf.Min(i*.125f,spline.Length),spline,rail.RailTopOffset,profile,sections,failures,ref report.rayChecks);
                foreach(var entry in spans)foreach(float boundary in new[]{entry.sStart,entry.sEnd})foreach(float epsilon in new[]{-.002f,0,.002f})
                    Check(boundary+epsilon,spline,rail.RailTopOffset,profile,sections,failures,ref report.seamChecks);
                report.failures=failures.ToArray();
                bool passed=failures.Count==0&&report.treeConflicts.Length==0;
                report.status=passed?"GEOMETRY PASS: diagnostic full-route composition; unsigned spans, no daily integration or runtime performance acceptance":"GEOMETRY GAPS OR FOREST CLEARANCE CONFLICTS: not ready for integration";
                File.WriteAllText(Output+"/report.json",JsonUtility.ToJson(report,true));
                // Open the saved world additively so temporary geometry and inspected meshes survive.
                EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath,OpenSceneMode.Additive);root.transform.position=rail.RootOffset;
                foreach(var entry in spans.Take(3))PcgLandmarkScene.Capture(spline.PositionAt(entry.sStart)+rail.RootOffset,"seam-"+entry.sStart.ToString("F3",System.Globalization.CultureInfo.InvariantCulture),Output);
                File.WriteAllText(Output+"/verified.txt",report.status+"\nNo saved scene, authoritative declaration, curve or stations modified. Diagnostic spans apply the agreed <=2-unit merge and exact-audit dry bank suggestions.\n");
                Object.DestroyImmediate(root);root=null;foreach(var mesh in meshes)Object.DestroyImmediate(mesh);meshes.Clear();
                EditorApplication.Exit(passed?0:2);
            }
            catch(Exception error){if(root)Object.DestroyImmediate(root);foreach(var mesh in meshes)if(mesh)Object.DestroyImmediate(mesh);File.WriteAllText(Output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
        static void AddSection(GameObject root,List<Section> sections,Mesh mesh,float start,float end,Material material)
        {
            var go=new GameObject(mesh.name);go.transform.SetParent(root.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;
            var collider=go.AddComponent<MeshCollider>();collider.sharedMesh=mesh;sections.Add(new Section{start=start,end=end,collider=collider});
        }
        static void Check(float s,TrainRailSpline spline,float railTopOffset,PcgRailEngineeringProfile profile,List<Section> sections,List<Failure> failures,ref int count)
        {
            var center=spline.PositionAt(s)+Vector3.up*(railTopOffset-profile.railSurface.railHeight-profile.railSurface.sleeperHeight);
            foreach(float side in new[]{-profile.railSurface.HalfWidth,0,profile.railSurface.HalfWidth})
            {
                var point=center+PcgBridgeGeometry.Side(spline,s)*side;bool found=false;float highest=float.NegativeInfinity;
                foreach(var section in sections)
                {
                    if(s<section.start-.001f||s>section.end+.001f)continue;
                    if(section.collider.Raycast(new Ray(point+Vector3.up*.2f,Vector3.down),out var hit,.4f)){found=true;highest=Mathf.Max(highest,hit.point.y);}
                }
                count++;float error=found?highest-point.y:0;
                if(!found||error<-.005f||error>=profile.railSurface.sleeperHeight)
                    failures.Add(new Failure{s=s,lateral=side,hit=found,error=error});
            }
        }
    }
}
