using Snowrail.Map.PCG;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>把 hy3d 主景按群落稀疏摆进探险图（只做表现，不参与碰撞/寻路）。</summary>
    public static class ExpeditionBiomeHeroes
    {
        public static GameObject Build(MapData data, ExpeditionWorldArt art,
                                       ExpeditionBiomeHeroArt heroes, Transform parent)
        {
            if (data == null || data.Cells == null || data.Cells.Length == 0) return null;
            if (heroes == null) return null;

            var root = new GameObject("[群落主景]");
            root.transform.SetParent(parent, false);
            var rules = art != null && art.settings != null && art.settings.biome != null
                ? art.settings.biome.rules : null;

            int placed = 0;
            placed += Place(data, rules, heroes.glacier, ExpeditionBiome.Glacier, heroes.maxPerBiome, root.transform);
            placed += Place(data, rules, heroes.tundra, ExpeditionBiome.Tundra, heroes.maxPerBiome, root.transform);
            placed += Place(data, rules, heroes.geothermal, ExpeditionBiome.Geothermal, Mathf.Min(2, heroes.maxPerBiome), root.transform);
            placed += Place(data, rules, heroes.deadLarch, ExpeditionBiome.LarchForest, heroes.maxPerBiome, root.transform);
            placed += Place(data, rules, heroes.peatBog, ExpeditionBiome.PeatBog, heroes.maxPerBiome, root.transform);
            if (placed == 0)
            {
                if (Application.isPlaying) Object.Destroy(root); else Object.DestroyImmediate(root);
                return null;
            }
            return root;
        }

        /// <summary>PBR 主景去一点饱和/亮度，和沙盘平涂更容易融在一起。</summary>
        static void BlendToScene(GameObject inst)
        {
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var mat = r.material;
                if (mat == null || !mat.HasProperty("_BaseColor")) continue;
                Color c = mat.GetColor("_BaseColor");
                float g = c.grayscale;
                var blended = Color.Lerp(c, new Color(g, g, g, c.a), 0.30f) * 0.94f;
                blended.a = c.a;
                mat.SetColor("_BaseColor", blended);
            }
        }

        static int Place(MapData data, BiomeRule[] rules, GameObject[] prefabs,
                         ExpeditionBiome biome, int max, Transform parent)
        {
            if (prefabs == null || prefabs.Length == 0 || max <= 0) return 0;

            int placed = 0;
            for (int i = 0; i < data.Cells.Length && placed < max; i++)
            {
                MapCell c = data.Cells[i];
                if (c.IsLake || c.IsRiver || (data.Placement != null && data.Placement.Blocks(c.X, c.Z, true, 1.2f))) continue;
                // 最外圈不摆主景：地图边缘会把模型切掉。
                int col = data.Cols > 0 ? c.Index % data.Cols : -1;
                int row = data.Cols > 0 ? c.Index / data.Cols : -1;
                if (data.Cols > 2 && data.Rows > 2 &&
                    (col == 0 || row == 0 || col >= data.Cols - 1 || row >= data.Rows - 1)) continue;
                if (ExpeditionBiomeCover.BiomeOf(c, rules) != biome) continue;
                if (((c.Index * 2654435761u) % 100u) > 18u) continue;   // 约 1/5 的格子参与，摆出来才稀疏

                var prefab = prefabs[(int)((c.Index * 40503u) % (uint)prefabs.Length)];
                if (prefab == null) continue;
                var inst = Object.Instantiate(prefab, parent);
                float yaw = (c.Index * 37f) % 360f;
                Quaternion baseRot = prefab.transform.rotation;
                inst.transform.SetPositionAndRotation(
                    new Vector3(c.X, c.Height, c.Z),
                    Quaternion.Euler(0f, yaw, 0f) * baseRot);
                BlendToScene(inst);
                placed++;
            }
            return placed;
        }
    }
}
