using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    /// <summary>Read-only prepared water contacts and directed river topology for hydrology candidate work.</summary>
    public static class PcgMixedWaterBoundaryAudit
    {
        [Serializable] sealed class Component {public int centerCell;public int[] cells;}
        [Serializable] sealed class Components {public Component[] components;}
        [Serializable] sealed class Protected {public int[] corridor,town;}
        [Serializable] sealed class Cell
        {
            public int id,level,downstream,downstreamLevel;public int[] neighbours;
            public float x,z,rawHeight,surface,downstreamSurface;
            public bool wet,lake,flat,protectedCell,downstreamValid,downstreamAdjacent;
        }
        [Serializable] sealed class Boundary {public int centerCell;public Cell[] island,waterContacts;}
        [Serializable] sealed class Report {public string terrainRevision,note;public Boundary[] components;public Cell[] rivers;}
        public static void Run()
        {
            string output=null;
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent batch project required.");
                var args=Environment.GetCommandLineArgs();
                string input=Argument(args,"-mixedComponents"),protection=Argument(args,"-protectedCells");output=Argument(args,"-boundaryOutput");
                if(Directory.Exists(output))throw new Exception("Keep existing boundary evidence; choose a new output folder.");
                var groups=JsonUtility.FromJson<Components>("{\"components\":"+File.ReadAllText(input)+"}");
                var ids=JsonUtility.FromJson<Protected>(File.ReadAllText(protection));
                var protectedIds=new System.Collections.Generic.HashSet<int>(ids.corridor.Concat(ids.town));
                var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath).world;
                var map=world.LoadMapData();
                Func<int,Cell> row=id=>
                {
                    var cell=map.Cells[id];bool valid=cell.Downstream>=0&&cell.Downstream<map.Cells.Length;
                    return new Cell{id=id,level=cell.Level,x=cell.X,z=cell.Z,rawHeight=cell.Height,surface=PcgWorldTerrainGeometry.Surface(cell),
                        wet=cell.HasWater,lake=cell.IsLake,flat=cell.Flat,protectedCell=protectedIds.Contains(id),neighbours=cell.Neighbours,
                        downstream=cell.Downstream,downstreamValid=valid,downstreamAdjacent=valid&&cell.Neighbours.Contains(cell.Downstream),
                        downstreamLevel=valid?map.Cells[cell.Downstream].Level:-1,
                        downstreamSurface=valid?PcgWorldTerrainGeometry.Surface(map.Cells[cell.Downstream]):0};
                };
                var report=new Report{terrainRevision=world.mapSource.Revision,
                    note="Actual prepared Surface and authoritative nb/dn. Islands are not river traversal seeds; use adjacent river contacts. Flat wet cells are listed as contacts but are not assumed to form a directed river. No input/scene changed.",
                    components=groups.components.Select(g=>new Boundary{centerCell=g.centerCell,island=g.cells.Select(row).ToArray(),
                        waterContacts=g.cells.SelectMany(id=>map.Cells[id].Neighbours).Distinct().Where(id=>id>=0&&id<map.Cells.Length&&map.Cells[id].HasWater).OrderBy(id=>id).Select(row).ToArray()}).ToArray(),
                    rivers=map.Cells.Where(c=>c.Level>=1&&c.Level<=3).Select(c=>row(c.Index)).ToArray()};
                Directory.CreateDirectory(output);File.WriteAllText(output+"/report.json",JsonUtility.ToJson(report,true));
                File.WriteAllText(output+"/verified.txt",$"READ: {report.components.Length} mixed components; {report.rivers.Length} actual river cells, explicit prepared surface/nb/dn/protection. Not a feasible-path proof or candidate publication.\n");
                EditorApplication.Exit(0);
            }
            catch(Exception error){Debug.LogException(error);EditorApplication.Exit(1);}
        }
        static string Argument(string[] args,string key)
        {int at=Array.IndexOf(args,key);if(at<0||at+1>=args.Length)throw new Exception("Explicit "+key+" required.");return Path.GetFullPath(args[at+1]);}
    }
}
