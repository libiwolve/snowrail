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

            int hotCells = 0;
            int vents = 0;

            float chance = Mathf.Clamp01(set.steam.steamChance);
            bool canVent = set.steam.steamMaterial != null;

            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell c = data.Cells[i];
                if (c.IsRiver) continue;                       // 河湖不参与（温泉是陆地格）

                BiomeRule rule = set.biome.RuleOf(c.Biome);
                if (rule == null || rule.steamPerCell <= 0) continue;
                hotCells++;

                // 泉眼的水**不在这里铺** —— 温泉 = 地热 + 上面有水，那汪水归 WaterLayer。
                // 这里是纯气柱层（2026-11-06 用户：「不应该先有地热层然后上面有水才有温泉层」）。
            }

            // ---------- ② 气柱：一片温泉发一片，而不是一格一个烟囱 ----------
            // 2026-11-06 用户：「那个温泉那个放一堆粒子发射器可不可以就是练成一片的温泉发射一片的粒子？」
            // 旧做法是一格抽一次签（steamChance 0.12）⇒ 533 格温泉长出 ~64 个独立 ParticleSystem，
            // 画面上是一排小烟囱、每个只有 0.85 米宽，读不出"一片雾"。
            // 新做法：先把温泉格按连通域分组，每块只放 1 个发射器，位置在质心、
            // shape 用 Circle 撑开覆盖整块、rateOverTime 按 sqrt(面积) 缩放。
            // ⇒ 发射器 ~10 来个，雾是连续的。
            vents = 0;
            if (canVent)
            {
                // ★ 2026-11-06 用户改口：「算了还是换成那个只是温泉那一格子有气的版本吧」。
                //   按块合并（一片发一片）在俯视图上确实更连片，但玩家通常贴着地面走，
                //   一团直径十米的圆面发出来的雾在近处会糊成一片白墙，反而看不出"这儿有泉眼"。
                //   按格发（一格一缕）近看才是"这一格在冒气"，远处自然连成一片。
                List<List<MapCell>> blobs = CollectBlobs(data, set, byIndex);
                for (int b = 0; b < blobs.Count; b++)
                {
                    List<MapCell> blob = blobs[b];
                    for (int k = 0; k < blob.Count; k++)
                    {
                        if (Hash01(blob[k].Index, 811) >= chance) continue;
                        SpawnPlume(root.transform, blob[k], set);
                        vents++;
                    }
                }
            }

            if (!canVent && hotCells > 0)
            {
                Debug.LogWarning("[PCG] 地热层：温泉格有 " + hotCells + " 个，但 PcgSettings.steamMaterial 是空的所以没冒气。" +
                                 "点菜单「Tools/Snowrail/地图 PCG/生成地图」会自动建材质并挂上。");
            }

            Debug.Log(string.Format("[PCG] 地热层完成：气柱 {0} 股（可冒气格 {1}，概率 {2:P0}；泉眼水归水面层）",
                vents, hotCells, chance));
            return root;
        }

        /// <summary>
        /// 把所有「要冒气」的陆格按六邻居连通域分组。
        /// 为什么按连通域：粒子发射器是按「块」发雾才连成一片，按格发就是一堆小烟囱。
        /// </summary>
        private static List<List<MapCell>> CollectBlobs(MapData data, PcgSettings set, Dictionary<int, MapCell> byIndex)
        {
            var result = new List<List<MapCell>>();
            var seen = new HashSet<int>();
            var stack = new Stack<MapCell>();

            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell seed = data.Cells[i];
                if (seen.Contains(seed.Index)) continue;
                if (seed.IsRiver) continue;
                BiomeRule r0 = set.biome.RuleOf(seed.Biome);
                if (r0 == null || r0.steamPerCell <= 0) continue;

                var blob = new List<MapCell>();
                stack.Clear();
                stack.Push(seed);
                seen.Add(seed.Index);

                while (stack.Count > 0)
                {
                    MapCell c = stack.Pop();
                    blob.Add(c);
                    if (c.Neighbours == null) continue;
                    for (int a = 0; a < c.Neighbours.Length; a++)
                    {
                        MapCell n;
                        if (!byIndex.TryGetValue(c.Neighbours[a], out n)) continue;
                        if (seen.Contains(n.Index)) continue;
                        if (n.IsRiver) continue;
                        BiomeRule rn = set.biome.RuleOf(n.Biome);
                        if (rn == null || rn.steamPerCell <= 0) continue;
                        seen.Add(n.Index);
                        stack.Push(n);
                    }
                }
                result.Add(blob);
            }
            return result;
        }

        /// <summary>
        /// 一整块温泉立**一个**气柱：位置在质心、半径覆盖全块、发射量按 sqrt(面积) 缩放。
        /// 面积线性放大发射量会让大块糊成白墙，sqrt 才是"大面积雾气更厚一点但不到糊"的比例。
        /// </summary>
        private static void SpawnPlume(Transform parent, MapCell c, PcgSettings set)
        {
            var go = new GameObject("气" + c.Index);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(c.X, c.Height + set.steam.steamLift, c.Z);
            // ★ Cone 形状默认沿 **+Z** 发射（Unity 的规矩）。绕 X 轴转 −90° 才是朝上。
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            // ★ 先停：AddComponent 出来的粒子系统正在播，此时写 main.duration 会报 "still playing"
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            int perCell = 1;
            BiomeRule br = set.biome.RuleOf(c.Biome);
            if (br != null && br.steamPerCell > 0) perCell = br.steamPerCell;

            ParticleSystem.MainModule main = ps.main;
            main.duration = 5f;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(set.steam.steamLife * 0.7f, set.steam.steamLife);
            main.startSpeed = new ParticleSystem.MinMaxCurve(set.steam.steamRise * 0.75f, set.steam.steamRise * 1.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(set.steam.steamSize);
            // ★ 整片雾是"每颗方向略微不同"的自然感，不是一排整齐方块 —— 所以这里给随机朝向
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.2831853f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            main.gravityModifier = new ParticleSystem.MinMaxCurve(-0.02f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            // maxParticles 要 ≥ 发射率 × 寿命，否则边缘会被裁掉
            int rate = Mathf.RoundToInt(set.steam.steamRate * Mathf.Max(1, perCell));
            main.maxParticles = Mathf.Max(120, rate * Mathf.CeilToInt(set.steam.steamLife) * 2);

            ParticleSystem.EmissionModule em = ps.emission;
            em.enabled = true;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(rate);

            // 一格一缕：Cone 从一个点往上散开（跟"一片发一片"的 Circle 正好相反）
            ParticleSystem.ShapeModule shp = ps.shape;
            shp.enabled = true;
            shp.shapeType = ParticleSystemShapeType.Cone;
            shp.radius = Mathf.Max(0.05f, set.steam.steamRadius);

            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = false;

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
                pr.sharedMaterial = set.steam.steamMaterial;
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
