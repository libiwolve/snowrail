using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Snowrail.Train.Prototype;

namespace Snowrail.ArtTools
{
    // Read-only integration evidence, using the exact saved basin surface and supplied curves.
    public static class WinterGrainBranchAudit
    {
        [Serializable] sealed class Document { public string schemaVersion,pathId;public float step;public RailCurve curve; public Junction junction; }
        [Serializable] sealed class Junction { public string trunkPathId; public float trunkArcS,sArc; }
        [Serializable] sealed class Receipt
        {
            public string scope="Read-only candidate audit; no route, terrain or scene changed. Not a driving acceptance.";
            public string curveHash,basinDeltaHash,trunkHash;
            public int samples,farmHits,wetSamples,buriedSamples;
            public float endGapM,junctionTurnDegrees,maxGroundAboveRailM,maxRailAboveGroundM;
            public float prototypeCrossingJumpM,prototypeStraightErrorM;
            public Vector3 worstBurial,trunkJunction,branchJunction;
        }
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
        public static void Run()
        {
            try
            {
                var input=Environment.GetEnvironmentVariable("SNOWRAIL_BRANCH_INPUT");
                var doc=JsonUtility.FromJson<Document>(File.ReadAllText(input));
                if(doc.schemaVersion=="grain-branch-v3"){doc.junction.trunkArcS=doc.junction.sArc;doc.curve.pathId=doc.pathId;doc.curve.step=doc.step;}
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterLandscapeSource.Presentation);
                using(var lease=new PcgGenerationAssetLease(p))
                {
                    var map=p.world.LoadMapData();var rails=p.world.LoadFinalRail(map);
                    var deltaPath=Environment.GetEnvironmentVariable("SNOWRAIL_BRANCH_DELTA")??WinterFoodSanctuaryAssets.Folder+"/Placed/delta.csv";
                    var delta=File.ReadLines(deltaPath).Skip(1).Where(s=>!string.IsNullOrWhiteSpace(s)).Select(s=>s.Split(','))
                        .ToDictionary(a=>int.Parse(a[0]),a=>float.Parse(a[1],CultureInfo.InvariantCulture));
                    var surface=new MapProtectedSurface(map,p.sharedSurface,delta);
                    var farm=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(Environment.GetEnvironmentVariable("SNOWRAIL_BRANCH_FARM")??WinterFoodSanctuaryAssets.Folder+"/Placed/Appearance.asset");
                    var trunkCurve=rails.File.curves.Single(c=>c.pathId==doc.junction.trunkPathId);
                    var trunk=new TrainRailSpline(Points(trunkCurve),.5f,1,0,0,0);
                    var branch=new TrainRailSpline(Points(doc.curve),.5f,1,0,0,0);
                    var root=p.world.mapSource.RootOffset;
                    var receipt=new Receipt{curveHash=PcgGenerationFingerprint.HashFile(input),basinDeltaHash=PcgGenerationFingerprint.HashFile(deltaPath),trunkHash=rails.File.pHash,samples=branch.Count};
                    trunk.Sample(doc.junction.trunkArcS,out var j,out var tangent);
                    receipt.trunkJunction=j;receipt.branchJunction=branch.Points.Last();receipt.endGapM=Vector3.Distance(j,receipt.branchJunction);
                    var depart=(branch.Points[branch.Count-2]-branch.Points[branch.Count-1]).normalized;
                    receipt.junctionTurnDegrees=Vector3.Angle(tangent,depart);
                    var lines=new List<string>{"s,x,y,z,ground,groundAboveRail,farmHit,wet"};float arc=0;
                    for(int i=0;i<branch.Count;i++)
                    {
                        var point=branch.Points[i]-root;if(i>0)arc+=Vector3.Distance(branch.Points[i],branch.Points[i-1]);
                        if(!surface.TrySample(point.x,point.z,out float ground))throw new Exception("Branch outside surface");
                        var local=map.Cells[0];int row=Mathf.RoundToInt((point.z-local.Z)/1.5f),col=Mathf.RoundToInt((point.x-local.X)/map.CellW-.5f*(row&1));
                        int id=row*map.Cols+col;bool wet=map.Cells[id].HasWater||map.Cells[id].IsLake;
                        bool hit=farm.zones.Any(z=>point.x>=z.bounds.min.x-p.railSurface.HalfWidth&&point.x<=z.bounds.max.x+p.railSurface.HalfWidth&&point.z>=z.bounds.min.z-p.railSurface.HalfWidth&&point.z<=z.bounds.max.z+p.railSurface.HalfWidth);
                        float above=ground-point.y-rails.File.railTopOffset;
                        if(above>receipt.maxGroundAboveRailM){receipt.maxGroundAboveRailM=above;receipt.worstBurial=point;}
                        receipt.maxRailAboveGroundM=Mathf.Max(receipt.maxRailAboveGroundM,-above);
                        if(above>.02f)receipt.buriedSamples++;if(hit)receipt.farmHits++;if(wet)receipt.wetSamples++;
                        lines.Add(string.Format(CultureInfo.InvariantCulture,"{0:R},{1:R},{2:R},{3:R},{4:R},{5:R},{6},{7}",arc,point.x,point.y,point.z,ground,above,hit,wet));
                    }
                    var proto=new BranchSwitchPrototype(trunk,branch,doc.junction.trunkArcS);
                    proto.TrySetRoute(BranchSwitchPrototype.Route.Branch,out _);proto.Advance(doc.junction.trunkArcS-.1f);
                    var before=proto.CarPosition(0,out _);proto.Advance(.2f);receipt.prototypeCrossingJumpM=Vector3.Distance(before,proto.CarPosition(0,out _));
                    var straight=new BranchSwitchPrototype(trunk,branch,doc.junction.trunkArcS);straight.Advance(doc.junction.trunkArcS+10);
                    receipt.prototypeStraightErrorM=Vector3.Distance(straight.CarPosition(0,out _),trunk.PositionAt(doc.junction.trunkArcS+10));
                    File.WriteAllLines(Path.Combine(Output,"samples.csv"),lines);
                    File.WriteAllText(Path.Combine(Output,"receipt.json"),JsonUtility.ToJson(receipt,true));
                }
                Debug.Log("WinterGrainBranchAudit finished; findings in receipt, no acceptance claim.");
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static Vector3[] Points(RailCurve c)=>Enumerable.Range(0,c.p.Length/3).Select(i=>new Vector3(c.p[3*i],c.p[3*i+1],c.p[3*i+2])).ToArray();
    }
}
