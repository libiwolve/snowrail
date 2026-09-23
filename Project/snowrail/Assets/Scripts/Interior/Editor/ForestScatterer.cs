// =============================================================================
//  ForestScatterer.cs（Editor）—— 窗外雪原：起伏地面 + 多轨道树林
//  菜单：Snowrail / 开场 / ① 生成起伏雪原地面（替换平面）
//        Snowrail / 开场 / ② 撒树林（多轨道 · 距离等差 · 每轨随机 · 贴地）
//
//  ★ 用户 2026-09-23 的四条要求（原话要点）：
//    「1.右边只铺一层，因为我们视角主要不会看右边
//      2.左边的树按照由近到远由疏到密，然后我发现村庄旁边没有树反而显得那里很空，
//        应该在村庄和废墟那一层也加点树
//      3.远处大概第4层之后的树的影子不会投影到窗户里面了，也许可以换成 cast shadow off 的 prefab
//      4.也许我们可以给 plane 做点起伏，大平原让树都在一个平面上显得很假」
//
//  ---------------------------------------------------------------------------
//  ★ 地形起伏：2026-09-23 **暂停**（用户：「好像你也没办法生成一个高低起伏的地形」）。
//     菜单 ① 已停用、树也回到"不贴地"。但底下这套东西**全部保留**，想再试只要两步：
//       ① 去掉菜单 ① 那行 `[MenuItem]` 的注释；② 把 `BuildLane` 里的 `sc.SnapToGround = false` 改回 `true`。
//     机制（当时的设计，仍然成立）：
//       高度只有**一个真相源**：运行时纯逻辑 `Snowrail.Intro.GroundProfile.Height(x, z)`；
//       地形网格用它生成顶点；滚动组件每帧按世界坐标把块重新贴一次地（`SnapToGround`）。
//       ⇒ "地面有起伏"和"树不浮空"能同时成立，不需要 Raycast / 物理。
//
//  ★ 结构（错落来自"层与层在 Z 上对不齐"）
//     [风景]
//     ├─ 风景轨道_树林_11m_左   ← SceneryScroller，x = ∓11
//     ├─ 风景轨道_树林_14m_左
//     ├─ 风景轨道_树林_17m_左   ← 右侧只保留**中间这一条**
//     ├─ 风景轨道_树林_20m_左
//     ├─ 风景轨道_树林_23m_左
//     └─ 风景轨道_树林_26m_左   ← **这一层就是村庄/废墟那层**，撒得最密
//
//  ★ 性能（用户在意的 batch 600）：
//     · 右侧只 1 层（视角主要不看右边）；
//     · ~~远处关投影~~ → **2026-09-23 撤销，全部投影**（用户判断那个想法是错的）。
// =============================================================================
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Intro;               // SceneryScroller

namespace Snowrail.EditorTools
{
    public static class ForestScatterer
    {
        // =====================================================================
        //  ★ 全部可调参数都在这里
        // =====================================================================

        /// <summary>挂在哪个父物体下。★ 这是用户自己起的名字。</summary>
        private const string RootName = "[风景]";

        /// <summary>轨道的名字前缀（左右各一套）。</summary>
        private const string RailPrefix = "风景轨道_树林_";

        /// <summary>用的源预制体（换树就改这个文件）。</summary>
        private const string TreePrefab = "TreeDense";

        // ---- ① 等差数列：轨道之间的距离 ----

        /// <summary>★ **左侧的轨道数**（= 等差数列的项数）。6 ⇒ 11 / 14 / 17 / 20 / 23 / 26。</summary>
        private const int LaneCount = 6;

        /// <summary>★ **右侧只留几条**（用户：视角主要不会看右边）。1 ⇒ 只保留中间那条。</summary>
        private const int RightLaneCount = 1;

        private const float NearX = 11f;    // 最近：贴雪堆层
        private const float FarX = 26f;     // 最远：**这一层就是村庄/废墟那层**

        // ---- ② 密度 ----
        //
        // ★ 2026-09-23 晚：用户说「**前面的树有点稀疏了**，我感觉应该会到大概八点半
        //   （现实时间 9/23 20:30）那个时候那个状态」
        //   ⇒ **回到那一版：每层一样密（22 棵）**。
        //   "由近到远 由疏到密（10→34）"是他提"村庄旁边没有树显得很空"时加的，
        //   但近处被压到 10 太稀了 —— 所以现在两档相等。
        //   ★ 想再试梯度：把这两个数拉开即可（例如 22 → 34）。

