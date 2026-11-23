using Snowrail.Map.PCG;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>
    /// 按生物群系给探险图铺地被：苔藓、芦苇、冰棱、碎石、草簇、地热硫华……
    /// 全部程序化低模 + 顶点色（与沙盘树/石同一套语言），不依赖外部模型。
    /// </summary>
    public static class ExpeditionBiomeCover
    {
        static readonly Color32 Moss = new Color32(86, 112, 74, 255);
        static readonly Color32 MossDark = new Color32(58, 86, 56, 255);
        static readonly Color32 Peat = new Color32(64, 54, 42, 255);
        static readonly Color32 Reed = new Color32(136, 128, 92, 255);
        static readonly Color32 Scree = new Color32(122, 124, 128, 255);
        static readonly Color32 ScreeLight = new Color32(158, 160, 164, 255);
        static readonly Color32 Ice = new Color32(176, 212, 224, 255);
        static readonly Color32 IceDeep = new Color32(126, 170, 190, 255);
        static readonly Color32 Sulfur = new Color32(190, 172, 92, 255);
        static readonly Color32 DryGrass = new Color32(150, 138, 96, 255);
        static readonly Color32 Wood = new Color32(78, 62, 46, 255);

        public static GameObject Build(MapData data, ExpeditionWorldArt art, Transform parent)
        {
            if (data == null || data.Cells == null || data.Cells.Length == 0) return null;
            if (art == null || !art.biomeCover) return null;

            var mb = new MeshBuilder();
            var rules = art.settings != null && art.settings.biome != null ? art.settings.biome.rules : null;

            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell c = data.Cells[i];
                if (c.IsLake || c.IsRiver || (data.Placement != null && data.Placement.Blocks(c.X, c.Z, false, .65f))) continue;

                ExpeditionBiome biome = BiomeOf(c, rules);
                var rng = new System.Random(c.Index * 7919 + 17);
                int count = DecorCount(biome, rng);
                for (int k = 0; k < count; k++)
                {
                    float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float rad = Mathf.Sqrt((float)rng.NextDouble()) * (biome == ExpeditionBiome.PineForest ? .32f : .62f);
                    float x = c.X + Mathf.Cos(ang) * rad, z = c.Z + Mathf.Sin(ang) * rad;
                    if (biome == ExpeditionBiome.PineForest && data.Placement != null && data.Placement.Blocks(x, z, false, .38f)) continue;
                    AddDecor(mb, biome, x, c.Height, z, rng);
                }
            }

            if (mb.IsEmpty) return null;

            var go = new GameObject("[群落地被]");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh("ExpeditionBiomeCover");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = art.terrainMaterials != null && art.terrainMaterials.Length > 1
                ? art.terrainMaterials[1] : null;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        public static ExpeditionBiome BiomeOf(MapCell c, BiomeRule[] rules)
        {
            if (rules != null && c.Biome >= 0 && c.Biome < rules.Length && rules[c.Biome] != null)
            {
                var parsed = ExpeditionBiomeCatalog.FromBiomeName(rules[c.Biome].name);
                if (parsed.HasValue) return parsed.Value;
            }
            if (c.IsLake || c.IsRiver) return ExpeditionBiome.Water;
            return c.Terrain == 0 ? ExpeditionBiome.GravelSlope
                 : c.Terrain == 3 ? ExpeditionBiome.PineForest
                 : ExpeditionBiome.Snow;
        }

        static int DecorCount(ExpeditionBiome biome, System.Random rng)
        {
            switch (biome)
            {
                case ExpeditionBiome.Tundra: return 3 + rng.Next(3);
                case ExpeditionBiome.PeatBog: return 3 + rng.Next(3);
                case ExpeditionBiome.GravelSlope: return 4 + rng.Next(4);
                case ExpeditionBiome.WindRidge: return 2 + rng.Next(3);
                case ExpeditionBiome.Glacier: return 2 + rng.Next(3);
                case ExpeditionBiome.Geothermal: return 3 + rng.Next(3);
                case ExpeditionBiome.PineForest: return rng.NextDouble() < .4 ? 1 : 0;
                case ExpeditionBiome.LarchForest:
                case ExpeditionBiome.BirchForest:
                case ExpeditionBiome.BroadleafForest: return 2 + rng.Next(3);
                default: return 1 + rng.Next(3);
            }
        }

        static void AddDecor(MeshBuilder mb, ExpeditionBiome biome, float x, float y, float z, System.Random rng)
        {
            float r = 0.10f + (float)rng.NextDouble() * 0.14f;
            switch (biome)
            {
                case ExpeditionBiome.Tundra:
                    if (rng.NextDouble() < 0.6) { mb.Tint(rng.NextDouble() < 0.5 ? Moss : MossDark); AddGroundPatch(mb, x, y + 0.015f, z, r); }
                    else { mb.Tint(DryGrass); AddTuft(mb, x, y, z, r, rng); }
                    break;
                case ExpeditionBiome.PeatBog:
                    if (rng.NextDouble() < 0.5) { mb.Tint(Peat); mb.AddRock(x, z, y - 0.02f, r * 1.4f, r * 0.8f, 6, (uint)rng.Next()); }
                    else { mb.Tint(Reed); AddReeds(mb, x, y, z, r, rng); }
                    break;
                case ExpeditionBiome.GravelSlope:
                    mb.Tint(rng.NextDouble() < 0.5 ? Scree : ScreeLight);
                    mb.AddRock(x, z, y - 0.02f, r, r * (0.7f + (float)rng.NextDouble()), 5 + rng.Next(3), (uint)rng.Next());
                    break;
                case ExpeditionBiome.WindRidge:
                    mb.Tint(Ice);
                    mb.AddBox(x, z, y, y + 0.05f + (float)rng.NextDouble() * 0.05f, r * 2.6f, r * 0.7f, (float)rng.NextDouble() * Mathf.PI);
                    break;
                case ExpeditionBiome.Glacier:
                    // 冰原：冰面斑块 + 低矮冰丘（不用尖棱，俯视会读成箭头）。
                    if (rng.NextDouble() < 0.6) { mb.Tint(Ice); AddGroundPatch(mb, x, y + 0.02f, z, r * 1.9f); }
                    else { mb.Tint(IceDeep); mb.AddRock(x, z, y - 0.01f, r * 1.1f, r * 0.5f, 6, (uint)rng.Next()); }
                    break;
                case ExpeditionBiome.Geothermal:
                    if (rng.NextDouble() < 0.55) { mb.Tint(Sulfur); AddGroundPatch(mb, x, y + 0.015f, z, r * 1.5f); }
                    else { mb.Tint(Scree); mb.AddRock(x, z, y - 0.02f, r, r * 1.1f, 6, (uint)rng.Next()); }
                    break;
                case ExpeditionBiome.PineForest:
                    AddFallenWood(mb, x, y, z, rng);
                    break;
                case ExpeditionBiome.LarchForest:
                    mb.Tint(MossDark); AddTuft(mb, x, y, z, r * 1.1f, rng);
                    break;
                case ExpeditionBiome.BirchForest:
                    mb.Tint(DryGrass); AddTuft(mb, x, y, z, r, rng);
                    break;
                case ExpeditionBiome.BroadleafForest:
                    mb.Tint(Moss); AddGroundPatch(mb, x, y + 0.012f, z, r * 1.3f);
                    break;
                default:
                    mb.Tint(Ice); mb.AddBox(x, z, y, y + 0.035f, r * 2f, r * 0.6f, (float)rng.NextDouble() * Mathf.PI);
                    break;
            }
        }

        // Keep ground cover distinct from the regular walking hexes. The uneven
        // footprint stays inside the previous hex; coordinate-based variation
        // does not consume placement RNG or move subsequent decorations.
        static void AddGroundPatch(MeshBuilder mb, float x, float y, float z, float radius)
        {
            const int sides = 9;
            float phase = x * 7.13f + z * 9.71f;
            var center = new Vector3(x, y + radius * .1f, z);
            Vector3 Rim(int index)
            {
                float angle = (index % sides) * Mathf.PI * 2 / sides + phase;
                float extent = radius * (.66f + .18f * Mathf.Sin(angle * 3 + phase));
                return new Vector3(x + Mathf.Cos(angle) * extent, y,
                                   z + Mathf.Sin(angle) * extent * .78f);
            }
            for (int i = 0; i < sides; i++) mb.AddTri(center, Rim(i + 1), Rim(i));
        }

        static void AddFallenWood(MeshBuilder mb, float x, float y, float z, System.Random rng)
        {
            float yaw = (float)rng.NextDouble() * Mathf.PI * 2;
            float length = .44f + (float)rng.NextDouble() * .22f;
            var axis = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
            var side = Vector3.Cross(axis, Vector3.up);
            var center = new Vector3(x, y + .055f, z);
            var a = center - axis * (length * .5f); var b = center + axis * (length * .5f);
            const float radius = .085f;
            mb.Tint(Wood);
            for (int i = 0; i < 6; i++)
            {
                float t = i * Mathf.PI / 3, next = (i + 1) * Mathf.PI / 3;
                var n0 = Vector3.up * Mathf.Cos(t) + side * Mathf.Sin(t);
                var n1 = Vector3.up * Mathf.Cos(next) + side * Mathf.Sin(next);
                var a0 = a + n0 * radius; var a1 = a + n1 * radius;
                var b0 = b + n0 * radius; var b1 = b + n1 * radius;
                mb.AddTri(a0, a1, b1); mb.AddTri(a0, b1, b0);
                mb.AddTri(a, a1, a0); mb.AddTri(b, b0, b1);
            }
            // Snow covers the upper two facets, leaving dark bark and broken ends visible.
            mb.Tint(new Color32(196, 208, 213, 255));
            for (int i = -1; i < 1; i++)
            {
                var n0 = Vector3.up * Mathf.Cos(i * Mathf.PI / 3) + side * Mathf.Sin(i * Mathf.PI / 3);
                var n1 = Vector3.up * Mathf.Cos((i + 1) * Mathf.PI / 3) + side * Mathf.Sin((i + 1) * Mathf.PI / 3);
                var aa = a + axis * (length * .18f) + Vector3.up * .012f;
                var bb = b - axis * (length * .28f) + Vector3.up * .012f;
                mb.AddTri(aa + n0 * radius, aa + n1 * radius, bb + n1 * radius);
                mb.AddTri(aa + n0 * radius, bb + n1 * radius, bb + n0 * radius);
            }
        }

        static void AddTuft(MeshBuilder mb, float x, float y, float z, float s, System.Random rng)
        {
            for (int k = 0; k < 3; k++)
            {
                float dx = ((float)rng.NextDouble() - 0.5f) * s;
                float dz = ((float)rng.NextDouble() - 0.5f) * s;
                float h = 0.10f + (float)rng.NextDouble() * 0.18f;
                mb.AddBox(x + dx, z + dz, y, y + h, 0.018f, 0.018f, (float)rng.NextDouble() * Mathf.PI);
            }
        }

        static void AddReeds(MeshBuilder mb, float x, float y, float z, float s, System.Random rng)
        {
            for (int k = 0; k < 4; k++)
            {
                float dx = ((float)rng.NextDouble() - 0.5f) * s * 1.4f;
                float dz = ((float)rng.NextDouble() - 0.5f) * s * 1.4f;
                float h = 0.22f + (float)rng.NextDouble() * 0.30f;
                mb.AddBox(x + dx, z + dz, y, y + h, 0.022f, 0.022f, (float)rng.NextDouble() * Mathf.PI);
            }
        }

        static void AddShard(MeshBuilder mb, float x, float y, float z, float r, float h)
        {
            var top = new Vector3(x, y + h, z);
            var a = new Vector3(x - r, y, z - r);
            var b = new Vector3(x + r, y, z - r);
            var c = new Vector3(x + r, y, z + r);
            var d = new Vector3(x - r, y, z + r);
            mb.AddTri(a, b, top); mb.AddTri(b, c, top); mb.AddTri(c, d, top); mb.AddTri(d, a, top);
            mb.AddTri(a, c, b); mb.AddTri(a, d, c);
        }
    }
}
