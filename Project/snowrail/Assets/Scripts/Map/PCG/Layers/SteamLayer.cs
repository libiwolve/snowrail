using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 地热层：**泉眼（水）+ 气柱（粒子）**。
    ///
    /// 起因（2026-10-30 用户）：「这都看不清啊，我还以为是普通的水潭啊，而且温泉怎么会冻上呀？
    ///   你可以加一点粒子发射器发射热气？」
    /// 第二轮（同一用户）：「都叫温泉和地热了，肯定是既有水也有陆地的呀……
    ///   这个喷的气的方向错了，应该是向上喷的，而且喷的怎么是点点呀，那种气的感觉怎么做呢？」
    ///
    /// ⇒ 温泉 = 中央一汪热水 + 边缘露出的矿物苔地 + 上面往上飘的白汽，三件一起才读得出"温泉"。
    ///
    /// 谁该有水/气由 PcgBiomeSettings 里那条规则的 `steamPerCell` 决定（只有「地热温泉」= 1），
    /// 数量由 PcgSettings 的 steamChance 决定。
    ///
    /// 层级纪律：放最上面（树之后）。水盘高出地面 waterLift，粒子半透明不挡视线。
    /// </summary>
    public sealed class SteamLayer : IPcgLayer
    {
        public string Name { get { return "地热"; } }
        public bool Enabled { get { return true; } }

        /// <summary>泉眼水盘半径：留一圈边，露出下面青绿的矿物苔地，读作"池子"而不是"水面盖满"</summary>
        private const float PoolRadius = 0.72f;

        /// <summary>水盘厚度（往下压多少），薄一点免得从侧面看像块砖</summary>
        private const float PoolDepth = 0.02f;

        public GameObject Build(PcgContext ctx)
        {
            MapData data = ctx.Data;
            PcgSettings set = ctx.Settings;

            var root = ctx.CreateChild("[PCG地热]");
            var byIndex = new Dictionary<int, MapCell>(data.Cells.Length);
            for (int i = 0; i < data.Cells.Length; i++) byIndex[data.Cells[i].Index] = data.Cells[i];

            if (set.biome == null)
            {
                Debug.Log("[PCG] 地热层跳过：没挂 PcgBiome.asset，认不出哪格是温泉");
                return root;
            }

            var pool = new MeshBuilder();
            int hotCells = 0;
            int poolCells = 0;
            int vents = 0;

            float chance = Mathf.Clamp01(set.steamChance);
            bool canVent = set.steamMaterial != null;

            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell c = data.Cells[i];
                if (c.IsRiver) continue;                       // 河湖不参与（温泉是陆地格）

                BiomeRule rule = set.biome.RuleOf(c.Biome);
                if (rule == null || rule.steamPerCell <= 0) continue;
                hotCells++;

                // ① 泉眼：只有「六邻居全是温泉」的内部格才铺水 ——
                //    边缘格留陆地，水面才有形状，不会溢到苔原上去。
                if (IsInterior(c, byIndex))
                {
                    float top = c.Height + set.waterLift;
                    pool.Tint(new Color32(216, 255, 230, 255));
                    pool.AddHexPrism(c.X, c.Z, top, top - PoolDepth, PoolRadius);
                    poolCells++;
                }

                // ② 气柱：同一个热区里按格撒，密的连成一片、稀的只一两股
                if (!canVent) continue;
                if (Hash01(c.Index, 701) > chance) continue;
                SpawnVent(root.transform, c, set, rule.steamPerCell);
                vents++;
            }

            if (!pool.IsEmpty)
            {
                Material mat = (ctx.WaterKinds != null && ctx.WaterKinds.Length > 0) ? ctx.WaterKinds[0] : null;
                GameObject go = TerrainLayer.Attach(root.transform, "泉眼", pool, mat);
                var r = go.GetComponent<MeshRenderer>();
                if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            if (!canVent && hotCells > 0)
            {
                Debug.LogWarning("[PCG] 地热层：水铺好了，但 PcgSettings.steamMaterial 是空的所以没冒气。" +
                                 "点菜单「Tools/Snowrail/地图 PCG/生成地图」会自动建材质并挂上。");
            }

            Debug.Log(string.Format("[PCG] 地热层完成：泉眼 {0} 格 / 气柱 {1} 股（可冒气格 {2}，概率 {3:P0}）",
                poolCells, vents, hotCells, chance));
            return root;
        }

        /// <summary>六邻居全是「要冒气」的格 ⇒ 内部格（水才铺得进去）</summary>
        private static bool IsInterior(MapCell c, Dictionary<int, MapCell> byIndex)
        {
            if (c.Neighbours == null || c.Neighbours.Length == 0) return false;
            for (int a = 0; a < c.Neighbours.Length; a++)
            {
                MapCell n;
                if (!byIndex.TryGetValue(c.Neighbours[a], out n)) return false;
                if (n.Biome != c.Biome) return false;
                if (n.IsRiver) return false;
            }
            return true;
        }

        /// <summary>在一个格子上立一股往上飘的气</summary>
        private static void SpawnVent(Transform parent, MapCell c, PcgSettings set, int perCell)
        {
            var go = new GameObject("气" + c.Index);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(c.X, c.Height + set.steamLift, c.Z);
            // ★ Cone 形状默认沿 **+Z** 发射（Unity 的规矩）。绕 X 轴转 −90° 才是朝上。
            //   2026-10-30 用户：「这个喷的气的方向错了，应该是向上喷的」。
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            // ★ 先停：AddComponent 出来的粒子系统正在播，此时写 main.duration 会报 "still playing"
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.duration = 5f;
            main.loop = true;
            main.prewarm = true;          // 场景一加载就是"已经冒了一阵"的样子
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(set.steamLife * 0.7f, set.steamLife);
            main.startSpeed = new ParticleSystem.MinMaxCurve(set.steamRise * 0.75f, set.steamRise * 1.15f);
            // ★ 2026-10-30 用户第二轮要「规则的正方形」⇒ 尺寸给**常数**、不长大：
            //   同一个大气柱里每一块都一样大、都正对相机，看上去才是一摞整齐的方块。
            //   （上一版用曲线从小长到大，是"自然气感"的路子，和"规则"是两回事）
            main.startSize = new ParticleSystem.MinMaxCurve(set.steamSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f);
            // 气泡本身是白的，透明度交给 colorOverLifetime 管（下面那条渐变）
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            // 极轻的负重力：热气上升会慢慢减速，不是匀速直线
            main.gravityModifier = new ParticleSystem.MinMaxCurve(-0.02f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;

            ParticleSystem.EmissionModule em = ps.emission;
            em.enabled = true;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(set.steamRate * Mathf.Max(1, perCell));

            ParticleSystem.ShapeModule sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.radius = Mathf.Max(0.05f, set.steamRadius);

            // 「规则」优先：不启用大小曲线（曲线会让每块大小不一，就不像方块摞起来了）
            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = false;

            // ★ 浓度是重点（用户：「喷出的气有点太淡了」）。
            //   一块方块的最终不透明度 = 材质 alpha 0.80 × 这条曲线的 alpha。
            //   上一版峰值 0.55 ⇒ 乘出来只有 0.26，所以"淡"。现在峰值抬到 0.90。
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.90f, 0.15f),
                    new GradientAlphaKey(0.75f, 0.70f),
                    new GradientAlphaKey(0f, 1f),
                });
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(fade);

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.renderMode = ParticleSystemRenderMode.Billboard;
                pr.sharedMaterial = set.steamMaterial;
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }

            ps.Play();
        }

        /// <summary>确定性哈希（0~1）。位运算版，别改成线性取模 —— 那会在格子里画斜纹</summary>
        private static float Hash01(int index, int salt)
        {
            uint h = (uint)(index * 73856093) ^ (uint)(salt * 19349663);
            h ^= h >> 13;
            h *= 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFFu) / 16777215f;
        }
    }
}