        /// <summary>★ 最近那条撒几棵。</summary>
        private const int NearLaneTrees = 22;

        /// <summary>★ 最远那条撒几棵。</summary>
        private const int FarLaneTrees = 22;

        // ---- ③ 影子 ----
        //
        // ★ 2026-09-23 **撤销**：本来这里是 `ShadowLaneCount = 3`（前 3 层投影、之后逐实例关掉）。
        //   用户后来判断那个想法是错的：「**对于第四层之后不渲染 cast shadow 我认为我的想法是错的，
        //   应该全部加回来**」⇒ **所有树都投影**，这个参数和那段关投影的代码一起删掉了。
        //   （`TreeDense.prefab` 里的 Cast Shadows 已经是 On，所以实例默认就投影。）

        // ---- 每棵树自己的抖动 ----

        private const float JitterX = 1.0f;      // 偏离本轨道多少（米，±）
        private const float JitterZ = 1.4f;      // 沿 Z 的抖动（米，±）
        private const float ScaleJitter = 0.30f; // 尺寸抖动（±比例，**乘**在 prefab 尺寸上）

        // ---- 滚动 ----

        private const float BandStart = -25f;
        private const float BandEnd = 50f;

        /// <summary>推进速度（米/秒）。**所有轨道一样** —— 视差靠距离差自动出来。</summary>
        private const float RailSpeed = 6f;

        // =====================================================================
        //  ★ 地面高度函数（地形网格和树共用这一个）
        // =====================================================================

        /// <summary>
        /// 地面高度 —— ★ **唯一真相源在运行时纯逻辑 `GroundProfile.Height(x, z)`**。
        /// 这里只是转发，好让「地形网格」「撒树」「运行时贴地」三处**走的完全是同一个函数**。
        ///
        /// ⚠️ 用户 2026-09-23 的纠正：「**Y轴才是上端，所以不应该沿着 x 轴**」
        ///    ⇒ 起伏**沿 Z（列车前进方向）**，不是沿 X。
        ///    而块是沿 Z 滚动的 ⇒ 编辑期写死的 Y 会失效 ⇒ 由 `SceneryScroller.SnapToGround`
        ///    在每帧按当前世界坐标纠回来。
        /// </summary>
        private static float GroundHeight(float x, float z) => GroundProfile.Height(x, z);

        // ---- 地形网格的范围与精度 ----

        private const float GroundMinX = -34f, GroundMaxX = 34f;   // 两侧都要盖住
        private const float GroundMinZ = -32f, GroundMaxZ = 60f;
        private const int GroundCellsX = 44;
        private const int GroundCellsZ = 60;

        // =====================================================================
        //  ① 起伏雪原地面
        // =====================================================================

        // ★ 2026-09-23 **停用**：用户说「好像你也没办法生成一个高低起伏的地形」，
        //   决定先不做地形起伏（树也回到"不贴地"的状态）。
        //   代码与 `GroundProfile.cs` 都**保留**着 —— 以后想再试，去掉下面这行的注释即可。
        // [MenuItem("Snowrail/开场/① 生成起伏雪原地面（替换平面）", false, 16)]
        public static void BuildGround()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

            // 材质优先用场景里那个 Plane 的（你可能已经配好了），拿不到才用灰模雪材质
            Material mat = null;
            var plane = GameObject.Find("Plane");
            if (plane != null)
            {
                var pmr = plane.GetComponent<MeshRenderer>();
                if (pmr != null) mat = pmr.sharedMaterial;
            }
            if (mat == null)
                mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Placeholder_Snow.mat");

            var mesh = BuildGroundMesh();
            if (mesh == null)
            {
                EditorUtility.DisplayDialog("生成失败", "网格顶点数异常。", "知道了");
                return;
            }

            const string meshPath = "Assets/Art/Meshes/GroundSnow.asset";
            if (!AssetDatabase.IsValidFolder("Assets/Art/Meshes"))
                AssetDatabase.CreateFolder("Assets/Art", "Meshes");

