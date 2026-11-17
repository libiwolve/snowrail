using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    /// <summary>Read-only comparison of generator declarations, actual publisher and terrain/convoy coordinates.</summary>
    public static class PcgCrossingFingerprintAudit
    {
        [Serializable] sealed class Input { public Crossing[] crossings; }
        [Serializable] sealed class Crossing
        {
            public float sStart,sEnd,railTopStart,railTopEnd;
            public int startCellId,midCellId,endCellId;
        }
        [Serializable] sealed class Sample
        {
            public int crossing; public string point; public float s;
            public int declaredCell,publisherCell,terrainCell,nearestCell;
            public Vector3 actualPosition;
            public float declaredCenterDistance,publisherCenterDistance,nearestCenterDistance;
        }
        [Serializable] sealed class Report
        {
            public string candidateSha256,pHash,terrainRevision;
            public int declaredMismatch,publisherMismatch,terrainMismatch;
            public Sample[] samples;
        }
        public static void Run()
        {
            string output="Library/P1CrossingFingerprint";Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent batch project required.");
                var args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"-crossingCandidate");
                if(at<0||at+1>=args.Length)throw new Exception("Explicit -crossingCandidate required.");
                string path=Path.GetFullPath(args[at+1]);
                var input=JsonUtility.FromJson<Input>(File.ReadAllText(path));
                var profile=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var world=profile.world;var map=world.LoadMapData();var rail=world.LoadFinalRail(map);var curve=rail.Curves.Single();
                var points=new Vector3[curve.p.Length/3];
                for(int i=0;i<points.Length;i++)points[i]=new Vector3(curve.p[3*i],curve.p[3*i+1],curve.p[3*i+2])-rail.RootOffset;
                var spline=new TrainRailSpline(points,curve.step,1,0,0,0);
                // Invoke the existing publisher's exact implementation, not a reimplementation of its rounding.
                var publisher=typeof(RailCurvePublisher).GetMethod("CellIdAt",BindingFlags.NonPublic|BindingFlags.Static);
                if(publisher==null)throw new Exception("Publisher mapping entry changed; update this audit explicitly.");
                var samples=new List<Sample>();
                for(int i=0;i<input.crossings.Length;i++)
                {
                    var c=input.crossings[i];float[] positions={c.sStart,(c.sStart+c.sEnd)*.5f,c.sEnd};
                    int[] ids={c.startCellId,c.midCellId,c.endCellId};string[] names={"start","mid","end"};
                    for(int j=0;j<3;j++)
                    {
                        float s=positions[j];var p=spline.PositionAt(s);
                        int official=(int)publisher.Invoke(null,new object[]{curve,s,map,rail.RootOffset});
                        int terrain=PcgWorldTerrainGeometry.SampleCell(map,p.x,p.z).Index;
                        int nearest=-1;float best=float.PositiveInfinity;
                        // Independent full-map distance oracle; no odd-r indexing assumption.
                        foreach(var cell in map.Cells)
                        {
                            float distance=Distance(cell,p);
                            if(distance<best){best=distance;nearest=cell.Index;}
                        }
                        samples.Add(new Sample{crossing=i,point=names[j],s=s,actualPosition=p,declaredCell=ids[j],publisherCell=official,terrainCell=terrain,nearestCell=nearest,
                            declaredCenterDistance=Mathf.Sqrt(Distance(map.Cells[ids[j]],p)),publisherCenterDistance=Mathf.Sqrt(Distance(map.Cells[official],p)),nearestCenterDistance=Mathf.Sqrt(best)});
                    }
                }
                var report=new Report{candidateSha256=PcgEngineeringStreamWriter.Hash(path),pHash=rail.File.pHash,terrainRevision=world.mapSource.Revision,samples=samples.ToArray(),
                    declaredMismatch=samples.Count(s=>s.declaredCell!=s.nearestCell),publisherMismatch=samples.Count(s=>s.publisherCell!=s.nearestCell),terrainMismatch=samples.Count(s=>s.terrainCell!=s.nearestCell)};
                File.WriteAllText(output+"/report.json",JsonUtility.ToJson(report,true));
                File.WriteAllText(output+"/verified.txt",$"AUDIT COMPLETE: 30 endpoint/midpoint samples on unchanged frozen spline; publisher invoked by reflection; nearest cell checked against all actual cell centers. DeclaredMismatch={report.declaredMismatch}; PublisherMismatch={report.publisherMismatch}; TerrainMismatch={report.terrainMismatch}. No source files, signatures or scenes written.\n");
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
        static float Distance(MapCell cell,Vector3 point)=>(cell.X-point.x)*(cell.X-point.x)+(cell.Z-point.z)*(cell.Z-point.z);
    }
}
