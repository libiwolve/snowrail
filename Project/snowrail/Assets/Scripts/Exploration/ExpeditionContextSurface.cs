using System;
using Snowrail.Map.PCG;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>Sample authoritative geography once. Unknown stays unknown; no noise, quotas or terrain stamps.</summary>
    public static class ExpeditionContextSurface
    {
        public const byte UnknownFeature = 3;
        public static void Populate(PcgExplorationContext context, ExpeditionMapPlan plan)
        {
            int n = plan.GridW * plan.GridH;
            plan.ContextDriven = true;
            plan.Theme = new byte[n]; plan.Grid = new byte[n];
            plan.Feature = new byte[n]; plan.Height = new float[n];
            plan.SourceCellIds = new int[n]; plan.SourceHeights = new float[n];
            plan.HeightKnown = new bool[n];
            float low = float.MaxValue, high = float.MinValue;
            foreach (var cell in context.Area.Cells)
                if (cell.SurfaceKnown) { low = Mathf.Min(low, cell.MapLocalCenter.y); high = Mathf.Max(high, cell.MapLocalCenter.y); }
            float span = Mathf.Max(0.001f, high - low);
            for (int y = 0; y < plan.GridH; y++)
            for (int x = 0; x < plan.GridW; x++)
            {
                int i = y * plan.GridW + x;
                float px = -plan.MapWidth * 0.5f + (x + 0.5f) / plan.GridW * plan.MapWidth;
                float pz = -plan.MapLength * 0.5f + (y + 0.5f) / plan.GridH * plan.MapLength;
                if (!context.TrySample(new Vector2(px, pz), out var cell))
                {
                    plan.Theme[i] = (byte)ExpeditionBiome.Unknown;
                    plan.Feature[i] = UnknownFeature; plan.SourceCellIds[i] = -1;
                    continue;
                }
                var biome = ExpeditionBiomeCatalog.FromSandboxCell(cell);
                plan.Theme[i] = (byte)biome;
                plan.Grid[i] = (byte)(ExpeditionBiomeCatalog.IsForest(biome) ? 1 : 0);
                plan.Feature[i] = biome == ExpeditionBiome.Water ? (byte)2 : cell.Terrain == "Mountain" ? (byte)1 : (byte)0;
                plan.SourceCellIds[i] = cell.CellId;
                plan.HeightKnown[i] = cell.SurfaceKnown;
                if (cell.SurfaceKnown)
                {
                    plan.SourceHeights[i] = cell.MapLocalCenter.y;
                    plan.Height[i] = (cell.MapLocalCenter.y - low) / span;
                }
            }
        }

        public static bool IsLand(PcgExplorationContext context, float x, float z)
            => context.TrySample(new Vector2(x,z), out var cell)
                && cell.SurfaceKnown && ExpeditionBiomeCatalog.FromSandboxCell(cell) != ExpeditionBiome.Water;

        public static bool CanStand(PcgExplorationContext context, float x, float z, float radius)
        {
            if (!IsLand(context,x,z)) return false;
            // Include interior rings, not just the perimeter (small water cells can lie between).
            float step = Mathf.Min(0.15f, context.Area.CellWidth * context.PaperUnitsPerMapUnit * 0.25f);
            step = Mathf.Max(0.01f, step);
            for (float dz = -radius; dz <= radius + 0.001f; dz += step)
            for (float dx = -radius; dx <= radius + 0.001f; dx += step)
                if (dx*dx+dz*dz <= radius*radius && !IsLand(context,x+dx,z+dz)) return false;
            return true;
        }

        public static bool LandSegment(PcgExplorationContext context, float ax, float az, float bx, float bz)
        {
            float length = Mathf.Sqrt((bx-ax)*(bx-ax)+(bz-az)*(bz-az));
            float step = Mathf.Max(0.01f, Mathf.Min(0.12f, context.Area.CellWidth * context.PaperUnitsPerMapUnit * 0.2f));
            int count = Mathf.Max(1, Mathf.CeilToInt(length / step));
            for (int i=0;i<=count;i++)
                if (!IsLand(context,Mathf.Lerp(ax,bx,(float)i/count),Mathf.Lerp(az,bz,(float)i/count))) return false;
            return true; // Abstract land connection only; does not claim slope/ice/bridge walkability.
        }

        public static void FilterProps(ExpeditionMapPlan plan, PcgExplorationContext context)
        {
            plan.Props.RemoveAll(p => {
                // Existing cabin is a random preview anchor, not a registered settlement.
                if (p.Kind == ExpeditionPropKind.Cabin) return true;
                float half = ExpeditionPropField.FootprintHalfWidth(p.Kind,p.Height);
                for (float z=p.Z;z<=p.Z+p.Height;z+=0.12f)
                for (float x=p.X-half;x<=p.X+half;x+=0.12f)
                    if (!IsLand(context,x,z)) return true;
                return false;
            });
        }
    }
}