            // ★ 就地覆盖已有 mesh 的内容，**不要"删了再建"** ——
            //   删了再建会让引用它的东西变成 missing（这条教训成本很高）。
            //   ⚠️ 这条菜单是要**反复点**的（调幅度/波长都要重生成），所以这里必须稳。
            var existingMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existingMesh != null)
            {
                existingMesh.Clear();
                existingMesh.name = mesh.name;
                existingMesh.vertices = mesh.vertices;
                existingMesh.triangles = mesh.triangles;
                existingMesh.RecalculateNormals();
                existingMesh.RecalculateBounds();
                EditorUtility.SetDirty(existingMesh);
                mesh = existingMesh;
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, meshPath);
            }

            var old = GameObject.Find("起伏雪原");
            if (old != null) Undo.DestroyObjectImmediate(old);

            var go = new GameObject("起伏雪原");
            Undo.RegisterCreatedObjectUndo(go, "生成起伏雪原");

            var mf = go.AddComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = mesh;

            var mr = go.AddComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 地面自己不用投影
                mr.receiveShadows = true;                                          // 但要接住树的影子
            }

            // ★★ 把你原来那个 `Plane` **关掉**（不是删）——
            //   两块地面几乎重合时会互相盖住，而且起伏有一半在 y=0 以下，
            //   结果看起来"还是一个平面"。这一条是用户报「结果还是一个平面？」之后加的。
            bool hidPlane = false;
            if (plane != null)
            {
                plane.SetActive(false);
                hidPlane = true;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();

            Debug.Log(
                $"已生成「起伏雪原」：{GroundCellsX}×{GroundCellsZ} 格，" +
                $"覆盖 x ∈ [{GroundMinX:0}, {GroundMaxX:0}]、z ∈ [{GroundMinZ:0}, {GroundMaxZ:0}]，" +
                $"起伏 ±{GroundProfile.Amplitude:0.#}m（**沿 Z 起伏** —— 见脚本注释）。\n" +
                $"网格资产：{meshPath}。材质：{(mat != null ? mat.name : "无")}。\n" +
                "★ 起伏幅度 ±2.2m、波长 18~100m（**和观看距离同量级**，不然视野里连一个坡都走不完，看着还是平的）。\n" +
                (hidPlane
                    ? "★ 你原来那个 `Plane` 我**关掉了**（不是删）—— 两块地面重合会互相盖住。想找回来在 Hierarchy 里勾上它。"
                    : "★ 场景里没找到名为 `Plane` 的物体，所以没关任何东西。"));

            EditorUtility.DisplayDialog(
                "起伏雪原已生成",
                $"覆盖 {GroundMaxX - GroundMinX:0}×{GroundMaxZ - GroundMinZ:0} 米，" +
                $"起伏 ±{GroundProfile.Amplitude:0.#} 米。\n\n" +
                "★ 只沿 X 起伏（不沿 Z）—— 这样树林沿 Z 滚动时**永远贴在地面上**。\n\n" +
                (hidPlane ? "你原来的 `Plane` 已**关掉**（没删）。\n\n" : "") +
                "下一步点 ② 撒树林（会自动贴到这片地形上）。",
                "知道了");
        }

        /// <summary>按 GroundProfile 生成地形网格（顶点阵 + 每格两个三角形）。</summary>
        private static Mesh BuildGroundMesh()
        {
            int nx = GroundCellsX, nz = GroundCellsZ;
            int vx = nx + 1, vz = nz + 1;
            var verts = new Vector3[vx * vz];
            var tris = new int[nx * nz * 6];

            for (int iz = 0; iz < vz; iz++)
            {
                float z = Mathf.Lerp(GroundMinZ, GroundMaxZ, iz / (float)nz);
                for (int ix = 0; ix < vx; ix++)
                {
                    float x = Mathf.Lerp(GroundMinX, GroundMaxX, ix / (float)nx);
                    verts[iz * vx + ix] = new Vector3(x, GroundHeight(x, z), z);
                }
            }

            for (int iz = 0; iz < nz; iz++)
            {
                for (int ix = 0; ix < nx; ix++)
                {
                    int a = iz * vx + ix;
                    int b = a + 1;
                    int c = a + vx;
                    int d = c + 1;
                    int t = (iz * nx + ix) * 6;
                    // 绕序按左手系「屏幕上顺时针 = 正面」推出来的，法线朝上
                    tris[t] = a; tris[t + 1] = c; tris[t + 2] = b;
                    tris[t + 3] = b; tris[t + 4] = c; tris[t + 5] = d;
                }
            }

            var m = new Mesh();
            m.name = "GroundSnow";
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // =====================================================================
        //  ② 撒树林
        // =====================================================================

        [MenuItem("Snowrail/开场/② 撒树林（多轨道 · 距离等差 · 每轨随机 · 贴地）", false, 17)]
        public static void ScatterForest()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                EditorUtility.DisplayDialog("找不到相机", "场景里没有 tag 为 MainCamera 的相机。", "知道了");
                return;
            }

            var leftWin = FindInScene("window_left");
            var rightWin = FindInScene("window_right");
            if (leftWin == null && rightWin == null)
            {
                EditorUtility.DisplayDialog("找不到窗户",
                    "场景里找不到名字带 `window_left` / `window_right` 的物体。", "知道了");
                return;
            }

            string prefabPath = $"Assets/Prefabs/Scenery/{TreePrefab}.prefab";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (source == null)
            {
                EditorUtility.DisplayDialog("找不到源预制体",
                    $"在 {prefabPath} 找不到东西。请确认 {TreePrefab}.prefab 还在。", "知道了");
                return;
            }

            if (LaneCount < 1 || FarLaneTrees < 1)
            {
                EditorUtility.DisplayDialog("参数不对", "LaneCount / FarLaneTrees 至少要 1。", "知道了");
                return;
            }

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

            int removed = ClearOldRails();

            var root = GameObject.Find(RootName);
            if (root == null)
            {
                root = new GameObject(RootName);
                Undo.RegisterCreatedObjectUndo(root, "新建风景根");
            }

            int madeLeft = 0, lanesLeft = 0;
            int madeRight = 0, lanesRight = 0;
            if (leftWin != null) madeLeft = ScatterOneSide(root, -1f, "左", source, true, ref lanesLeft);
            if (rightWin != null) madeRight = ScatterOneSide(root, +1f, "右", source, false, ref lanesRight);

            EditorSceneManager.MarkSceneDirty(scene);

            Debug.Log(
                $"树林已重做：左 {lanesLeft} 层/{madeLeft} 棵，右 {lanesRight} 层/{madeRight} 棵。\n" +
                $"· 距离（等差 {LaneCount} 项）：{NearX:0.#} → {FarX:0.#} m，" +
                $"间距 {(FarX - NearX) / Mathf.Max(1, LaneCount - 1):0.##} m\n" +
                $"· 密度：最近 {NearLaneTrees} 棵/层（用户要「前面别太稀」）→ 最远 {FarLaneTrees} 棵/层（就是村庄/废墟层）\n" +
                "· 投影：**全部投影**（用户 2026-09-23 撤销了「第 4 层之后关投影」的想法）\n" +
                $"· 右侧只保留 {RightLaneCount} 层\n" +
                "· 不贴地（用户 2026-09-23：「树的起伏先回到之前的状态，树没有起伏」）\n" +
                $"· 旧轨道清掉 {removed} 条");

            EditorUtility.DisplayDialog(
                "树林已撒好",
                $"左 {lanesLeft} 层 / {madeLeft} 棵；右 {lanesRight} 层 / {madeRight} 棵。\n\n" +
                $"· 距离 {NearX:0.#} → {FarX:0.#} m（等差 {LaneCount} 项）\n" +
                $"· 每层棵数：近 {NearLaneTrees} → 远 {FarLaneTrees}\n" +
                "· 全部投影 · 不贴地\n\n" +
                "改 TreeDense.prefab 会立刻影响全部实例。",
                "知道了");
        }

        private static int ScatterOneSide(GameObject root, float sideSign, string tag,
                                          GameObject source, bool isLeft, ref int lanes)
        {
            // 左侧铺满 LaneCount 层；右侧只取中间连续几条（用户：视角主要不看右边）
            int count = isLeft ? LaneCount : Mathf.Min(RightLaneCount, LaneCount);
            int firstLane = isLeft ? 0 : (LaneCount - count) / 2;

            int made = 0;
            float step = LaneCount <= 1 ? 0f : (FarX - NearX) / (LaneCount - 1);

            for (int j = 0; j < count; j++)
            {
                int lane = firstLane + j;
                float laneX = NearX + step * lane;

                // 密度：由近到远 由疏到密（lane=0 最近、lane=LaneCount-1 最远）
                float t = LaneCount <= 1 ? 0f : lane / (float)(LaneCount - 1);
                int trees = Mathf.RoundToInt(Mathf.Lerp(NearLaneTrees, FarLaneTrees, t));
                if (trees < 1) trees = 1;

                made += BuildLane(root, laneX, lane, sideSign, tag, source, trees);
                lanes++;
            }
            return made;
        }

        /// <summary>建一条轨道（位置 x = ±laneX），沿 Z 抖动网格随机撒 `trees` 棵树，并贴到地面上。</summary>
        private static int BuildLane(GameObject root, float laneX, int lane, float sideSign,
                                     string tag, GameObject source, int trees)
        {
            var rail = new GameObject($"{RailPrefix}{laneX:0}m_{tag}");
            rail.transform.SetParent(root.transform, false);
            // 轨道就摆在它自己的距离上 —— Hierarchy 里一眼看出这条在多远
            rail.transform.localPosition = new Vector3(sideSign * laneX, 0f, 0f);
            Undo.RegisterCreatedObjectUndo(rail, "新建树林轨道");

            var sc = rail.AddComponent<SceneryScroller>();
            if (sc != null)
            {
                sc.BandStart = BandStart;
                sc.BandEnd = BandEnd;
                sc.Speed = RailSpeed;
                sc.IsPlaying = true;
                // ★ 2026-09-23 用户：「树的起伏你就先回到之前的状态吧，就树没有起伏的状态」
                //   ⇒ 不贴地（高度由你在场景里摆 / prefab 自己决定）。
                //   `SceneryScroller.SnapToGround` 这个**能力**留着，想再试改成 true 就行。
                sc.SnapToGround = false;
            }

            // 抖动网格：把循环带等分成 trees 格，每格内随机取一点（随机但不会挤堆、也不会留空洞）
            float span = BandEnd - BandStart;
            float cell = span / trees;

            int made = 0;
            for (int k = 0; k < trees; k++)
            {
                // 种子带 lane ⇒ 每条轨道的随机序列互相独立 ⇒ 层与层不对齐（错落的关键）
                int seed = lane * 1000 + k;

                float jx = (Rnd(seed, 13) - 0.5f) * 2f * JitterX;
                float jz = (Rnd(seed, 17) - 0.5f) * 2f * JitterZ;
                float z = BandStart + (k + Rnd(seed, 11)) * cell + jz;

                float worldX = sideSign * laneX + jx;

                var inst = PrefabUtility.InstantiatePrefab(source) as GameObject;
                if (inst == null) continue;

                // 先记下 prefab 自己的 scale，再乘抖动 —— 不能覆盖，
                // 否则用户改 prefab 的根 scale 就白改了。
                Vector3 baseScale = inst.transform.localScale;

                inst.transform.SetParent(rail.transform, false);
                inst.transform.localPosition = new Vector3(jx, GroundHeight(worldX, z), z);
                inst.transform.localRotation = Quaternion.Euler(0f, Rnd(seed, 19) * 360f, 0f);
                inst.transform.localScale = baseScale * (1f + (Rnd(seed, 23) - 0.5f) * 2f * ScaleJitter);

                // ★ 2026-09-23 撤销：原本"第 4 层之后逐实例关投影"，用户判断那个想法是错的
                //   ⇒ **所有树都投影**。（`TreeDense.prefab` 的 Cast Shadows 已是 On，实例默认就投影。）
                made++;
            }

            if (sc != null) sc.Recapture();
            return made;
        }

        /// <summary>删掉场景里所有名字以 RailPrefix 开头的物体（含以前那种单条轨道）。</summary>
        private static int ClearOldRails()
        {
            var hits = new System.Collections.Generic.List<GameObject>();
            var all = Resources.FindObjectsOfTypeAll<Transform>();
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t == null || t.name == null) continue;
                if (!t.name.StartsWith(RailPrefix)) continue;
                if ((t.hideFlags & HideFlags.NotEditable) != 0) continue;
                if (!t.gameObject.scene.IsValid()) continue;
                hits.Add(t.gameObject);
            }

            foreach (var g in hits) Undo.DestroyObjectImmediate(g);
            return hits.Count;
        }

        // =====================================================================

        /// <summary>确定性伪随机（0~1）。同参数每次一样 ⇒ 可复现、可对稿。</summary>
        private static float Rnd(int a, int b) => SceneryScrollMath.Hash01(a, b);

        /// <summary>在当前场景里按名字片段找一个物体（不误抓 prefab 资产）。</summary>
        private static Transform FindInScene(string namePart)
        {
            var all = Resources.FindObjectsOfTypeAll<Transform>();
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t == null) continue;
                if (t.name == null || !t.name.Contains(namePart)) continue;
                if ((t.hideFlags & HideFlags.NotEditable) != 0) continue;
                if (!t.gameObject.scene.IsValid()) continue;
                return t;
            }
            return null;
        }
    }
}
#endif
