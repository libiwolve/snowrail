using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    /// <summary>Compares prepared surfaces, not just raw heights, without accepting an unsigned map.</summary>
    public static class PcgCandidateSurfaceValidation
    {
        [Serializable] sealed class ProtectedCells {public int[] corridor,town;}
        [Serializable] sealed class Difference
        {
            public int cell;public float rawBefore,rawAfter,surfaceBefore,surfaceAfter;public int waterBefore,waterAfter;public bool wetBefore,wetAfter;
        }
        [Serializable] sealed class Area
        {
            public string name;public int cells,changedSurface,changedWet,changedLake;public float maxSurfaceDelta;public Difference[] worst;
            public int[] surfaceCellIds,wetCellIds,lakeCellIds;
        }
        [Serializable] sealed class Report
        {
            public string candidate,candidateSha256,baselineRevision,status;public float lakeShoreMargin;public Area[] areas;
        }
        public static void Run()
        {
            var args=Environment.GetCommandLineArgs();int destination=Array.IndexOf(args,"-surfaceOutput");
            string output=destination>=0?args[destination+1]:"Library/P1CandidateSurface";Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode || !Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Use the independent validation project.");
                int at=Array.IndexOf(args,"-terrainCandidate");
                if(at<0)throw new Exception("Explicit -terrainCandidate path required.");
                string path=Path.GetFullPath(args[at+1]);
                var profile=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var world=profile.world;
                var baseline=world.LoadMapData();
                var bytes=File.ReadAllBytes(path);var dto=JsonUtility.FromJson<MapDataDto>(System.Text.Encoding.UTF8.GetString(bytes));
                var candidate=new MapData(dto);dto=null;
                if(candidate.Cols!=baseline.Cols || candidate.Rows!=baseline.Rows || candidate.Cells.Length!=baseline.Cells.Length)throw new Exception("Candidate grid differs.");
                for(int i=0;i<baseline.Cells.Length;i++)
                    if(candidate.Cells[i].Index!=baseline.Cells[i].Index || candidate.Cells[i].X!=baseline.Cells[i].X || candidate.Cells[i].Z!=baseline.Cells[i].Z ||
                        !candidate.Cells[i].Neighbours.SequenceEqual(baseline.Cells[i].Neighbours))throw new Exception("Candidate grid position/neighbours differ: "+i);
                // Exact runtime natural preparation. Layout signatures are deliberately not bypassed or republished.
                PcgClimate.Apply(candidate,world.settings.climate);PcgLakeBasin.Apply(candidate,world.settings);PcgBiome.Apply(candidate,world.settings.biome);
                var ids=JsonUtility.FromJson<ProtectedCells>(File.ReadAllText(output+"/protected-cell-ids.json"));
                var report=new Report{candidate=path,baselineRevision=world.mapSource.Revision,lakeShoreMargin=world.settings.water.lakeShoreMargin};
                using(var sha=SHA256.Create())report.candidateSha256=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
                var areas=new List<Area>{Compare("corridor",ids.corridor,baseline,candidate),Compare("town",ids.town,baseline,candidate)};
                if(Array.IndexOf(args,"-surfaceAll")>=0)
                {
                    areas.Add(Compare("wholeMap",Enumerable.Range(0,baseline.Cells.Length).ToArray(),baseline,candidate));
                    areas.Add(Compare("existingWater",baseline.Cells.Where(c=>c.HasWater).Select(c=>c.Index).ToArray(),baseline,candidate));
                }
                report.areas=areas.ToArray();
                report.status=report.areas.Where(a=>a.name=="corridor"||a.name=="town").All(a=>a.changedSurface==0&&a.changedWet==0&&a.changedLake==0)?"PROTECTED SURFACE PASS; not map publication or full visual acceptance":"PROTECTED SURFACE CHANGED; do not promote this candidate";
                File.WriteAllText(output+"/report.json",JsonUtility.ToJson(report,true));
                int preview=Array.IndexOf(args,"-surfacePreviewCells");
                if(preview>=0)PcgCandidateSurfacePreview.Capture(baseline,candidate,profile,args[preview+1].Split(',').Select(int.Parse).ToArray(),output);
                if(Array.IndexOf(args,"-surfaceLandscape")>=0)PcgCandidateLandscapePreview.Capture(baseline,candidate,profile,output);
                File.WriteAllText(output+"/verified.txt","AUDIT COMPLETE: actual runtime MapData, PcgClimate, PcgLakeBasin, PcgBiome with existing settings; protected-cell IDs from independent continuous-curve and footprint audit. No saved scene or authoritative input changed.\n"+report.status);
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
        static Area Compare(string name,int[] ids,MapData baseline,MapData candidate)
        {
            var report=new Area{name=name,cells=ids.Length};var differences=new List<Difference>();
            var wet=new List<int>();var lake=new List<int>();
            foreach(int id in ids)
            {
                var a=baseline.Cells[id];var b=candidate.Cells[id];float sa=PcgWorldTerrainGeometry.Surface(a),sb=PcgWorldTerrainGeometry.Surface(b);
                if(a.HasWater!=b.HasWater){report.changedWet++;wet.Add(id);}if(a.IsLake!=b.IsLake){report.changedLake++;lake.Add(id);}
                float delta=Mathf.Abs(sa-sb);report.maxSurfaceDelta=Mathf.Max(report.maxSurfaceDelta,delta);
                if(delta>.0001f)
                {
                    report.changedSurface++;
                    differences.Add(new Difference{cell=id,rawBefore=a.Height,rawAfter=b.Height,surfaceBefore=sa,surfaceAfter=sb,waterBefore=a.Level,waterAfter=b.Level,wetBefore=a.HasWater,wetAfter=b.HasWater});
                }
            }
            report.surfaceCellIds=differences.Select(d=>d.cell).ToArray();report.wetCellIds=wet.ToArray();report.lakeCellIds=lake.ToArray();
            report.worst=differences.OrderByDescending(d=>Mathf.Abs(d.surfaceBefore-d.surfaceAfter)).Take(20).ToArray();return report;
        }
    }
}
