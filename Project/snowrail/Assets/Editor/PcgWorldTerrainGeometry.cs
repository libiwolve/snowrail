using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    /// <summary>Both resolutions sample the prepared authoritative world in the same local coordinates.</summary>
    public static class PcgWorldTerrainGeometry
    {
        public static float Surface(MapCell cell) => MapContinuousSurface.Elevation(cell);

        public static Mesh Detail(MapData map, PcgWorldPresentation profile, int col, int row, string name)
        {
            var builder = new MeshBuilder();
            float floor = map.MinHeight - profile.world.settings.terrain.skirtDepth;
            float radius = map.CellW / Mathf.Sqrt(3);
            var edges = new float[6];
            int endCol = Mathf.Min(map.Cols, col + profile.chunkCells), endRow = Mathf.Min(map.Rows, row + profile.chunkCells);
            for (int r = row; r < endRow; r++) for (int c = col; c < endCol; c++)
            {
                var cell = map.Cells[r * map.Cols + c]; float height = Surface(cell);
                for (int side = 0; side < 6; side++) edges[side] = floor;
                // Boundary walls reach the common floor so the coarse neighbour cannot expose an open seam.
                foreach (int id in cell.Neighbours)
                {
                    var neighbour = map.Cells[id]; int nr = id / map.Cols, nc = id % map.Cols;
                    if (nr < row || nr >= endRow || nc < col || nc >= endCol) continue;
                    float angle = Mathf.Atan2(neighbour.Z - cell.Z, neighbour.X - cell.X) * Mathf.Rad2Deg;
                    int side = ((Mathf.RoundToInt(angle / 60f) - 1) % 6 + 6) % 6;
                    edges[side] = Surface(neighbour);
                }
                builder.Tint(Tint(map, profile, cell));
                builder.AddHexPrism(cell.X, cell.Z, height, floor, radius, edges);
            }
            return builder.ToMesh(name);
        }

        public static Mesh Overview(MapData map, PcgWorldPresentation profile, int col, int row, string name)
        {
            var builder = new MeshBuilder();
            int endCol = Mathf.Min(map.Cols, col + profile.chunkCells), endRow = Mathf.Min(map.Rows, row + profile.chunkCells);
            float x0 = (col - .5f) * map.CellW, x1 = (endCol - .5f) * map.CellW;
            float z0 = row * 1.5f - .75f, z1 = endRow * 1.5f - .75f;
            int nx = Mathf.CeilToInt((endCol - col) / (float)profile.overviewStride);
            int nz = Mathf.CeilToInt((endRow - row) / (float)profile.overviewStride);
            for (int z = 0; z < nz; z++) for (int x = 0; x < nx; x++)
            {
                var a = Sample(map, Mathf.Lerp(x0, x1, x / (float)nx), Mathf.Lerp(z0, z1, z / (float)nz));
                var b = Sample(map, Mathf.Lerp(x0, x1, x / (float)nx), Mathf.Lerp(z0, z1, (z + 1f) / nz));
                var c = Sample(map, Mathf.Lerp(x0, x1, (x + 1f) / nx), Mathf.Lerp(z0, z1, (z + 1f) / nz));
                var d = Sample(map, Mathf.Lerp(x0, x1, (x + 1f) / nx), Mathf.Lerp(z0, z1, z / (float)nz));
                builder.Tint(Tint(map, profile, CellAt(map, (a.x + c.x) * .5f, (a.z + c.z) * .5f)));
                builder.AddTri(a, b, c); builder.AddTri(a, c, d);
            }
            return builder.ToMesh(name);
        }

        static Vector3 Sample(MapData map, float x, float z) => new Vector3(x, Surface(CellAt(map, x, z)), z);
        public static MapCell SampleCell(MapData map,float x,float z) => CellAt(map,x,z);
        static MapCell CellAt(MapData map, float x, float z)
        {
            int row = Mathf.Clamp(Mathf.RoundToInt(z / 1.5f), 0, map.Rows - 1);
            int col = Mathf.Clamp(Mathf.RoundToInt(x / map.CellW - (row & 1) * .5f), 0, map.Cols - 1);
            var best = map.Cells[row * map.Cols + col]; float distance = Distance(best, x, z);
            foreach (int id in best.Neighbours)
            {
                var cell = map.Cells[id]; float candidate = Distance(cell, x, z);
                if (candidate < distance) { best = cell; distance = candidate; }
            }
            return best;
        }
        static float Distance(MapCell cell, float x, float z) => (cell.X - x) * (cell.X - x) + (cell.Z - z) * (cell.Z - z);

        internal static Color Tint(MapData map, PcgWorldPresentation profile, MapCell cell,bool legacySlope=true)
        {
            if (cell.HasWater) return cell.Ice == 0 ? profile.water : Color.Lerp(profile.ice, profile.snow, Mathf.Clamp01((cell.Ice - 1) / 2f));
            float slope = 0;
            if(legacySlope)foreach (int id in cell.Neighbours)
            {
                var next = map.Cells[id]; float distance = Mathf.Sqrt(Distance(next, cell.X, cell.Z));
                slope = Mathf.Max(slope, Mathf.Abs(next.Height - cell.Height) / Mathf.Max(.01f, distance));
            }
            Color color = Color.Lerp(profile.snow, profile.forest, Mathf.Clamp01(cell.Forest) * .42f);
            color=Color.Lerp(color, profile.rock, Mathf.Clamp01((slope - .2f) * 1.3f));
            return profile.useBiomeGroundColors?PcgBiomeColor.Ground(color,cell,profile.world.settings.biome):color;
        }
    }
}

